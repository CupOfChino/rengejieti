using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ValennaBattle
{
    internal static class LucioShows
    {
        internal const int PartnerId = 885300;
        internal const string PosePrefix = "lucio_pose_";
        internal const string IdleBreathPrefix = PosePrefix + "idle_breath_";
        internal const string ModelKey = "lucio_partner_model";
        internal const string ReadyBreathPrefix = PosePrefix + "ready_breath_";
        private const string ReadyIdle = "lucio_duel_ready";
        private const float PixelsPerUnit = 550f;
        private const float FramesPerSecond = 30f;
        internal const float PlaybackSpeed = 1.25f;
        internal const float PlaybackFramesPerSecond = FramesPerSecond * PlaybackSpeed;

        private static readonly Lazy<JObject> Definition = new Lazy<JObject>(ReadDefinition);
        private static readonly Dictionary<RoleModel, Playback> Playing = new Dictionary<RoleModel, Playback>();
        private static readonly Color RedEcho = new Color(1f, 0.46f, 0.39f);
        private static readonly Color GoldEcho = new Color(1f, 0.77f, 0.41f);
        private static readonly Color BlueEcho = new Color(0.51f, 0.76f, 1f);
        private static readonly ConditionalWeakTable<RoleModel, ReadyFacing> ReadyFacings =
            new ConditionalWeakTable<RoleModel, ReadyFacing>();
        private static float _nextIdleCheck;

        private sealed class ReadyFacing
        {
            internal bool Original;
            internal bool Applied;
        }

        internal static bool IsPartner(BattleRole role) => role?.Data is RoleData data &&
            (data is PartnerRoleData partner && partner.PartnerId == PartnerId ||
             data.ConfigId == PartnerId && data.ConfigData is PartnerData);

        internal static bool IsFighter(BattleRole role) => IsPartner(role) || ValennaBossEncounter.IsLucio(role);

        internal static bool IsSkill(int id) => id is >= 885301 and <= 885306;
        internal static bool IsAttackSkill(int id) => id is >= 885301 and <= 885304;

        internal static JToken Show(int id) => Definition.Value["shows"].First(entry => (int)entry["id"] == id);
        internal static int RollDie(int id, int index) => UnityEngine.Random.Range(1, 1 + (int)Show(id)["dice"][index]);

        internal static void UpdateIdle()
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (!StrikeSequence.CanContinueBattle(fight) || Time.unscaledTime < _nextIdleCheck) return;
            _nextIdleCheck = Time.unscaledTime + 0.08f;
            foreach (BattleRole role in fight.Allies.Concat(fight.CurWaveEnemies))
            {
                if (!IsFighter(role)) continue;
                if (!LucioBattle.IsPresent(role) || role.CurrentBehaviourData?.IsRunning == true ||
                    !StrikeSequence.HasSprite(role.Model) || Playing.ContainsKey(role.Model)) continue;
                RoleModel model = role.Model;
                string animation = model.SpriteAnim?.CurrentPlayAnimKey;
                if (animation != "idle" && animation != "battle_idle" && animation != ReadyIdle) continue;
                if (!model.CheckSpriteAnimExist(ReadyIdle)) continue;

                BattleRole target = LucioActions.ReadyTarget(fight, role);
                if (target?.Model == null || !PartnerAttackHand.HasDeer(fight, role))
                {
                    RestoreReadyFacing(model);
                    if (animation == ReadyIdle) model.PlayIdle(isFight: true);
                    continue;
                }

                SpriteRenderer body = model.SpriteRender;
                if (!ReadyFacings.TryGetValue(model, out ReadyFacing facing))
                {
                    facing = new ReadyFacing { Original = body.flipX, Applied = body.flipX };
                    ReadyFacings.Add(model, facing);
                }
                if (animation != ReadyIdle) model.PlaySpriteAnim(ReadyIdle, 1f);
                FaceReadyTarget(model, target.Model, facing);
                ExecutionReadyEffect.Attach(role);
            }
        }

        internal static bool ShowingReadyPose(BattleRole role) =>
            role.Model?.SpriteAnim?.CurrentPlayAnimKey == ReadyIdle && role.CurrentBehaviourData?.IsRunning != true &&
            !Playing.ContainsKey(role.Model) && role.Model.SpriteRender?.sprite != null &&
            role.Model.SpriteRender.sprite.name.StartsWith(ReadyBreathPrefix, StringComparison.Ordinal);

        private static void FaceReadyTarget(RoleModel model, RoleModel target, ReadyFacing facing)
        {
            Camera camera = BattleHelper.BattleCam;
            if (camera == null) camera = Camera.main;
            if (camera == null) return;
            Vector3 right = camera.transform.right;
            float side = Vector3.Dot(target.transform.position - model.transform.position, right);
            if (Mathf.Abs(side) <= 0.001f) return;
            // 切图本身朝左。阵位旋转与 flipX 共同决定画面中的实际朝向。
            SpriteRenderer body = model.SpriteRender;
            bool rightInView = Vector3.Dot(body.transform.TransformVector(Vector3.right), right) > 0f;
            facing.Applied = (side > 0f) == rightInView;
            body.flipX = facing.Applied;
        }

        private static void RestoreReadyFacing(RoleModel model)
        {
            if (!ReadyFacings.TryGetValue(model, out ReadyFacing facing)) return;
            if (model.SpriteRender != null && model.SpriteRender.flipX == facing.Applied)
                model.SpriteRender.flipX = facing.Original;
            ReadyFacings.Remove(model);
        }

        [HarmonyPatch(typeof(RoleModel), nameof(RoleModel.PlayIdle))]
        private static class ExitReadyIdle
        {
            private static void Prefix(RoleModel __instance)
            {
                if (!BattleHelper.IsInBattle) RestoreReadyFacing(__instance);
            }
        }

        internal static async Task BindSkills(BattleRole role)
        {
            int available = 0;
            for (int id = 885301; id <= 885306; id++)
            {
                var library = role.Data.BattleSkills;
                var skill = library.Find(entry => entry?.Id == id);
                if (skill == null) await role.AddBattleSkill(id, false, "lucio_companion_skills");
                else if (skill.Config == null) skill.Reload(role);
                if (library.Exists(entry => entry?.Id == id && entry.Config != null)) available++;
            }
            ValennaPlugin.Instance.Report($"卢西奥伙伴技能已就绪 {available}/6");
        }

        private static JObject ReadDefinition()
        {
            using var source = typeof(LucioShows).Assembly.GetManifestResourceStream("ValennaBattle.LucioShows.json");
            using var reader = new StreamReader(source);
            return JObject.Parse(reader.ReadToEnd());
        }

        [HarmonyPatch(typeof(ResourceLibraryData), nameof(ResourceLibraryData._LoadResByExtra))]
        private static class PoseImport
        {
            private static void Postfix(ResourceData __0, int __1, ref Task<object> __result)
            {
                if (__1 != (int)ETextureReferenceType.RoleModelAnim ||
                    __0?.Key?.StartsWith(PosePrefix, StringComparison.Ordinal) != true) return;
                string pose = __0.Key.StartsWith(ReadyBreathPrefix, StringComparison.Ordinal) ? "skill3_3" :
                    __0.Key.StartsWith(IdleBreathPrefix, StringComparison.Ordinal) ? "idle" :
                    __0.Key.Substring(PosePrefix.Length);
                var pivot = Definition.Value["poses"][pose];
                if (pivot != null) __result = ApplyPivot(__result, __0.Key, (float)pivot[0], (float)pivot[1]);
            }

            private static async Task<object> ApplyPivot(Task<object> original, string key, float x, float y)
            {
                object value = await original;
                if (!(value is Sprite sprite) || sprite == null) return value;
                Rect rect = sprite.rect;
                var pivot = new Vector2(x / rect.width, 1f - y / rect.height);
                var result = Sprite.Create(sprite.texture, rect, pivot, PixelsPerUnit, 0, SpriteMeshType.FullRect);
                result.name = key;
                result.texture.filterMode = FilterMode.Bilinear;
                Object.Destroy(sprite);
                return result;
            }
        }

        internal static async Task PlayCounter(BattleRole actor, BattleRole target, bool weakened)
        {
            if (actor.Model != null && Playing.TryGetValue(actor.Model, out Playback active))
            {
                // 当前演出的命中回调也可能触发回击，等原动作收势后按顺序播放。
                active.PendingCounters.Add((target, weakened));
                return;
            }
            var fight = BattleHelper.FightContent;
            await actor.TriggerBuffs(EBuffTriggerType.StrickBackStart);
            try
            {
                if (ReferenceEquals(fight, BattleHelper.FightContent) && LucioBattle.IsPresent(actor) && LucioBattle.IsPresent(target))
                {
                    var result = await LucioGuard.RollCounterAttack(actor, target);
                    if (ReferenceEquals(fight, BattleHelper.FightContent) && LucioBattle.IsPresent(actor) && LucioBattle.IsPresent(target))
                        await Play(LucioAttack.Counter(actor, target, weakened, result), new[] { target });
                }
            }
            finally
            {
                if (ReferenceEquals(fight, BattleHelper.FightContent) && LucioBattle.IsPresent(actor))
                    await actor.TriggerBuffs(EBuffTriggerType.StrickBackFinish);
            }
        }

        internal static async Task Play(LucioAttack attack, BattleRole[] victims)
        {
            var fight = BattleHelper.FightContent;
            var actor = attack.Actor;
            int id = attack.Skill.Id;
            if (!StrikeSequence.CanContinueBattle(fight) || !LucioBattle.IsPresent(actor)) return;
            victims = victims.Where(LucioBattle.IsPresent).ToArray();
            if (victims.Length == 0) return;
            var show = Show(id);
            var hits = new ContactDamage(attack, victims, fight);
            Playback playback = null;
            try
            {
                var visible = victims.Where(role => StrikeSequence.HasSprite(role.Model)).ToArray();
                Camera camera = BattleHelper.BattleCam;
                if (camera == null) camera = Camera.main;
                if (visible.Length == 0 || camera == null || !StrikeSequence.HasSprite(actor.Model) ||
                    Playing.ContainsKey(actor.Model)) return;
                playback = new Playback(actor, visible[0], visible, fight, camera, show, hits, attack.AreaAttack);
                Playing.Add(actor.Model, playback);
                ValennaPlugin.Instance.Report($"卢西奥演出 {id}「{show["name"]}」开始，共 {show["contacts"].Count()} 个伤害段落点");
                try { await playback.Play(); }
                finally { playback.Stop(); }
            }
            catch (Exception error) { ValennaPlugin.Instance.Report(error); }
            finally
            {
                try { await hits.Finish(show["contacts"].Count()); }
                catch (Exception error) { ValennaPlugin.Instance.Report(error); }
            }
            if (playback != null && !hits.Cancelled)
                foreach (var pending in playback.PendingCounters)
                    if (ReferenceEquals(fight, BattleHelper.FightContent) && StrikeSequence.CanContinueBattle(fight) &&
                        LucioBattle.IsPresent(actor) && LucioBattle.IsPresent(pending.Target))
                        await PlayCounter(actor, pending.Target, pending.Weakened);
        }

        // 伤害任务随命中帧开始，同一目标依次结算，模型或相机缺失也不能吞掉已判成功的攻击。
        private sealed class ContactDamage
        {
            private readonly LucioAttack _attack;
            private readonly BattleRole[] _victims;
            private readonly BattleFightContent _fight;
            private readonly Task[] _pending;
            private int _sent;
            internal bool Cancelled;

            internal ContactDamage(LucioAttack attack, BattleRole[] victims, BattleFightContent fight)
            {
                _attack = attack;
                _victims = victims;
                _fight = fight;
                _pending = Enumerable.Repeat(Task.CompletedTask, victims.Length).ToArray();
            }

            internal bool Connected(BattleRole target) => _attack.Connected(target);

            internal Tremor.BurstFeedback Send()
            {
                int index = _sent++;
                var feedback = LucioAttack.IsBurstContact(_attack.Skill.Id, index)
                    ? new Tremor.BurstFeedback(_attack.Actor, _victims, synchronizeDamage: true) : null;
                for (int i = 0; i < _victims.Length; i++)
                    _pending[i] = HitAfter(_pending[i], _victims[i], index, feedback);
                return feedback;
            }

            private async Task HitAfter(Task previous, BattleRole target, int index, Tremor.BurstFeedback feedback)
            {
                try
                {
                    await previous;
                    if (!Cancelled && ReferenceEquals(BattleHelper.FightContent, _fight) && StrikeSequence.CanContinueBattle(_fight) &&
                        !BattleHelper.GameOptionIsBreak) await _attack.Hit(target, index, feedback);
                }
                finally { feedback?.FinishTarget(target); } // 被闪避、免疫或提前阵亡也要结束该目标的等待。
            }

            internal async Task Finish(int count)
            {
                while (_sent < count) Send();
                await Task.WhenAll(_pending);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class StopForRestart
        {
            private static void Prefix(BattleFightContent __instance)
            {
                foreach (Playback playback in Playing.Values.Where(p => p.Fight == __instance).ToArray())
                    playback.Cancel();
            }
        }

        private sealed class Playback
        {
            internal readonly List<(BattleRole Target, bool Weakened)> PendingCounters = new();
            internal readonly BattleFightContent Fight;
            private readonly BattleRole _actor;
            private readonly BattleRole _target;
            private readonly RoleModel _model;
            private readonly RoleModel _targetModel;
            private readonly RoleData _actorData;
            private readonly StrikeSequence.Actor _primary;
            private readonly HitReaction[] _hits;
            private readonly Camera _camera;
            private readonly Transform _view;
            private readonly Transform _parent;
            private readonly SpriteRenderer _body;
            private readonly Vector3 _start;
            private readonly Vector3 _localStart;
            private readonly Vector3 _forward;
            private readonly Vector3 _rowOffset;
            private readonly float _height;
            private readonly float _approach;
            private readonly float _spacing;
            private readonly JToken _formation;
            private readonly JToken _reaction;
            private Vector3 _lastTargetCenter;
            private readonly int _slot;
            private readonly bool _originalFlip;
            private readonly JToken _show;
            private readonly ContactDamage _damage;
            private StrikeSorting _sorting;
            private SkillCamera _skillCamera;
            private StrikeEffects _effects;
            private StrikeEffects _backwardEffects;
            private readonly StrikeAudio _audio = new StrikeAudio();
            private bool _completed;
            private bool _stopped;

            internal Playback(BattleRole actor, BattleRole target, BattleRole[] victims, BattleFightContent fight,
                Camera camera, JToken show, ContactDamage damage, bool areaAttack)
            {
                _damage = damage;
                Fight = fight;
                _actor = actor;
                _target = target;
                _model = actor.Model;
                _targetModel = target.Model;
                _actorData = actor.Data;
                _primary = new StrikeSequence.Actor(target);
                _reaction = Definition.Value["reaction"];
                _formation = areaAttack && victims.Length > 1 ? show["formation"] : null;
                _hits = victims.Select(role => new HitReaction(role == target ? _primary : new StrikeSequence.Actor(role))).ToArray();
                _lastTargetCenter = _formation == null ? _primary.Center : AverageTargetPoint(hit => hit.Actor.Center);
                _body = _model.SpriteRender;
                _camera = camera;
                Transform view = camera.transform;
                _view = view;
                _slot = actor.PositionInBattle;
                _parent = _model.transform.parent;
                _start = _model.transform.position;
                _localStart = _model.transform.localPosition;
                _originalFlip = _body.flipX;
                _height = Mathf.Clamp(_body.transform.TransformVector(Vector3.up * 0.81f).magnitude, 0.40f, 2.2f);
                Vector3 sourceFeet = _model.Trans_Base != null ? _model.BottomPos : _start;
                Vector3 targetFeet = _formation == null ? TargetFeet(_primary) : AverageTargetPoint(hit => TargetFeet(hit.Actor));
                if (_formation != null)
                {
                    Vector3 groupOrigin = AverageTargetPoint(hit => hit.Actor.OriginalWorld);
                    foreach (HitReaction hit in _hits) hit.GatherOffset = groupOrigin - hit.Actor.OriginalWorld;
                    float lastGather = (float)_formation["gather"].Last;
                    JToken minimumGap = _formation["minimumGap"];
                    SeparateFormation(view.right, groupOrigin, lastGather, _height * (float)minimumGap[0]);
                    SeparateFormation(view.up, groupOrigin, lastGather, _height * (float)minimumGap[1]);
                }
                Vector3 gap = targetFeet - sourceFeet;
                _forward = Vector3.Dot(view.right, gap) < 0f ? -view.right : view.right;
                float distance = Vector3.Dot(gap, _forward);
                float spacing = Mathf.Clamp((_body.bounds.size.x + _targetModel.SpriteRender.bounds.size.x) * 0.38f,
                    _height * 0.42f, _height * 0.86f);
                _approach = Mathf.Max(0f, distance - spacing);
                _spacing = distance - _approach;
                _rowOffset = gap - _forward * distance;
                if (target == actor)
                {
                    float facing = ValennaAppearance.ScreenFacing(_body, view.right);
                    _forward = view.right * facing;
                }
                _show = show;
            }

            private static Vector3 TargetFeet(StrikeSequence.Actor actor) =>
                actor.Model.Trans_Base != null ? actor.Model.BottomPos : actor.OriginalWorld;

            private Vector3 AverageTargetPoint(Func<HitReaction, Vector3> point)
            {
                Vector3 sum = Vector3.zero;
                foreach (HitReaction hit in _hits) sum += point(hit);
                return sum / _hits.Length;
            }

            private void SeparateFormation(Vector3 axis, Vector3 center, float amount, float minimumGap)
            {
                var order = _hits.OrderBy(hit => Vector3.Dot(hit.Actor.OriginalWorld - center, axis))
                    .ThenBy(hit => hit.Actor.Role.PositionInBattle).ToArray();
                var positions = order.Select(hit => Vector3.Dot(hit.Actor.OriginalWorld - center, axis) * (1f - amount)).ToArray();
                float[] corrections = FormationCorrections(positions, minimumGap);
                for (int i = 0; i < order.Length; i++)
                    order[i].GatherOffset += axis * (corrections[i] / amount);
            }

            internal static float[] FormationCorrections(float[] positions, float minimumGap)
            {
                // 只扩开不足的间距，随后平移整列，使聚拢中心不偏移。
                var corrections = new float[positions.Length];
                float previous = positions[0];
                for (int i = 1; i < positions.Length; i++)
                {
                    float expanded = Math.Max(positions[i], previous + minimumGap);
                    corrections[i] = expanded - positions[i];
                    previous = expanded;
                }
                float shift = corrections.Sum() / corrections.Length;
                for (int i = 0; i < corrections.Length; i++) corrections[i] -= shift;
                return corrections;
            }

            private bool OwnsModel => _model != null && _actor.Model == _model && ReferenceEquals(_actor.Data, _actorData) &&
                _model.transform.parent == _parent && _actor.PositionInBattle == _slot;

            private bool CanPlay => !_stopped && StrikeSequence.CanContinueBattle(Fight) &&
                !BattleHelper.GameOptionIsBreak && OwnsModel && LucioBattle.IsPresent(_actor) &&
                StrikeSequence.HasSprite(_model);

            internal async Task Play()
            {
                if (!CanPlay) return;
                int skillId = (int)_show["id"];
                bool holdFinisher = skillId is 885302 or LucioActions.Deer;
                Task audio = _audio.Load(skillId, () => CanPlay, _actor);
                if (LucioAttack.IsBurstContact(skillId, 2)) await Task.WhenAll(audio, ValennaEventAudio.Prepare());
                else await audio;
                if (!CanPlay) return;
                var poses = (JArray)_show["poses"];
                var moves = (JArray)_show["movement"];
                var effects = (JArray)_show["effects"];
                var contacts = (JArray)_show["contacts"];
                int lastFrame = (int)_show["length"];
                Color echo = (bool?)_show["blueEcho"] == true ? BlueEcho :
                    (bool?)_show["goldEcho"] == true ? GoldEcho : RedEcho;
                if (_target != _actor)
                {
                    _sorting = new StrikeSorting(_body, _targetModel);
                    _sorting.Refresh();
                }
                _effects = new StrikeEffects(Fight.Room?.RoomEntity?.SceneTipRoot, _body, _forward, _view, _height, false, _sorting);
                _skillCamera = SkillCamera.Begin(_camera, skillId);
                float frame = 0f, delta = 0f;
                int poseIndex = 0, effectIndex = 0, contactIndex = 0;
                int facing = 1;
                while (CanPlay)
                {
                    _audio.Advance(frame / PlaybackFramesPerSecond);
                    _model.transform.position = PositionAt(moves, frame);
                    foreach (HitReaction hit in _hits) hit.Advance(frame);
                    if (_formation == null && _primary.IsCurrent) _lastTargetCenter = _primary.Center;
                    _sorting?.Refresh();
                    if (_sorting != null)
                    {
                        _effects.SetSorting(_sorting.Current);
                        _backwardEffects?.SetSorting(_sorting.Current);
                    }
                    _effects.Advance(delta);
                    _backwardEffects?.Advance(delta);
                    // 短过渡帧也至少让出一帧。刀光时钟继续按参考片推进。
                    if (poseIndex < poses.Count && (int)poses[poseIndex][0] <= frame)
                    {
                        JToken pose = poses[poseIndex++];
                        facing = (int?)pose.ElementAtOrDefault(2) ?? 1;
                        string key = PosePrefix + (string)pose[1];
                        _body.flipX = Vector3.Dot(_body.transform.TransformVector(Vector3.right), _forward * facing) > 0f;
                        if (_model.PlaySpriteAnim(key, 1f) > 0f)
                        {
                            // 原生组件到下一次 Update 才把第一张图交给 SpriteRenderer。
                            Sprite sprite = _model.SpriteAnim.CurrentAnimation.SpriteDatas[0].Sprite;
                            if (sprite != null) _body.sprite = sprite;
                        }
                    }
                    if (_target != _actor) _effects.SampleAttackPose(_body, echo);
                    while (effectIndex < effects.Count && (int)effects[effectIndex][0] <= frame)
                    {
                        JToken cue = effects[effectIndex++];
                        int cueFrame = (int)cue[0];
                        StrikeEffects renderer = Renderer(FacingAt(poses, cueFrame));
                        Vector3 feet = PositionAt(moves, cueFrame);
                        int impactFrame = cueFrame;
                        if ((string)cue[1] == "blade")
                        {
                            foreach (JToken hit in contacts)
                            {
                                int at = (int)hit[0];
                                if (at < cueFrame) continue;
                                if (at <= cueFrame + 3) impactFrame = at;
                                break;
                            }
                        }
                        renderer.DrawLucioEffect(cue, feet, _lastTargetCenter, PositionAt(moves, impactFrame) - feet,
                            (impactFrame - cueFrame) / FramesPerSecond);
                    }
                    while (contactIndex < contacts.Count && (int)contacts[contactIndex][0] <= frame)
                    {
                        int segment = contactIndex++;
                        JToken contact = contacts[segment];
                        int at = (int)contact[0];
                        float strength = (float)contact[1];
                        int direction = FacingAt(poses, at);
                        foreach (HitReaction hit in _hits)
                        {
                            if (!hit.Present) continue;
                            if (!_damage.Connected(hit.Actor.Role))
                            {
                                if (segment == 0)
                                {
                                    hit.Actor.Model.PlayModelAnim("Dodge");
                                    hit.Actor.Model.Hud?.ShowMissTip(hit.Actor.Model.transform);
                                }
                                continue;
                            }
                            Renderer(direction).LucioContact(hit.Actor.Center, strength, (float)contact[2]);
                            float side = Vector3.Dot(hit.Actor.World - PositionAt(moves, at), _forward);
                            hit.Begin(at, _forward * (Mathf.Abs(side) < 0.001f ? direction : Mathf.Sign(side)),
                                _view.up, _height * strength, _reaction);
                            if (_formation != null)
                            {
                                var gather = (JArray)_formation["gather"];
                                if (segment < gather.Count)
                                    hit.Gather(at, (float)gather[segment], (float)_formation["gatherFrames"]);
                                if (segment == contacts.Count - 1)
                                    hit.Return(at + (float)_reaction["durationFrames"], (float)_formation["returnFrames"]);
                            }
                            hit.Advance(frame);
                        }
                        var feedback = _damage.Send();
                        if (holdFinisher && segment == contacts.Count - 1 && feedback != null)
                        {
                            UpdateCamera(frame);
                            while (CanPlay && !feedback.Complete) await new WaitForEndOfFrame();
                        }
                    }

                    UpdateCamera(frame);
                    if (frame >= lastFrame)
                    {
                        _completed = true;
                        break;
                    }
                    await new WaitForEndOfFrame();
                    float next = Mathf.Min(lastFrame, frame + Time.deltaTime * PlaybackFramesPerSecond);
                    // 卡帧时也让每一个列入排表的姿势至少显示一次。
                    if (poseIndex + 1 < poses.Count && next >= (int)poses[poseIndex + 1][0])
                        next = (int)poses[poseIndex][0];
                    // 纵斩和解鹿的末刀要落在两道金弧交叠的位置。低帧率时也画出接触帧。
                    if (holdFinisher && contactIndex == contacts.Count - 1)
                        next = Mathf.Min(next, (int)contacts[contactIndex][0]);
                    delta = (next - frame) / FramesPerSecond;
                    frame = next;
                }
            }

            private StrikeEffects Renderer(int facing) => facing > 0 ? _effects :
                _backwardEffects ??= new StrikeEffects(Fight.Room?.RoomEntity?.SceneTipRoot, _body, -_forward, _view, _height, false, _sorting);

            private void UpdateCamera(float frame)
            {
                if (_skillCamera == null) return;
                Vector3 target = _formation == null ? _lastTargetCenter : AverageTargetPoint(hit =>
                    hit.Present ? hit.Actor.Center : hit.Actor.OriginalWorld + _view.up * (_height * 0.49f));
                Vector3 source = _model.Trans_Center != null ? _model.CenterPos : _body.bounds.center;
                _skillCamera.Advance(frame, source, target, _formation == null ? 1.8f : 1.28f);
            }

            private static int FacingAt(JArray poses, int frame)
            {
                for (int i = poses.Count - 1; i >= 0; i--)
                    if ((int)poses[i][0] <= frame) return (int?)poses[i].ElementAtOrDefault(2) ?? 1;
                return 1;
            }

            private Vector3 PositionAt(JArray moves, float frame)
            {
                for (int i = 1; i < moves.Count; i++)
                {
                    JToken next = moves[i];
                    if ((float)next[0] < frame) continue;
                    JToken previous = moves[i - 1];
                    float t = Mathf.InverseLerp((float)previous[0], (float)next[0], frame);
                    return Vector3.LerpUnclamped(Waypoint(previous), Waypoint(next), Mathf.SmoothStep(0f, 1f, t));
                }
                return Waypoint(moves.Last);
            }

            private Vector3 Waypoint(JToken key)
            {
                float approach = (float)key[1];
                float stride = (float?)key.ElementAtOrDefault(2) ?? 0f;
                float crossing = (float?)key.ElementAtOrDefault(3) ?? 0f;
                return _start + _forward * (approach * _approach + stride * _height + crossing * _spacing) +
                    _rowOffset * Mathf.Clamp01(approach);
            }

            internal void Cancel()
            {
                _damage.Cancelled = true;
                Stop();
            }

            internal void Stop()
            {
                if (_stopped) return;
                _stopped = true;
                Playing.Remove(_model);
                _skillCamera?.Dispose();
                if (_completed) _ = _audio.FinishTail(() => StrikeSequence.CanContinueBattle(Fight));
                else _audio.Dispose();
                foreach (HitReaction hit in _hits) hit.Restore();
                try { _effects?.Dispose(); }
                finally
                {
                    try { _backwardEffects?.Dispose(); }
                    finally { _sorting?.Dispose(); }
                }
                if (!OwnsModel) return;
                _model.transform.localPosition = _localStart;
                _body.flipX = _originalFlip;
                if (LucioBattle.IsPresent(_actor) && !LucioReactions.IsReaction(_model.SpriteAnim?.CurrentPlayAnimKey))
                    _model.PlayIdle(isFight: true);
            }
        }

        private sealed class HitReaction
        {
            internal readonly StrikeSequence.Actor Actor;
            internal Vector3 GatherOffset;
            private float _startFrame = -1f;
            private float _outFrames, _durationFrames;
            private float _gatherStart, _gatherDuration, _gatherFrom, _gatherTo;
            private Vector3 _baseLocal, _lastLocal, _push, _lift;
            private bool _ownsPosition;
            internal bool Present => Actor.IsCurrent && LucioBattle.IsPresent(Actor.Role);

            internal HitReaction(StrikeSequence.Actor actor) => Actor = actor;

            internal void Begin(int frame, Vector3 direction, Vector3 up, float amplitude, JToken reaction)
            {
                if (!_ownsPosition)
                {
                    _baseLocal = _lastLocal = Actor.Model.transform.localPosition;
                    _ownsPosition = true;
                }
                _startFrame = frame;
                _outFrames = (float)reaction["outFrames"];
                _durationFrames = (float)reaction["durationFrames"];
                _push = direction * (amplitude * (float)reaction["push"]);
                _lift = up * (amplitude * (float)reaction["lift"]);
            }

            internal void Gather(float frame, float amount, float duration)
            {
                _gatherFrom = GatherAt(frame);
                _gatherTo = amount;
                _gatherStart = frame;
                _gatherDuration = duration;
            }

            internal void Return(float frame, float duration) => Gather(frame, 0f, duration);

            private float GatherAt(float frame) =>
                Mathf.SmoothStep(_gatherFrom, _gatherTo, Mathf.InverseLerp(_gatherStart, _gatherStart + _gatherDuration, frame));

            internal void Advance(float frame)
            {
                if (!_ownsPosition) return;
                if (!Present || Actor.Model.transform.localPosition != _lastLocal)
                {
                    Restore();
                    return;
                }

                float age = frame - _startFrame;
                float amount = GatherAt(frame);
                if (age >= _durationFrames && amount == 0f && _gatherTo == 0f)
                {
                    Restore();
                    return;
                }

                float t = Mathf.Clamp01(age / _outFrames);
                float returnPhase = Mathf.InverseLerp(_outFrames, _durationFrames, age);
                float recoil = age <= _outFrames ? 1f - Mathf.Pow(1f - t, 3f) : 1f - Mathf.SmoothStep(0f, 1f, returnPhase);
                Transform parent = Actor.Model.transform.parent;
                Vector3 origin = parent == null ? _baseLocal : parent.TransformPoint(_baseLocal);
                Actor.Move(origin + GatherOffset * amount + _push * recoil + _lift * Mathf.Sin(Mathf.PI * t));
                _lastLocal = Actor.Model.transform.localPosition;
            }

            internal void Restore()
            {
                if (!_ownsPosition) return;
                if (Actor.IsCurrent && Actor.Model.transform.localPosition == _lastLocal)
                    Actor.Model.transform.localPosition = _baseLocal;
                _ownsPosition = false;
                _gatherFrom = _gatherTo = 0f;
            }
        }
    }
}
