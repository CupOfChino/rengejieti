// 仅供 Test-Hooks.ps1 与真实 Entry.cs、HookTiming.cs 一起离线编译。
// 替身重放游戏的回调顺序，不加载 Unity、游戏代码或正式模组。
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;

public static class CoreHelper { public static bool IsInNetworkWorld, IsInExplore; public static BattleRole ControlledRoleInfo; }
namespace UnityEngine { public static class Time { public static float time; } }
public enum EBuffOverlyingType { None, OverlyLayer, Single, Replace, Multiple }
public class BuffData
{
    public int Id, CurLayer, EffectRounds;
    public string SourceKey = Guid.NewGuid().ToString();
    public bool DisableBuff;
    public BuffTableData Config = new();
}
public class RoleData { public List<BuffData> BuffList = new(); }
namespace BattleSkillEvent
{
    public class BuffChangeOption { public int BuffId; public EAddChangeMode ChangeType = EAddChangeMode.Add; }
}
public class BattleActiveBehaviorData { public BattleRole Self; public MagicSkillData MagicData; }
public class RoleModel { }
namespace Game
{
    public class BattleFightContent
    {
        public bool IsFightOver;
        public List<BattleRole> Allies = new(), CurWaveEnemies = new();
    }
    public class BattleRole
    {
        public RoleModel Model = new();
        public BattleFightContent CurFightContent;
        public RoleData Data = new();
        public bool IsDeath, IsEscape, IsRemoved;
    }
}
namespace Game.SkillData
{
    public class MagicSkillData { public int Id; public MagicData Config = new(); }
}
namespace MOD
{
    public enum EAddChangeMode { None, Add, Remove, SetLayer }
    public class Buff_BuffChangeOption { public int BuffId; public EAddChangeMode ChangeType = EAddChangeMode.Add; }
    public class BuffTableData { public EBuffOverlyingType OverlayType = EBuffOverlyingType.Single; }
    public class MagicData { public EffectShowData EffectShow = new(); }
    public class EffectShowData { public List<EffectShowBaseData> EffectShows = new(); }
    public class EffectShowBaseData { }
    public class ClipRef { public string Key; }
    public class PlayRoleEffectData : EffectShowBaseData
    {
        public bool UseFrameEffect;
        public string FxPath;
        public ClipRef FxPathReference;
    }
    public class DamageData { public EffectShowData EffectShow = new(); }
}
namespace ProjectX.Modding
{
    public delegate bool ModPrefixHandler(object obj, object[] args, ref object result);
    public delegate void ModPostfixHandler(object obj, object[] args, ref object result);
    public interface IProjectXModWithContext { void OnLoad(ModContext ctx); void OnUnload(); }
    public struct ModWorldEventArgs { }
    public class ModContext
    {
        public ModContext Host => this;
        public ModContext Logger => this;
        public void Info(string text) { }
        public void Warning(string text) => throw new Exception(text);
        public Action Late;
        public void AddLateUpdateListener(Action a) => Late += a;
        public void RemoveLateUpdateListener(Action a) => Late -= a;
    }
    public static class ModHooks
    {
        public static List<string> Keys = new();
        public static bool Register(string type, string name, ModPrefixHandler prefix, ModPostfixHandler postfix,
            string[] parameterTypeNames, string owner)
        {
            Keys.Add(type + "::" + name + "(" + string.Join(",", parameterTypeNames) + ")");
            return true;
        }
        public static void UnregisterOwner(string owner) => Keys.Clear();
    }
    public static class ModLifecycleEvents
    {
        public static Action<ModWorldEventArgs> OnEnterWorld, OnLeaveWorld, OnEnterHall;
    }
}

namespace BetterSpellVfx
{
    public sealed partial class Entry
    {
        int spell, part, draws, count, checks, clears, released;
        BattleRole first, source;
        bool enabled = true;
        readonly ModContext host = new();
        void Tick() { }
        void ClearStage() => clears++;
        void DisposeStage() => released++;
        bool Show(int id, BattleRole caster, List<BattleRole> targets, int phase, float duration, float peak)
        {
            if (!enabled) return false;
            if (duration <= 0 || peak <= 0 || peak >= duration) throw new Exception("无效时长或峰值");
            draws++;
            spell = id;
            part = phase;
            count = targets.Count;
            first = count > 0 ? targets[0] : null;
            source = caster;
            return true;
        }
        void Check(bool condition, string msg)
        {
            checks++;
            if (!condition) throw new Exception($"检查 {checks} {msg}，法术 {spell}，阶段 {part}");
        }
        public static int Opening(int id, out float seconds, out float peak) =>
            SpellTiming.Opening(id, out seconds, out peak);
        public static int Release(string key, out int phase, out float seconds, out float peak) =>
            SpellTiming.Release(key, out phase, out seconds, out peak);
        public static bool Known(int id) => SpellTiming.Known(id);

        public int Probe()
        {
            CoreHelper.IsInNetworkWorld = false;
            OnLoad(host);
            OnLoad(host);
            Check(ModHooks.Keys.Count == 9 && host.Late.GetInvocationList().Length == 1, "重复加载");
            var hero = new BattleRole();
            var t = new BattleRole();
            var e = new BattleRole();
            hero.CurFightContent = t.CurFightContent = e.CurFightContent = new BattleFightContent();
            var list = new List<BattleRole> { t };
            var ev = new object[] { hero, list };
            object result = null;
            var variants = new Dictionary<int, string>
            {
                {1,"FX_Magic_Kuweishu"}, {8,"FX_Magic_kongjuzhurushu"}, {10,"FX_Magic_xinlingzhipeishu"},
                {14,"FX_Magic_xingchenzhiyao"}, {15,"FX_Magic_夜魔召唤术"}, {16,"FX_Magic_真理之拳"},
                {19,"FX_Magic_失神与劫难"}, {22,"FX_Magic_痛苦之歌"}, {23,"FX_Magic_咒逐术"},
                {25,"FX_Magic_炎之精召唤术"}, {26,"FX_Magic_哈斯塔之歌"}, {29,"FX_Magic_yingguoyuzhao"},
                {30,"FX_Magic_huoxindiyu_buff"}, {32,"FX_Magic_taluozhanbushu"}
            };
            for (int id = 0; id <= 35; id++)
            {
                var magic = new MagicSkillData { Id = id };
                var root = new PlayRoleEffectData { FxPath = SourceFx };
                bool manual = id is 1 or 3 or 6 or 8 or 9 or 10 or 12 or 14 or 15 or 19 or 21 or 22 or 23 or 24 or 26 or 27 or 30;
                if (manual) magic.Config.EffectShow.EffectShows.Add(root);
                var a = new BattleActiveBehaviorData { Self = hero, MagicData = magic };
                var lifetime = new TaskCompletionSource<bool>();
                result = lifetime.Task;
                int before = draws;
                Check(BeforeAction(a, null, ref result), "跳过了行动");
                AfterAction(a, null, ref result);
                Check(ReferenceEquals(lifetime.Task, result), "改写了行动任务");
                Check(BeforeCast(magic, ev, ref result), "跳过了原生施法");
                if (id is 0 or 4 or 20 or 35)
                {
                    Check(before == draws && casts.Count == 0, "误接管");
                    continue;
                }
                Check(spell == id && draws == before + 1 && part == (variants.ContainsKey(id) ? 1 : 0), "初段");
                if (manual) Check(!BeforeClip(root, ev, ref result), "未屏蔽原画面");
                else
                {
                    Check(!BeforePath(null, new object[] { hero.Model, SourceFx }, ref result) &&
                        result == Task.CompletedTask, "施法标记");
                    Check(!BeforePath(null, new object[] { t.Model, TargetFx }, ref result), "目标标记");
                    Check(BeforePath(null, new object[] { e.Model, TargetFx }, ref result), "其他目标受影响");
                }
                Check(BeforeClip(new PlayRoleEffectData { FxPath = SourceFx }, ev, ref result), "误屏蔽其他视觉");
                result = Task.CompletedTask;
                AfterCast(magic, ev, ref result);
                host.Late();
                Check(BeforePath(null, new object[] { hero.Model, SourceFx }, ref result), "施法结束后仍在屏蔽");
                if (variants.TryGetValue(id, out string key))
                {
                    if (id == 25) Check(!BeforeClip(root, ev, ref result) && part == 1, "连续召唤");
                    var clip = new PlayRoleEffectData { FxPathReference = new ClipRef { Key = key } };
                    var victim = id is 15 or 25 ? new object[] { e, new List<BattleRole> { e } } : ev;
                    var native = new TaskCompletionSource<bool>();
                    if (id is 1 or 14 or 16 or 19 or 22)
                    {
                        var damage = new DamageData();
                        damage.EffectShow.EffectShows.Add(clip);
                        var hitArgs = new object[11];
                        hitArgs[0] = hero;
                        hitArgs[1] = list;
                        hitArgs[6] = new List<BattleRole> { t };
                        hitArgs[10] = new List<BattleRole> { e };
                        Check(BeforeDamage(damage, hitArgs, ref result), "伤害被跳过");
                        result = native.Task;
                        AfterDamage(damage, hitArgs, ref result);
                        Check(result == native.Task, "伤害等待被改写");
                    }
                    Check(!BeforeClip(clip, victim, ref result) && spell == id && part == 2 && count == 1, "分支命中");
                    if (id is 1 or 14 or 16 or 19 or 22) Check(first == e && source == hero, "未排除闪避");
                    if (id is 15 or 25) Check(first == e && source == e, "召唤角色错误");
                    if (id == 30)
                    {
                        clip.FxPathReference.Key = "FX_Magic_huoxindiyu_debuff";
                        Check(!BeforeClip(clip, ev, ref result) && part == 3, "惑心负面分支");
                    }
                    native.SetResult(true);
                    lifetime.SetResult(true);
                    host.Late();
                    Check(BeforeClip(clip, victim, ref result), "过期分支");
                }
                else { lifetime.SetResult(true); host.Late(); }
                Check(casts.Count == 0 && hits.Count == 0, "行动未释放");
            }
            StatusChecks(hero, t, e);
            var pulse = new PlayRoleEffectData { FxPath = "Effect/Prefabs/Buff/FX_Buff_120" };
            Check(!BeforeClip(pulse, ev, ref result) && part == 4 && spell == 12, "赤印独立跳伤");
            enabled = false;
            Check(BeforeClip(pulse, ev, ref result), "特效加载失败应回退");
            var hidden = new MagicSkillData { Id = 1 };
            var old = new PlayRoleEffectData { FxPath = SourceFx };
            hidden.Config.EffectShow.EffectShows.Add(old);
            Check(BeforeCast(hidden, ev, ref result) && BeforeClip(old, ev, ref result), "主演出失败应回退");
            ModLifecycleEvents.OnLeaveWorld(default);
            Check(casts.Count == 0 && hits.Count == 0 && clears == 1, "换场清理");
            CoreHelper.IsInNetworkWorld = true;
            enabled = true;
            int prior = draws;
            Check(BeforeCast(hidden, ev, ref result) && BeforeClip(old, ev, ref result) && prior == draws, "联机录制干预");
            return checks;
        }
        void StatusChecks(BattleRole hero, BattleRole t, BattleRole other)
        {
            void Step() { UnityEngine.Time.time += .7f; host.Late(); }
            CoreHelper.ControlledRoleInfo = hero;
            CoreHelper.IsInExplore = true;
            hero.CurFightContent.Allies.Add(hero);
            hero.CurFightContent.CurWaveEnemies.Add(t);
            hero.CurFightContent.CurWaveEnemies.Add(other);
            var shared = new BuffData { Id = 656, CurLayer = 1 };
            shared.Config.OverlayType = EBuffOverlyingType.OverlyLayer;
            t.Data.BuffList.Add(shared);
            Step();
            Check(statuses.Count == 0, "无施法来源的虚弱");
            var action = new BattleActiveBehaviorData { Self = hero, MagicData = new MagicSkillData { Id = 8 } };
            var option = new BattleSkillEvent.BuffChangeOption { BuffId = 656 };
            void Apply(object opt, object src, BattleRole role, Action change, Task work)
            {
                object result = new List<BattleRole> { role };
                var args = new object[] { src };
                StatusTargets(opt, args, ref result);
                change();
                result = work;
                StatusApplied(opt, args, ref result);
                Check(ReferenceEquals(result, work), "不得改写状态任务");
                Step();
            }
            Apply(option, action, t, () => shared.CurLayer++, Task.CompletedTask);
            Check(statuses.Count == 0, "非原版行动误接管");
            var lifetime = new TaskCompletionSource<bool>();
            object token = lifetime.Task;
            BeforeAction(action, null, ref token);
            AfterAction(action, null, ref token);
            Apply(option, action, t, () => { }, Task.CompletedTask);
            Check(statuses.Count == 0, "无变化的状态");
            var work = new TaskCompletionSource<bool>();
            Apply(option, action, t, () => shared.CurLayer++, work.Task);
            Check(statuses.Count == 0, "应等待原任务完成");
            lifetime.SetResult(true);
            work.SetResult(true);
            Step();
            Check(statuses.Count == 1 && statuses[0].Layers == 3 && statuses[0].Role == t, "虚弱实际层数");
            shared.CurLayer--;
            Step();
            Check(statuses[0].Changed > statuses[0].Start && statuses[0].Layers == 2, "动态层数");
            t.Data.BuffList.Clear();
            t.Data.BuffList.Add(new BuffData { Id = 656 });
            Step();
            Check(statuses.Count == 0, "同名状态替换后不延续旧视觉");
            var second = new Buff_BuffChangeOption { BuffId = 112 };
            var veil = new BuffData { Id = 112 };
            Apply(second, new BuffData { Id = 1059 }, other, () => other.Data.BuffList.Add(veil), Task.CompletedTask);
            Check(statuses.Count == 1 && statuses[0].Id == 112 && statuses[0].Layers == 1, "石阵衍生隐匿与零层单例");
            veil.DisableBuff = true;
            Step();
            Check(statuses.Count == 0, "禁用即退场");
            var shield = new BuffData { Id = 131 };
            hero.Data.BuffList.Add(shield);
            Step();
            Check(statuses.Count == 1 && statuses[0].Role == hero, "读档中的法术专用状态");
            hero.IsDeath = true;
            Step();
            Check(statuses.Count == 0, "死亡清理");
            hero.IsDeath = false;
            hero.CurFightContent = null;
            Step();
            Check(statuses.Count == 1, "探索调查员状态");
            CoreHelper.IsInExplore = false;
        }
        public bool Unload()
        {
            OnUnload();
            OnUnload();
            return ModHooks.Keys.Count == 0 && context == null && host.Late == null && released == 1 &&
                ModLifecycleEvents.OnLeaveWorld == null && ModLifecycleEvents.OnEnterHall == null &&
                ModLifecycleEvents.OnEnterWorld == null;
        }
    }
}
