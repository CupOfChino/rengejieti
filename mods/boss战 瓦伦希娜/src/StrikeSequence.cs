using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed class StrikeSequence
    {
        internal static readonly IReadOnlyDictionary<int, StrikeShow> Clips =
            StrikeProfiles.Shows.ToDictionary(show => show.Id);

        private static readonly HashSet<StrikeSequence> Playing = new HashSet<StrikeSequence>();
        private static readonly HashSet<StrikeSequence> AudioTails = new HashSet<StrikeSequence>();

        private readonly BattleFightContent _fight;
        private readonly StrikeShow _show;
        private readonly Actor _source;
        private readonly Actor _target;
        private readonly Camera _camera;
        private readonly Transform _view;
        private readonly Vector3 _forward;
        private readonly Vector3 _up;
        private readonly float _size;
        private readonly bool _originalFacing;

        private StrikeEffects _effects;
        private StrikeSorting _sorting;
        private SkillCamera _skillCamera;
        private readonly StrikeAudio _audio = new StrikeAudio();
        private float _audioTime;
        private bool _reverseNative;
        private StrikeFootwork _footwork;
        private Sprite _displayedPose;
        private string _stepAction;
        private Task _pendingImpact = Task.CompletedTask;
        private bool _finalImpactStarted;
        private bool _stopped;
        private readonly StrikeResolution _resolution;

        private StrikeSequence(BattleRole actor, BattleRole target, Camera camera,
            StrikeShow show, StrikeResolution resolution)
        {
            _fight = BattleHelper.FightContent;
            _show = show;
            _resolution = resolution;
            _source = new Actor(actor);
            _target = new Actor(target);
            _camera = camera;
            _view = camera.transform;
            Vector3 right = _view.right;
            _forward = right * (Vector3.Dot(_target.OriginalWorld - _source.OriginalWorld, right) < 0f ? -1f : 1f);
            _up = _view.up;
            _size = Mathf.Clamp(_source.Model.SpriteRender.bounds.size.y, 0.45f, 2.2f);
            _originalFacing = _source.Model.SpriteRender.flipX;
        }

        internal static bool CanHit(BattleRole role) =>
            role?.Data != null && !role.IsDeath && !role.IsEscape;

        internal static async Task Play(BattleRole actor, BattleRole target, BattleSkillData skill,
            StrikeShow show, EDiceResult result = EDiceResult.Success, StrikeResolution resolution = null)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (!CanContinueBattle(fight) || !CanHit(actor) || !CanHit(target)) return;

            if (resolution == null)
            {
                resolution = new StrikeResolution(actor, target, skill, result);
                await resolution.Begin();
            }
            resolution.SetTarget(target);
            resolution.Result = result;
            try
            {
                await PlayAnimation(actor, target, show, fight, resolution);
            }
            finally
            {
                await resolution.Finish();
                if (skill.Id == StrikeProfiles.ExecutionId && resolution.HitResolved && CanContinueBattle(fight))
                {
                    if (CanHit(actor)) await ValennaBattleStatus.StartAmmo(actor);
                    await ValennaHunt.FinishExecution(actor, target);
                }
            }
        }

        private static async Task PlayAnimation(BattleRole actor, BattleRole target,
            StrikeShow show, BattleFightContent fight, StrikeResolution resolution)
        {
            RoleModel sourceModel = actor.Model;
            RoleModel targetModel = target.Model;
            Camera camera = BattleHelper.BattleCam;
            if (camera == null) camera = Camera.main;
            if (resolution.CanBurst) _ = ValennaEventAudio.Prepare();
            bool busy = Playing.Any(clip => clip.UsesModel(sourceModel) || clip.UsesModel(targetModel));
            if (!HasSprite(sourceModel) || !HasSprite(targetModel) || camera == null || busy)
            {
                var sourceData = actor.Data;
                var targetData = target.Data;
                ValennaPlugin.Instance.Warn($"跳过出招演出。施放者画面 {HasSprite(sourceModel)}，目标画面 {HasSprite(targetModel)}，战斗相机 {camera != null}，模型占用 {busy}");
                foreach (StrikeCue cue in show.Cues)
                {
                    if (!CanContinueBattle(fight) || !CanHit(actor) || !CanHit(target) ||
                        !ReferenceEquals(sourceData, actor.Data) || !ReferenceEquals(targetData, target.Data)) break;
                    if (cue.Damage) await resolution.Hit(resolution.NextHitBursts ? resolution.CreateBurstFeedback() : null);
                }
                return;
            }

            var sequence = new StrikeSequence(actor, target, camera, show, resolution);
            Playing.Add(sequence);
            await sequence.PlayClip();
        }

        internal static void StopForRestart(BattleFightContent fight)
        {
            foreach (StrikeSequence sequence in Playing.Where(clip => ReferenceEquals(clip._fight, fight)).ToArray())
                sequence.StopPresentation();
            foreach (StrikeSequence sequence in AudioTails.Where(clip => ReferenceEquals(clip._fight, fight)).ToArray())
                sequence._audio.Dispose();
        }

        // 原版换模型会停用 RoleModel 组件，SpriteAnim 仍从独立的组件播放。
        internal static bool HasSprite(RoleModel model) =>
            model != null && model.SpriteRender != null && model.SpriteRender.gameObject.activeInHierarchy;

        internal static bool StandingFlipX(RoleModel model, SpriteRenderer body)
        {
            foreach (StrikeSequence clip in Playing)
                if (clip._source.Model == model && clip._source.IsCurrent)
                    return clip._originalFacing;
            return body.flipX;
        }

        private static bool IsCurrentBattle(BattleFightContent fight) =>
            fight != null && BattleHelper.IsInBattle && ReferenceEquals(BattleHelper.FightContent, fight);

        internal static bool CanContinueBattle(BattleFightContent fight) =>
            IsCurrentBattle(fight) && !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak;

        private bool UsesModel(RoleModel model) =>
            IsCurrentBattle(_fight) && ((_source.Model == model && _source.IsCurrent) ||
                (_target.Model == model && _target.IsCurrent));

        private bool CanAnimate() =>
            !_stopped && CanContinueBattle(_fight) && _source.IsCurrent && _target.IsCurrent &&
            CanHit(_source.Role) && CanHit(_target.Role) && HasSprite(_source.Model) && HasSprite(_target.Model);

        private async Task PlayClip()
        {
            bool completed = false;
            try
            {
                if (!CanAnimate()) return;
                _ = _audio.Load(_show.Id, CanAnimate, _source.Role);
                if (!CanAnimate()) return;

                var body = _source.Model.SpriteRender;
                _skillCamera = SkillCamera.Begin(_camera, _show.Id);
                float spacing = Mathf.Clamp(
                    (body.bounds.size.x + _target.Model.SpriteRender.bounds.size.x) * 0.38f,
                    _size * 0.42f, _size * 0.86f);
                if (_show.Id == 885121)
                {
                    float distance = Vector3.Dot(_target.OriginalWorld - _source.OriginalWorld, _forward);
                    spacing = Mathf.Max(spacing, Mathf.Min(_size * 1.12f, distance));
                }
                Vector3 close = _target.OriginalWorld - _forward * spacing;
                _sorting = new StrikeSorting(body, _target.Model);
                _sorting.Refresh();
                _effects = new StrikeEffects(_fight.Room?.RoomEntity?.SceneTipRoot, body, _forward, _view,
                    _size, _show.Id == 885121, _sorting);
                // 原始切图朝模型局部左侧。敌方的原版站位会把整个模型转 180 度。
                body.flipX = Vector3.Dot(body.transform.TransformVector(Vector3.right), _forward) > 0f;
                _effects.OpenNative(_show.Id);
                string style = _effects.UsesNative ? "原件分层" : _effects.HasTextured ? "贴图扫斩"
                    : _effects.HasRibbon ? "分节网格"
                    : (_effects.HasStrokeMaterial ? "线条着色器" : "序列帧");
                ValennaPlugin.Instance.Report($"瓦伦希娜刀光 {style}，模型高度 {_size:F2}");
                _displayedPose = body.sprite;
                _effects.SampleAttackPose(body, TrailColor);
                _footwork = body.gameObject.AddComponent<StrikeFootwork>();
                _footwork.BeforeRender = UpdateDisplayedPose;
                StrikeOpenings opening = StrikeOpenings.For(_show);
                StrikeCue first = _show.Cues[0];
                float drawTime = opening.Duration;
                float approachTime = StrikeProfiles.ApproachDuration(_show.Id);
                // 解鹿的整句台词由首个 Animate 在第 0 帧起播，拔剑、连斩和回位都走分镜时钟。
                TryPose(_source.Model, StrikeProfiles.OpeningPose(_show), "valenna_draw", "battle_idle", "idle");
                if (!_effects.UsesNative)
                {
                    _effects.Prime(body, opening);
                    if (_show.Charged)
                    {
                        _effects.ExecutionOpening(_source.Center, opening);
                        _effects.LeadCue(first, () => _source.Center, drawTime);
                    }
                    else
                        _effects.ApproachWind(() => _source.Center, drawTime - StrikeProfiles.SweepPoseLead,
                            approachTime + StrikeProfiles.SweepPoseLead);
                }

                Vector3? firstSweepCenter = null;
                float beforeFirst = first.SweepLead - first.Windup;
                void BeforeFirstSweep(float timeToPose)
                {
                    float age = beforeFirst - timeToPose;
                    if (_effects.UsesNative || beforeFirst <= 0f || age < 0f || firstSweepCenter.HasValue) return;

                    // 在即将近身的位置先画第一道刃，人物在本段结束时才进入出刀姿势。
                    Vector3 closeCenter = _source.Center + (close - _source.World);
                    firstSweepCenter = _effects.HasTextured ? closeCenter :
                        Vector3.Lerp(closeCenter, _target.Center, 0.56f) - _up * (_size * 0.04f);
                    _effects.BeginSweep(first, firstSweepCenter.Value, 60f, -26f, age, _show.Id == StrikeProfiles.ExecutionId);
                }
                if (!await Animate(drawTime, t =>
                {
                    DrawBlade(-32f + 12f * t, Ease(t), t);
                    if (_show.Charged) BeforeFirstSweep(drawTime * (1f - t));
                })) return;

                if (_show.Charged)
                {
                    // 处置先原地亮刃，第一刀才切到目标身前。
                    _source.Move(close);
                }
                else
                {
                    // 解兔也先走通用冲步，到近身位后才立剑起环。
                    TryPose(_source.Model, StrikeProfiles.ApproachPose(_show), "move");
                    if (!_effects.UsesNative) _effects.LeadCue(first, () => _source.Center, approachTime);
                    if (!await Animate(approachTime, t =>
                    {
                        _source.Move(Vector3.Lerp(_source.OriginalWorld, close, Ease(t)));
                        DrawBlade(-20f, 1f, 0.95f);
                        BeforeFirstSweep(approachTime * (1f - t));
                    })) return;
                }

                for (int index = 0; index < _show.Cues.Length; index++)
                {
                    if (!CanAnimate()) return;
                    StrikeCue cue = _show.Cues[index];
                    StrikeCue next = index + 1 < _show.Cues.Length ? _show.Cues[index + 1] : null;
                    bool elephantFinisher = _show.Id == 885128 && next == null;
                    if (!await PlayBeat(cue, next, elephantFinisher, index == 0 ? firstSweepCenter : null)) return;
                }
                if (!CanAnimate()) return;

                Vector3 fromSource = _source.World;
                Vector3 fromTarget = _target.World;
                _stepAction = null;
                TryPose(_source.Model, StrikeProfiles.ReturnPose(_show), "valenna_recover", "move", "walk");
                float returnTime = StrikeProfiles.ReturnTime;
                float afterglow = _effects.HasTextured ? StrikeProfiles.ReturnAfterglow : 0f;
                completed = await Animate(returnTime, t =>
                {
                    _source.Move(Vector3.Lerp(fromSource, _source.OriginalWorld, Ease(t)));
                    _target.Move(Vector3.Lerp(fromTarget, _target.OriginalWorld, Ease(t)));
                    DrawBlade(18f - 35f * t, 1f, 1f - Mathf.Clamp01(t * 2.5f));
                });
                if (completed && afterglow > 0f)
                    completed = await Animate(afterglow);
            }
            finally
            {
                // 最后一击击倒目标时，受击动作可以提前结束，已经起播的音效仍有尾音。
                bool finishedWithDefeat = _finalImpactStarted && !_pendingImpact.IsFaulted &&
                    !_pendingImpact.IsCanceled && _target.Role.IsDeath && CanHit(_source.Role);
                try { StopPresentation((completed || finishedWithDefeat) && CanContinueBattle(_fight)); }
                finally { await _pendingImpact; }
            }
        }

        private void StopPresentation(bool finishAudio = false)
        {
            if (_stopped) return;
            _stopped = true;
            Playing.Remove(this);
            _skillCamera?.Dispose();
            if (finishAudio) _ = FinishAudioTail();
            else _audio.Dispose();
            if (_footwork != null)
            {
                _footwork.BeforeRender = null;
                UnityEngine.Object.Destroy(_footwork);
            }

            try { _effects?.Dispose(); }
            finally { _sorting?.Dispose(); }
            if (_effects == null || !IsCurrentBattle(_fight)) return;

            _source.Restore();
            _target.Restore();
            if (!_source.IsCurrent) return;
            var body = _source.Model.SpriteRender;
            if (body != null) body.flipX = _originalFacing;
            if (CanHit(_source.Role)) _source.Model.PlayIdle(isFight: true);
        }

        private async Task FinishAudioTail()
        {
            AudioTails.Add(this);
            try
            {
                await _audio.FinishTail(() => CanContinueBattle(_fight));
            }
            finally
            {
                AudioTails.Remove(this);
            }
        }

        private async Task<bool> WaitForImpact()
        {
            // 命中仍在结算时继续推进余光。确认死亡后先释放画面，再等原版结算结束。
            while (!_pendingImpact.IsCompleted && CanAnimate())
            {
                await new WaitForEndOfFrame();
                if (CanAnimate())
                {
                    float step = FrameStep;
                    _effects.Advance(step);
                    DrawNative(step, tails: true);
                }
            }
            if (!CanAnimate()) return false;
            await _pendingImpact;
            return CanAnimate();
        }

        private async Task<bool> PlayBeat(StrikeCue cue, StrikeCue next, bool elephantFinisher, Vector3? sweepCenter)
        {
            _stepAction = null;
            StrikeBeat beat = cue.Beat;
            if (_show.Charged && beat == StrikeBeat.Volley) return await PlayExecutionFinish(cue);
            bool elephant = _show.Id == 885128;
            bool custom = !_effects.UsesNative || elephantFinisher || (elephant && cue.Pose == "valenna_elephant_spin");
            if (cue.PauseBeforePose != null)
            {
                TryPose(_source.Model, cue.PauseBeforePose);
                if (custom)
                {
                    _effects.BraceWind(_source.Center);
                    _effects.LeadCue(cue, () => _source.Center, StrikeProfiles.BeatPause);
                }
                if (!await Animate(StrikeProfiles.BeatPause)) return false;
            }

            bool shot = StrikeEffects.IsStraight(beat);
            bool thrust = beat == StrikeBeat.Thrust;
            bool passing = cue.PassDistance > 0f;
            bool stationary = cue.Pose == "valenna_rabbit_open";
            float fromAngle = beat == StrikeBeat.Rising ? -78f : 60f;
            float impactAngle = beat == StrikeBeat.Rising ? 37f : -26f;
            if (shot) fromAngle = impactAngle = 3f;

            Vector3 fromSource = _source.World;
            float gap = Vector3.Dot(_target.World - fromSource, _forward);
            float travel = _size * (thrust ? cue.ThrustTravel : 0.10f);
            if (passing) travel = Mathf.Max(0f, gap - _size * 0.19f);
            Vector3 finish = fromSource + _forward * travel;
            string legacyPose = beat switch
            {
                StrikeBeat.Crosscut => "valenna_crosscut",
                StrikeBeat.Rising or StrikeBeat.Orbit => "valenna_rise",
                StrikeBeat.Thrust => "valenna_dash",
                _ => "valenna_muzzle"
            };
            string action = StrikeProfiles.ActionPose(cue);
            if (!TryPose(_source.Model, action, legacyPose, "attack", "battle_attack"))
                _source.Model.PlayModelAnim("Attack");
            var animation = _source.Model.SpriteAnim;
            bool poseSteps = !passing && animation != null && animation.CurrentPlayAnimKey == action &&
                animation.CurrentAnimation?.SpriteDatas?.Count > 0 && !animation.CurrentAnimation.IsUseOldMode &&
                animation.CurrentAnimation.SpriteDatas[0]?.Sprite != null;
            if (poseSteps) _stepAction = action;
            if (custom) _effects.TurningSweeps(cue, () => _source.Center);
            if (custom && elephant && cue.Pose == "valenna_elephant_prepare")
                _effects.ElephantGather(() => Grip(_forward), cue.Windup + cue.Hold);
            bool shotStarted = false;
            float lightAt = cue.Windup - cue.SweepLead;
            float shotLead = cue.SplitThrust || cue.TwinThrust ? 3f * StrikeProfiles.SweepInterval
                : passing ? StrikeProfiles.PassingThrustLead : StrikeProfiles.SweepPoseLead;
            float shotAt = cue.Windup - shotLead;

            Vector3 ShotOrigin(Vector3 hit, Vector3 offset)
            {
                Vector3 point = Muzzle(_forward, cue.SplitThrust, cue.RaisedBlade) + offset;
                if (passing)
                    point -= _forward * Mathf.Max(0f, Vector3.Dot(point - hit, _forward) + _size * 0.13f);
                return point;
            }
            if (!await Animate(cue.Windup, t =>
            {
                float elapsed = cue.Windup * t;
                if (!poseSteps && !stationary)
                {
                    float advance = Mathf.Clamp01((elapsed - cue.Preparation) / (cue.Windup - cue.Preparation));
                    float lean = cue.Preparation > 0f
                        ? Ease(Mathf.Clamp01(elapsed / cue.Preparation)) * (1f - advance) * _size * 0.13f
                        : 0f;
                    _source.Move(Vector3.Lerp(fromSource, finish, Ease(advance)) - _forward * lean);
                }
                DrawBlade(Mathf.Lerp(fromAngle, impactAngle, Ease(t)), 1f, 1f);
                float age = elapsed - lightAt;
                if (custom && cue.Sweep && (!shot || thrust) && !sweepCenter.HasValue && age >= 0f)
                {
                    sweepCenter = _effects.HasTextured
                        ? _source.Center
                        : Vector3.Lerp(_source.Center, _target.Center, 0.56f) - _up * (_size * 0.04f);
                    _effects.BeginSweep(cue, sweepCenter.Value, fromAngle, impactAngle, age,
                        _show.Id == StrikeProfiles.ExecutionId,
                        cue.Pose is "valenna_rabbit_pass" or "valenna_point_pass" ? () => _source.World : null);
                }
                if (custom && shot && !shotStarted && elapsed >= shotAt)
                {
                    shotStarted = true;
                    Vector3 hit = _target.Center;
                    Vector3 muzzle = ShotOrigin(hit, poseSteps ? Vector3.zero : finish - _source.World);
                    float shotAge = elapsed - shotAt;
                    if (!cue.TwinThrust) _effects.BeginStraight(cue, muzzle, hit, _forward, shotAge);
                    _effects.RepeatThrust(cue, muzzle, hit, _forward, shotAge, () => _source.World);
                    if (elephant && beat == StrikeBeat.Volley)
                        _effects.ElephantRay(muzzle, hit, cue.Scale, shotAge);
                }
            }, exactEnd: cue.BurstPeak > 0f)) return false;

            Vector3 contact = _target.Center;
            Vector3 targetBeforeHit = _target.World;
            Vector3 sourceBeforeHit = _source.World;
            float recoil = _size * (shot ? 0.28f : 0.18f);
            float push = cue.Damage ? (elephantFinisher ? _size * StrikeProfiles.ElephantKnockback : recoil) : 0f;
            Vector3 origin = shot ? ShotOrigin(contact, default) : Grip(_forward);
            if (custom) _effects.Impact(cue, origin, contact, fromAngle, impactAngle, sweepCenter, _forward, leaveScar: false, miss: _resolution.Miss);
            if (_show.Id == 885126 && next == null && _resolution.HasFocus)
                _effects.ReleaseWeaponRing(() => ValennaAppearance.DeerWeaponPoint(_source.Model.SpriteRender),
                    cue.Scale, cue.Hold);
            if (elephantFinisher) _effects.ElephantFinishWind(_source.Center, contact, cue.Scale);
            Task fallback = custom && !_resolution.Miss && !_effects.HasTextured && !_effects.HasStrokeMaterial && !shot
                ? _target.Model.PlayFx("valenna_arc_preview", "idle", false, ERolePointType.Center)
                : Task.CompletedTask;
            if (cue.Damage && _resolution.NextHitBursts)
            {
                if (!await HitAtBurstPeak(cue, fallback)) return false;
            }
            else
            {
                _pendingImpact = cue.Damage ? Task.WhenAll(_resolution.Hit(), fallback) : fallback;
                _finalImpactStarted = next == null && cue.Damage;
                if (!CanAnimate()) return false;
            }

            float passTravel = passing
                ? Mathf.Max(0f, Vector3.Dot(targetBeforeHit - sourceBeforeHit, _forward) + push + _size * cue.PassDistance)
                : 0f;
            float passMoveTime = cue.PassMoveTime > 0f ? Mathf.Min(cue.PassMoveTime, cue.Hold) : 0.73f * cue.Hold;
            float recoilTime = cue.RecoilTime > 0f ? Mathf.Min(cue.RecoilTime, cue.Hold) : cue.Hold;
            if (next != null && (custom || (elephant && next.Pose == "valenna_elephant_spin")))
                _effects.LeadCue(next, () => _source.Center,
                    cue.Hold + (cue.PauseAfter ? StrikeProfiles.BeatPause : 0f),
                    reverse: _show.Charged && next.Beat == StrikeBeat.Volley,
                    flash: next.PauseBeforePose == null);
            // 受击推退沿出招方向。逻辑上的阵位号始终由游戏管理。
            float remaining = cue.Hold - cue.BurstPeak;
            if (!await Animate(remaining, t =>
            {
                float elapsed = t * remaining;
                if (cue.Damage)
                {
                    float recoilPhase = Mathf.Clamp01(elapsed / recoilTime);
                    float progress = 1f - (1f - recoilPhase) * (1f - recoilPhase) * (1f - recoilPhase);
                    Vector3 lift = _up * (_size * 0.05f * Mathf.Sin(Mathf.PI * recoilPhase));
                    if (!_resolution.Miss) _target.Move(targetBeforeHit + _forward * (push * progress) + lift);
                    if (!passing && !poseSteps)
                        _source.Move(sourceBeforeHit + _forward * (recoil * progress * (shot ? -0.38f : 0.30f)));
                }
                if (passing)
                {
                    _source.Move(sourceBeforeHit + _forward * (passTravel * Ease(Mathf.Clamp01(elapsed / passMoveTime))));
                }
                DrawBlade(impactAngle + (shot ? 12f : 21f) * t, 1f, 1f);
            })) return false;
            if (passing)
            {
                float side = Vector3.Dot(_source.World - _target.World, _forward);
                ValennaPlugin.Instance.Report($"{_show.Name}穿过目标，已越过目标 {side:F2}");
            }
            if (cue.PauseAfter && !await Animate(StrikeProfiles.BeatPause)) return false;
            return await WaitForImpact();
        }

        private async Task<bool> PlayExecutionFinish(StrikeCue cue)
        {
            SpriteRenderer body = _source.Model.SpriteRender;
            Vector3 direction = -_forward;
            if (!_effects.UsesNative) _effects.BraceWind(_source.Center, reverse: true);
            if (!await Animate(StrikeProfiles.SweepPoseLead)) return false;
            _reverseNative = true;
            TryPoseFacing(_source.Model, direction, "valenna_finish_brace", "valenna_finish_volley");
            if (!await Animate(StrikeProfiles.BeatPause)) return false;

            Vector3 from = _source.World;
            Vector3 tip = ValennaAppearance.ExecutionBladeTip(body);
            Bounds targetBounds = _target.Model.SpriteRender.bounds;
            Vector3 center = _target.Center;
            float torso = Mathf.Clamp(targetBounds.extents.y * 0.40f, 0.04f, _size * 0.20f);
            Vector3 contact = center + _up * Mathf.Clamp(Vector3.Dot(tip - center, _up), -torso, torso);
            float depth = Mathf.Min(_size * 0.08f, targetBounds.extents.x * 0.27f);
            Vector3 correction = contact + direction * depth - tip;
            // 剑尖可以插入目标，脚下落点仍要留在目标背后。
            float rearGap = Vector3.Dot(from - _target.World, _forward);
            float advance = Mathf.Min(Vector3.Dot(correction, direction), rearGap - _size * 0.12f);
            Vector3 finish = from + direction * advance + _up * Vector3.Dot(correction, _up);

            TryPoseFacing(_source.Model, direction, "valenna_finish_insert", "valenna_finish_volley");
            if (!_effects.UsesNative) _effects.ExecutionInsert(_source.Center, contact, cue.Scale);
            if (!await Animate(cue.Windup, t =>
            {
                _source.Move(Vector3.Lerp(from, finish, Ease(t)));
                DrawBlade(0f, 1f, 1f, reverse: true);
            })) return false;

            TryPoseFacing(_source.Model, direction, "valenna_finish_pin", "valenna_finish_volley");
            if (!_effects.UsesNative) _effects.PinBlade(body, contact, cue.Scale);
            if (!_effects.UsesNative) _effects.LeadCue(cue, () => _source.Center, StrikeProfiles.BeatPause, reverse: true);
            ValennaPlugin.Instance.Report($"处置从身后推进 {advance:F2}，距目标背后 {rearGap - advance:F2}，刺入后蓄光");
            if (!await Animate(StrikeProfiles.BeatPause)) return false;

            Vector3 targetBeforeHit = _target.World;
            Vector3 origin = ValennaAppearance.GunPoint(body) ?? Muzzle(direction, true);
            TryPoseFacing(_source.Model, direction, StrikeProfiles.ActionPose(cue), "valenna_muzzle", "attack");
            if (!_effects.UsesNative) _effects.ReleaseMuzzleRing(body, cue.Scale);
            if (!_effects.UsesNative) _effects.Impact(cue, origin, contact, 0f, 0f, null, direction, leaveScar: true);
            if (!await HitAtBurstPeak(cue, Task.CompletedTask)) return false;
            float remaining = cue.Hold - cue.BurstPeak;
            if (!await Animate(remaining, t =>
            {
                float airborne = Mathf.Clamp01(t * remaining / StrikeProfiles.ExecutionKnockbackTime);
                float distance = 1f - (1f - airborne) * (1f - airborne) * (1f - airborne);
                Vector3 lift = _up * (_size * 0.16f * Mathf.Sin(Mathf.PI * airborne));
                _target.Move(targetBeforeHit + direction * (_size * 0.76f * distance) + lift);
            })) return false;
            return await WaitForImpact();
        }

        private async Task<bool> HitAtBurstPeak(StrikeCue cue, Task fallback)
        {
            _pendingImpact = fallback;
            if (cue.BurstPeak > 0f && !await Animate(cue.BurstPeak, exactEnd: true)) return false;
            var feedback = _resolution.CreateBurstFeedback();
            _finalImpactStarted = true;
            Task damage = _resolution.Hit(feedback);
            _pendingImpact = Task.WhenAll(damage, fallback);
            while (feedback != null && !feedback.Complete && !damage.IsCompleted && CanAnimate()) await new WaitForEndOfFrame();
            if (CanContinueBattle(_fight) && _target.Role.IsDeath) await new WaitForEndOfFrame();
            return CanAnimate();
        }

        private Color TrailColor => _show.Id == 885124
            ? new Color(1f, 0.77f, 0.42f)
            : new Color(0.97f, 0.50f, 0.47f);

        private Vector3 Grip(Vector3 forward) =>
            _source.Center + forward * (_size * 0.16f) - _up * (_size * 0.09f);

        private Vector3 Muzzle(Vector3 forward, bool finisher, bool raisedBlade = false)
        {
            Vector3? muzzle = ValennaAppearance.GunPoint(_source.Model.SpriteRender);
            if (muzzle.HasValue) return muzzle.Value;
            float reach = 0.56f;
            float height = StrikeProfiles.MuzzleHeight;
            if (finisher)
            {
                reach = 0.24f;
                height = StrikeProfiles.FinishMuzzleHeight;
            }
            else if (raisedBlade)
            {
                reach = 0.73f;
                height = StrikeProfiles.RaisedMuzzleHeight;
            }
            return _source.Center + (forward * reach + _up * height) * _size;
        }

        private void DrawBlade(float angle, float length, float alpha, bool reverse = false)
        {
            if (_effects.UsesNative) return;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 forward = reverse ? -_forward : _forward;
            Vector3 direction = forward * Mathf.Cos(radians) + _up * Mathf.Sin(radians);
            _effects.DrawBlade(Grip(forward), direction, length, alpha);
        }

        private static float FrameStep => Mathf.Min(Time.deltaTime, 0.05f) * StrikeProfiles.PlaybackRate;

        private void UpdateDisplayedPose()
        {
            if (!CanAnimate()) return;
            _sorting.Refresh();
            _effects.SetSorting(_sorting.Current);
            SpriteRenderer body = _source.Model.SpriteRender;
            Sprite current = body.sprite;
            if (current == null) return;
            if (_stepAction != null && _displayedPose != current &&
                _source.Model.SpriteAnim?.CurrentPlayAnimKey == _stepAction)
            {
                float step = StrikeFootwork.Step(_stepAction, _displayedPose?.name, current.name) * _size;
                // 留出目标身前的站位，真正穿身的段落单独走自己的轨迹。
                float room = Vector3.Dot(_target.World - _source.World, _forward) - _size * 0.18f;
                step = Mathf.Min(step, Mathf.Max(0f, room));
                if (step != 0f)
                {
                    _source.Move(_source.World + _forward * step);
                    // LateUpdate 修正足步时，挂点跟到新位置，分镜时间不前进。
                    DrawNative(0f, tails: true);
                }
            }
            _displayedPose = current;
            _effects.SampleAttackPose(body, TrailColor);
        }

        private void DrawNative(float time, bool tails = false)
        {
            if (_effects.UsesNative)
                _effects.DrawNative(time, _source.Model.SpriteRender.transform.position, _target.Center,
                    _reverseNative, _resolution.Miss, tails);
        }

        private async Task<bool> Animate(float duration, Action<float> frame = null, bool exactEnd = false)
        {
            if (!CanAnimate()) return false;
            float elapsed = 0f;
            _effects.Advance(0f, frame);
            DrawNative(_audioTime);
            _audio.Advance(_audioTime);
            _skillCamera?.Advance(_audioTime, _source.Center, _target.Center);
            while (elapsed < duration)
            {
                await new WaitForEndOfFrame();
                if (!CanAnimate()) return false;
                float step = exactEnd ? Mathf.Min(FrameStep, duration - elapsed) : FrameStep;
                elapsed += step;
                _effects.Advance(step, frame, Mathf.Clamp01(elapsed / duration));
                float at = _audioTime + Mathf.Min(elapsed, duration);
                DrawNative(at);
                _audio.Advance(at);
                _skillCamera?.Advance(at, _source.Center, _target.Center);
            }
            _audioTime += duration;
            return true;
        }

        private static float Ease(float t) => t * t * (3f - 2f * t);

        private bool TryPose(RoleModel model, params string[] keys) => TryPoseFacing(model, _forward, keys);

        private static bool TryPoseFacing(RoleModel model, Vector3 direction, params string[] keys)
        {
            foreach (string key in keys)
            {
#if DEP_CURRENT
                if (model.SpriteAnim?.CheckExitAnim(key) != true) continue;
#else
                if (!model.CheckSpriteAnimExist(key)) continue;
#endif
                SpriteRenderer body = model.SpriteRender;
                body.flipX = Vector3.Dot(body.transform.TransformVector(Vector3.right), direction) > 0f;
                float duration = model.PlaySpriteAnim(key, StrikeProfiles.PlaybackRate);
                PlaySpriteAnimation anim = model.SpriteAnim;
                SpriteAnimationData clip = anim?.CurrentAnimation;
                // Play 只重置计时器。通用冲步必须从第一帧显示移动图，切割等专用动作沿用原时序。
                if (anim != null && anim.CurrentPlayAnimKey == key && clip != null && !clip.IsUseOldMode &&
                    clip.SpriteDatas?.Count > 0 && key == "valenna_dash")
                {
                    Sprite sprite = clip.SpriteDatas[0].Sprite;
                    if (sprite != null) body.sprite = sprite;
                }
                if (duration > 0f && clip != null && !clip.IsUseOldMode && clip.SpriteDatas?.Count > 1)
                {
                    // 原生 Update 先计时再显示。短起势至少留给当前帧率一次绘制机会。
                    anim.CurDuration = Mathf.Max(anim.CurDuration, FrameStep);
                }
                return true;
            }
            return false;
        }

        internal sealed class Actor
        {
            internal readonly BattleRole Role;
            internal readonly RoleModel Model;
            internal readonly Vector3 OriginalWorld;
            private readonly Transform _parent;
            private readonly Vector3 _originalLocal;
            private readonly int _slot;
            private readonly RoleData _data;

            internal Actor(BattleRole role)
            {
                Role = role;
                _data = role.Data;
                Model = role.Model;
                Transform root = Model.transform;
                _parent = root.parent;
                _originalLocal = root.localPosition;
                _slot = role.PositionInBattle;
                OriginalWorld = root.position;
            }

            internal bool IsCurrent => Model != null && Role.Model == Model && ReferenceEquals(Role.Data, _data) &&
                Model.transform.parent == _parent && Role.PositionInBattle == _slot;
            internal Vector3 World => Model.transform.position;
            internal Vector3 Center => Model.Trans_Center != null ? Model.CenterPos : Model.SpriteRender.bounds.center;

            internal void Move(Vector3 position)
            {
                if (IsCurrent) Model.transform.position = position;
            }

            internal void Restore()
            {
                if (IsCurrent) Model.transform.localPosition = _originalLocal;
            }
        }
    }
}
