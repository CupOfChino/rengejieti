using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game;
using UnityEngine;

namespace BusCombat
{
    // 每次播放单独传入，作者只覆盖所需的环节。返回的外部 Sprite 仍归调用方。
    public sealed class Playback
    {
        public float Speed = 1, Height;
        public string RestAction = "idle";
        public Func<float, Step, Step> Movement;
        public Func<string, float, Sprite> SpriteFor;
        public Action<RoleModel, Step> Pose;
        public Action<float, Step> Frame;
        public Func<int, Task> Hit;
        public Func<EffectLayer, SpriteRenderer, float, bool> Draw;
    }

    public static class CombatMotion
    {
        private static readonly HashSet<RoleModel> Busy = new();
        // 和角色指令保持同一 Unity 主线程。动画只动显示模型，未经委托不结算任何伤害。
        public static async Task<bool> Play(BattleRole actor, BattleRole target, CombatClip clip,
            Playback options = null, CancellationToken cancel = default)
        {
            if (clip == null) throw new ArgumentNullException(nameof(clip));
            clip.Validate();
            options ??= new Playback();
            if (!(options.Speed > 0 && options.Speed <= 100)) throw new ArgumentOutOfRangeException(nameof(options.Speed));
            var fight = BattleHelper.FightContent;
            if (cancel.IsCancellationRequested || fight == null || actor == target || !BattleStatus.CanHit(actor) ||
                !BattleStatus.CanHit(target) || actor.Model?.SpriteRender == null || target.Model?.SpriteRender == null)
                return false;
            var a = new Actor(actor);
            var b = new Actor(target);
            var body = actor.Model.SpriteRender;
            bool originalFacing = body.flipX;
            var right = body.transform.TransformVector(Vector3.right).normalized;
            var up = body.transform.TransformVector(Vector3.up).normalized;
            float gap = Vector3.Dot(b.OriginalWorld - a.OriginalWorld, right);
            var forward = gap < 0 ? -right : right;
            float height = options.Height > 0 ? options.Height : body.bounds.size.y;
            if (height <= .0001f || !Busy.Add(a.Model)) return false;
            bool Current() => !cancel.IsCancellationRequested && a.IsCurrent && b.IsCurrent &&
                BattleHelper.FightContent == fight && BattleHelper.IsInBattle && !fight.IsFightOver &&
                !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak && BattleStatus.CanHit(actor);
            bool posed = false;
            try
            {
                using var effects = new ClipRenderer(clip, options, body, target.Model.SpriteRender);
                float t = 0;
                int nextHit = 0;
                string previous = null;
                while (Current())
                {
                    Step step = clip.Sample(t);
                    step = options.Movement?.Invoke(t, step) ?? step;
                    var offset = (forward * step.x + up * step.y) * (height / 184f);
                    a.Move(Vector3.LerpUnclamped(a.OriginalWorld, b.OriginalWorld, step.reach) + offset);
                    if (step.face != 0) body.flipX = Vector3.Dot(right, forward) * step.face > 0;
                    if (previous != step.action)
                    {
                        previous = step.action;
                        if (options.Pose != null) { posed = true; options.Pose(a.Model, step); }
#if DEP_CURRENT
                        else if (!string.IsNullOrEmpty(step.action) && a.Model.HasAnimation(step.action))
#else
                        else if (!string.IsNullOrEmpty(step.action) && a.Model.CheckSpriteAnimExist(step.action))
#endif
                        {
                            posed = true;
                            a.Model.PlaySpriteAnim(step.action, options.Speed);
                        }
                    }
                    effects.Paint(t, a.World, b.World, (a.OriginalWorld + b.OriginalWorld) / 2, forward, up, height);
                    options.Frame?.Invoke(t, step);
                    while (nextHit < clip.hits.Length && clip.hits[nextHit] <= t + .00001f)
                    {
                        if (!Current() || !BattleStatus.CanHit(target)) return false;
                        int index = nextHit++;
                        if (options.Hit != null) await options.Hit(index);
                    }
                    if (t >= clip.duration) return true;
                    await Task.Yield();
                    t = Math.Min(clip.duration, t + Time.deltaTime * options.Speed);
                }
                return false;
            }
            finally
            {
                Busy.Remove(a.Model);
                a.Restore();
                if (a.IsCurrent && body != null)
                {
                    body.flipX = originalFacing;
                    if (posed && BattleStatus.CanHit(actor) && !string.IsNullOrEmpty(options.RestAction) &&
#if DEP_CURRENT
                        a.Model.HasAnimation(options.RestAction)) a.Model.PlaySpriteAnim(options.RestAction, 1f);
#else
                        a.Model.CheckSpriteAnimExist(options.RestAction)) a.Model.PlaySpriteAnim(options.RestAction, 1f);
#endif
                }
            }
        }

        public sealed class Actor
        {
            internal readonly BattleRole Role;
            internal readonly RoleModel Model;
            public readonly Vector3 OriginalWorld;
            private readonly Transform _parent;
            private readonly Vector3 _originalLocal;
            private readonly int _slot;
            private readonly RoleData _data;

            public Actor(BattleRole role)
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

            public bool IsCurrent => Model != null && Role.Model == Model && ReferenceEquals(Role.Data, _data) &&
                Model.transform.parent == _parent && Role.PositionInBattle == _slot;
            internal Vector3 World => Model.transform.position;
            internal Vector3 Center => Model.Trans_Center != null ? Model.CenterPos : Model.SpriteRender.bounds.center;

            public void Move(Vector3 position)
            {
                if (IsCurrent) Model.transform.position = position;
            }

            public void Restore()
            {
                if (IsCurrent) Model.transform.localPosition = _originalLocal;
            }
        }
    }
}
