using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;

namespace BusCoop
{
    // 一个战斗实例一份。网络重握手只更换通信会话，不重建这份已结算记录。
    internal sealed partial class Combat
    {
        internal const int DomainTrait = 881001, DomainSkill = 881005;
        readonly Room room;
        readonly object world = CoreHelper.World;
        bool SameWorld() => CoreHelper.IsInNetworkWorld && ReferenceEquals(world, CoreHelper.World);
        readonly BattleFightContent fight;
        readonly Action<string> warn;
        readonly Action tryOpening;
        readonly Dictionary<(string,byte),int[]> rules = new();
        int[] Rule(string role, byte feature)
        {
            if (!rules.TryGetValue((role, feature), out var values) || values.Length == 0)
                rules[(role, feature)] = values = room.Host.Plan.Definition(role, feature);
            return values;
        }
        readonly bool heart, domain;
        readonly string skillSource = "BusCoop." + Guid.NewGuid().ToString("N");
        readonly HashSet<(BattleRole role, int id)> granted = new();
        readonly Dictionary<string, BuffData> bound = new(StringComparer.Ordinal);
        readonly HashSet<string> checkedHearts = new(StringComparer.Ordinal);
        readonly Dictionary<string, int> roundSeen = new(StringComparer.Ordinal);
        internal readonly Contributions Effects;
        Task tail = Task.CompletedTask;
        readonly Func<bool> inRoleEffect;
        readonly System.Threading.AsyncLocal<Task> activeBatch = new();
        internal bool InBatch => activeBatch.Value is { IsCompleted: false };
        int opened, paid = -1, ended = -1, published;
        string[] roster;
        bool closed, early;
        internal bool CanRun => !closed && SameWorld() && room.Online && room.Host?.Ready == true &&
            !fight.IsFightOver && !fight.IsGiveUpBattleBreak && !fight.IsRestartBattleBreak && !fight.IsSpecialBattleActive;
        internal bool Belongs(BattleRole a) => a != null && a.BattleRecordKey == fight.Key &&
            (fight.Allies?.Contains(a) == true || fight.CurWaveEnemies?.Exists(x => ReferenceEquals(x, a)) == true);
        internal bool InBattle(BattleRole a) => Belongs(a) && a.Data != null && !a.IsRemoved && !a.IsDeath && !a.IsEscape;
        internal Combat(Room current, bool withHeart, bool withDomain, Action<string> log, Action open, Cast enabled = Cast.None,
            bool slots = false, Func<bool> inRoleEffect = null)
        {
            room = current;
            fight = (BattleFightContent)room.Fight;
            warn = log;
            tryOpening = open;
            this.inRoleEffect = inRoleEffect;
            heart = withHeart; domain = withDomain;
            cast = enabled;
            multi = slots;
            Effects = new Contributions(log, SameWorld);
        }
        internal void Warning(string what, Exception ex) => warn(what + "失败 " + ex.GetType().Name);
        internal static BuffTableData Config(int id) => Singleton<ResManager>.HasInstance ?
            Singleton<ResManager>.Instance.Data?.BuffFactory?.GetConfig(id) : null;
        internal static string Validate(BattlePlan plan, Action<string> log, bool heart, bool domain, Cast cast = Cast.None)
        {
            var ids = new SortedSet<int>();
            var skills = new List<int>();
            if (heart)
            {
                skills.Add(Hearts.Skill);
                ids.UnionWith(new[] { Hearts.Id, 880905, 880906 });
            }
            if (domain) skills.Add(DomainSkill);
            if ((cast & Cast.Index) != 0)
                ids.UnionWith(new[] { 886153, 886154, 886156, 886163, 886164, 886165, 886166, 886167, 886168, 886169,
                    97264010, 97264016, 97264019, 886151, 886152, 886157, 97264006, 97264013, 97264017, 103, 104 });
            if ((cast & Cast.Thumb) != 0)
            {
                ids.UnionWith(new[] { 885135, 885136, 885137, 885138, 885139, 885158, 885159, 885160, 885331, 885332, 885334,
                    97264001, 97264002, 97264003, 97264004, 97264006, 97264007, 97264010, 101, 104, 128 });
                skills.AddRange(new[] { 885151, 885152 });
            }
            foreach (var id in PartyCards.Skills(cast))
            {
                var cfg = Singleton<ResManager>.HasInstance ?
                    Singleton<ResManager>.Instance.Data?.CharacterBattleSkillData?.GetConfig(id) : null;
                if (cfg?.Id == id && !cfg.NeedDamage && cfg.NeedDice && (int)cfg.SkillType == 1 &&
                    cfg.ActionType == EBattleActionType.Attack && cfg.TargetSelectDatas?.Count == 1 &&
                    (int)cfg.TargetSelectDatas[0].TargetType == (id >= 886130 ? 3 : 2) &&
                    cfg.EffectList?.Any(e => e?.EffectOption?.Count > 0) != true) continue;
                log("角色技能缺失或已改变原生伤害方式 " + id + "，暂停同步");
                Wire.Check(false);
            }
            foreach (int id in skills)
            {
                if (Singleton<ResManager>.HasInstance &&
                    Singleton<ResManager>.Instance.Data?.CharacterBattleSkillData?.GetConfig(id)?.Id == id) continue;
                log("缺少引用技艺 " + id + "，暂不确认战斗规则");
                Wire.Check(false);
            }
            foreach (var name in plan.Roles)
            {
                var a = plan.Definition(name, Profiles.Heart);
                if (a.Length > 0)
                {
                    Wire.Check(Hearts.Supported);
                    ids.Add(Hearts.Id);
                    foreach (int i in new[] { 15, 19 })
                    {
                        if (a[i] > 100000 && a[i + 1] > 0) ids.Add(a[i] - 100000);
                        if (!domain && Profiles.Preset(a[i]) && a[i + 1] > 0)
                            log("未启用背景模组，跳过心的按层预设");
                    }
                }
                var b = plan.Definition(name, Profiles.Domain);
                if (b.Length > 0)
                    foreach (int i in new[] { 4, 6 })
                        if (b[i == 4 ? 2 : 3] > 0 && b[i] > 100000 && b[i + 1] > 0) ids.Add(b[i] - 100000);
            }
            // 同编号的手选状态也要核对叠加方式、层数上限和事件结构。排除本地化文本。
            var shape = new System.Text.StringBuilder();
            foreach (var id in ids)
            {
                var cfg = Config(id);
                if (cfg?.Id != id)
                {
                    log("缺少引用状态 " + id + "，暂不确认战斗规则");
                    Wire.Check(false);
                }
                if (id is Hearts.Id or 880905 or 880906) continue;
                shape.Append('#').Append(id).Append('/').Append((int)cfg.OverlayType).Append('/').Append(cfg.MaxLayer);
                if (cfg.Arrts != null)
                    foreach (var attr in cfg.Arrts) AppendRule(shape, attr);
                if (cfg.Events == null) continue;
                foreach (var ev in cfg.Events)
                {
                    if (ev == null) continue;
                    shape.Append('~').Append((int)ev.EBuffTrigger);
                    if (ev.Funcs != null)
                        foreach (var opt in ev.Funcs) AppendRule(shape, opt);
                }
            }
            return shape.ToString();
        }

        // 仅扫描配置字段，不运行游戏属性 getter，也不读取静态缓存或本地化说明。
        static void AppendRule(System.Text.StringBuilder output, object value, int depth = 0)
        {
            if (value == null) { output.Append('~'); return; }
            var type = value.GetType();
            if (value is string text)
            {
                output.Append(':').Append(text.Length).Append(':').Append(text);
                return;
            }
            if (type.IsPrimitive || type.IsEnum || value is decimal)
            {
                output.Append('=').Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                return;
            }
            string name = type.FullName ?? type.Name;
            if (name.IndexOf("Localization", StringComparison.Ordinal) >= 0 || value is Delegate) return;
            output.Append('{').Append(type.Name);
            if (depth < 8 && value is System.Collections.IList list)
            {
                foreach (var item in list) AppendRule(output, item, depth + 1);
            }
            else if (depth < 8 && (type.Assembly == typeof(BuffTableData).Assembly ||
                     type.Assembly == typeof(BattleRole).Assembly))
            {
                foreach (var field in type.GetFields(System.Reflection.BindingFlags.Instance |
                            System.Reflection.BindingFlags.Public).OrderBy(x => x.Name, StringComparer.Ordinal))
                {
                    if (field.Name is "Des" or "Description" or "Name" or "Icon") continue;
                    output.Append('.').Append(field.Name);
                    AppendRule(output, field.GetValue(value), depth + 1);
                }
            }
            output.Append('}');
        }

        // 原生状态可能等待一次临时 Run 完成。只有嵌套行动可随当前批次执行，独立的帧刷新和收尾仍串行。
        Task ActionWork(Func<Task> work) => !tail.IsCompleted && (InBatch || inRoleEffect?.Invoke() == true)
            ? work() : Queue(work);

        // 已经开始的一个批次完成后再处理下一个。不得等待握手或文件读取。
        Task Queue(Func<Task> work)
        {
            var previous = tail;
            var end = new TaskCompletionSource<bool>();
            tail = end.Task;
            return Run();
            async Task Run()
            {
                try { await previous; activeBatch.Value = end.Task; await work(); }
                catch (Exception e) { Warning("战斗同步", e); }
                finally { activeBatch.Value = null; end.TrySetResult(true); }
            }
        }

        internal void BindHeart(BuffData buff, BattleRole role)
        {
            if (!heart || !CanRun || buff?.Id != Hearts.Id || !InBattle(role) || !room.HasPlayer(role.Key) ||
                role.Data.GetTraitData(Hearts.Id) == null) return;
            var def = Rule(role.Key, Profiles.Heart);
            if (def.Length == 0 || (role.GetBuff(Hearts.Id) is BuffData other && other != buff)) return;
            Hearts.Bind(buff, Hearts.Available(def, domain), this, role.Key);
            bound[role.Key] = buff;
        }

        internal Task HeartRemoved(BattleRole role, BuffData buff)
        {
            if (role == null || !bound.TryGetValue(role.Key, out var old) || old != buff || role.GetBuff(Hearts.Id) == buff)
                return Task.CompletedTask;
            bound.Remove(role.Key);
            return Effects.Release(HeartScope(role));
        }
        string HeartScope(BattleRole role) => "H." + room.Host.Plan.Slots(role.Key, Profiles.Heart)[0] + ".";
        internal Task HeartEffect(BattleRole actor, BattleRole target, int k, int type, int count)
        {
            bool ally = actor.IsAlly == target.IsAlly;
            var scope = (ally ? "" : "Enemy.") + HeartScope(actor) + k;
            if (Profiles.Preset(type))
                return domain ? Effects.Percent(scope, target, type, count) : Task.CompletedTask;
            return Effects.Layers(ally ? scope : null, target, actor, type - 100000, count);
        }

        async Task Skill(BattleRole a, int id, bool enable)
        {
            if (!SameWorld() || enable == granted.Contains((a, id))) return;
            if (enable)
            {
                if (!CanRun || !InBattle(a)) return;
                await a.Data.AddBattleSkill(id, false, new List<string> { skillSource });
                granted.Add((a, id));
            }
            else
            {
                await a.Data.RemoveBattleSkill(id, false, skillSource);
                granted.Remove((a, id));
            }
        }
        async Task Prepare()
        {
            foreach (var a in fight.Allies.ToArray())
            {
                if (!CanRun) return;
                if (!InBattle(a) || !room.HasPlayer(a.Key)) continue;
                if (heart)
                {
                    if (bound.TryGetValue(a.Key, out var previous) && a.GetBuff(Hearts.Id) is BuffData restored &&
                        restored != previous && !string.IsNullOrEmpty(restored.SourceKey) && restored.SourceKey == previous.SourceKey)
                        BindHeart(restored, a); // 网络恢复了实例，原本的属性已在快照里，只恢复后续事件。
                    var trait = a.Data.GetTraitData(Hearts.Id);
                    bool awake = trait?.CurrentState == ETraitState.Wake;
                    if (awake && Hearts.Healthy(a) && Rule(a.Key, Profiles.Heart).Length != 0 &&
                        checkedHearts.Add(a.Key))
                    {
                        // 载入期间原特质可能已经给了默认心。先让游戏按原来源卸下，避免属性和维持费重复。
                        var active = a.GetBuff(Hearts.Id);
                        if (active != null && (!bound.TryGetValue(a.Key, out var mine) || mine != active))
                            await a.RemoveBuff(Hearts.Id, false, active.SourceKey);
                        if (CanRun && a.GetBuff(Hearts.Id) == null) await a.AddBuff(a, Hearts.Id);
                    }
                    if (!CanRun) return;
                    await Skill(a, Hearts.Skill, trait != null && !awake && Hearts.Healthy(a) && a.GetBuff(Hearts.Id) == null);
                }
                if (domain && CanRun)
                    await Skill(a, DomainSkill, a.Data.GetTraitData(DomainTrait) != null &&
                        Rule(a.Key, Profiles.Domain).Length > 0);
            }
        }
        internal Task Activate(BattleRole a, Func<bool> current = null) => ActionWork(async () =>
        {
            if (current?.Invoke() == false || !heart || !CanRun || !InBattle(a) || !granted.Contains((a, Hearts.Skill)) ||
                !Hearts.Healthy(a) || a.GetBuff(Hearts.Id) != null || a.Data.GetTraitData(Hearts.Id) == null) return;
            // 880904 的临时速度、护甲及五点消耗来自原技能表，此处只补行动结束的心。
            await a.AddBuff(a, Hearts.Id);
            if (a.GetBuff(Hearts.Id) != null) await Skill(a, Hearts.Skill, false);
        });

        internal Task Pulse(BattleRole role, EBuffTriggerType trigger)
        {
            if (trigger == EBuffTriggerType.BattleEnd) return Close(true);
            if (closed) return Task.CompletedTask;
            int round = fight.Round;
            if (trigger == EBuffTriggerType.RoundEnd)
            {
                ended = Math.Max(ended, round);
                return Queue(async () =>
                {
                    await Effects.Release("D.round.", role);
                    if (CanRun && fight.Round == round) await EndStatusRound(role, round);
                    if ((cast & Cast.Thumb) != 0 && CanRun && fight.Round == round)
                        await EndTraits(role, round);
                    if (cast != Cast.None && CanRun) await EndTurn(role, round);
                });
            }
            if (trigger == EBuffTriggerType.BeforeRoundStart && role != null) roundSeen[role.Key] = round;
            return Tick();
        }

        internal Task Tick()
        {
            if (incoming.Count != 0 && (!CanRun || incoming.Values.Any(w =>
                w.Round != fight.Round || w.Session != room.Host.AttackSession))) ClearDefences();
            if (!CanRun || (!fight.EnterRoomFinish && fight.CurrentPhase == EFightPhase.None)) return Task.CompletedTask;
            if (!tail.IsCompleted) return tail;
            return Queue(async () =>
            {
                if (!CanRun) return;
                await Prepare();
                if (heart && CanRun)
                {
                    roster ??= room.Host.Plan.Roles;
                    int mask = 0;
                    for (int i = 0; i < roster.Length; i++)
                    {
                        string key = roster[i];
                        if (bound.TryGetValue(key, out var own) && fight.Allies.Find(a => a?.Key == key)?.GetBuff(Hearts.Id) == own)
                            mask |= 1 << i;
                    }
                    if (mask != published)
                    {
                        room.Host.Publish(null, Profiles.Heart, new[] { mask });
                        published = mask;
                    }
                }
                if (cast != Cast.None && CanRun)
                    try { await PrepareParty(); }
                    catch (Exception e) { Warning("角色手牌", e); }
                if (CanRun && fight.Round > ended)
                    try { await PrepareKarma(); }
                    catch (Exception e) { Warning("业转换", e); }
                if (multi && CanRun)
                    try { UpdateSlots(); }
                    catch (Exception e) { Warning("多槽刷新", e); }
                if (!domain || !CanRun) return;
                tryOpening();
                await AdvanceDomain();
            });
        }

        internal Task OpenDomain(BattleRole role, Func<bool> current) => ActionWork(() =>
        {
            if (!CanRun || !current() || !InBattle(role)) return Task.CompletedTask;
            room.Schedule.Begin(room.Host, role.Key, false);
            return AdvanceDomain();
        });
        internal Task Changed() => ActionWork(AdvanceDomain);
        async Task AdvanceDomain()
        {
            var schedule = room.Schedule;
            if (!CanRun || schedule.Owner == null) return;
            var caster = fight.Allies.Find(a => a?.Key == schedule.Owner);
            if (!InBattle(caster) || caster.Data.GetTraitData(DomainTrait) == null) return;
            var def = Rule(caster.Key, Profiles.Domain);
            if (def.Length == 0) return;
            int serial = schedule.Serial;
            if (opened != serial)
            {
                bool first = opened == 0;
                opened = serial;
                await Effects.Release("D.");
                if (!CanRun || serial != schedule.Serial) return;
                await Apply(caster, def, true);
                if (CanRun && serial == schedule.Serial) await Pay(caster, def);
                // 仅补当前尚未结算的开场轮。行动中换领域，轮效果从下次轮开始计算。
                early = first && schedule.Opening && fight.CurrentPhase == EFightPhase.ActionStage && !roundSeen.ContainsKey(caster.Key);
                if (!first || !schedule.Opening) paid = Math.Max(paid, fight.Round);
            }
            int round = fight.Round;
            if (!CanRun || serial != schedule.Serial || round <= ended || round <= paid ||
                (!early && (!roundSeen.TryGetValue(caster.Key, out int seen) || seen != round))) return;
            early = false;
            paid = round;
            await Effects.Release("D.round.");
            if (CanRun && serial == schedule.Serial) await Pay(caster, def);
            if (CanRun && serial == schedule.Serial) await Apply(caster, def, false);
        }

        static Task Change(BattleRole a, ERoleExtraAttribute attr, int amount) =>
            a.Data.ChangeAttr(true, Hearts.Attribute(attr, amount), "", false, false);
        static Task Pay(BattleRole a, int[] def) => def[8] == 0 || def[9] <= 0 ? Task.CompletedTask :
            Change(a, def[8] == 1 ? ERoleExtraAttribute.CurrentHp : def[8] == 2 ?
                ERoleExtraAttribute.CurrentSan : ERoleExtraAttribute.CurrentMp, -def[9]);

        async Task Apply(BattleRole caster, int[] def, bool opening)
        {
            for (int slot = 4; slot <= 6; slot += 2)
            {
                int side = def[slot == 4 ? 2 : 3], type = def[slot], value = def[slot + 1];
                if (side == 0 || type == 0 || value == 0) continue;
                IEnumerable<BattleRole> targets = slot == 6 ? fight.CurWaveEnemies.Cast<BattleRole>() :
                    side == 1 ? new[] { caster } : fight.Allies;
                foreach (var a in targets.Where(InBattle).Distinct().ToArray())
                {
                    if (!CanRun || room.Schedule.Serial != opened) return;
                    try
                    {
                        if (type > 100000)
                        {
                            int id = type - 100000;
                            var config = Config(id);
                            if (config != null && Contributions.Decays(config) != opening)
                                await Effects.Layers(opening ? "D.keep." + slot : null, a, caster, id, value);
                        }
                        else if (!opening)
                        {
                            if (Profiles.Preset(type)) await Effects.Percent("D.round." + slot, a, type, value);
                            else if (type == 1 || type == 4)
                                await BattleRuntimeRuleDispatcher.DealCalculatedDamage(caster, a, value,
                                    type == 1 ? EDamageType.Ordinary : EDamageType.Magic, null, false);
                            else if (type >= 7 && type <= 10)
                                await Change(a, type < 9 ? ERoleExtraAttribute.CurrentMp : ERoleExtraAttribute.CurrentSan,
                                    type % 2 == 0 ? value : -value);
                        }
                    }
                    catch (Exception e) { Warning("领域目标结算", e); }
                }
            }
        }
        internal Task Close(bool battleEnd = false)
        {
            if (closed) return tail;
            closed = true;
            ClearDefences();
            return Queue(async () =>
            {
                if (!SameWorld()) return;
                if (battleEnd && (cast & Cast.Index) != 0 && Victory())
                    foreach (var m in team.Values.Where(x => x.Type == Fighter.Rien && Active(x)).ToArray())
                        try { if (SameWorld()) await EndTurn(m.Actor, fight.Round, true); }
                        catch (Exception e) { Warning("终局指令", e); }
                foreach (var m in team.Values.Where(m => m.Type == Fighter.Rien).ToArray())
                    try { await ReleaseMask(m); }
                    catch (Exception e) { Warning("面具锁血回收", e); }
                await Effects.Release();
                foreach (var s in granted.ToArray())
                    try { await Skill(s.role, s.id, false); }
                    catch (Exception e) { Warning("撤下临时技艺", e); }
                bound.Clear();
            });
        }
    }
}
