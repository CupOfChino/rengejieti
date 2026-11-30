using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using Game;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DuoActionSlot
{
    // 多槽战斗由本插件提供连线。可视化攻击目标仍负责画布、弧线网格和虚线动画。
    internal static class PatchArrowCompat
    {
        private const string Visualizer = "AttackTargetVisualizer.";
        private static float _retryAt;
        private static Bridge _bridge;
        private static bool _drawErrorLogged;

        internal static void Tick()
        {
            if (_bridge != null || Time.realtimeSinceStartup < _retryAt) return;
            _retryAt = Time.realtimeSinceStartup + 2f;
            Type type = AccessTools.TypeByName(Visualizer + "ArrowLayer");
            if (type == null) return;

            try
            {
                var bridge = new Bridge(type);
                MethodInfo collect = AccessTools.Method(type, "Collect", Type.EmptyTypes) ??
                    throw new MissingMethodException(type.FullName, "Collect");
                new Harmony("codex.depersonal.duoactionslot.arrowcompat").Patch(collect,
                    prefix: new HarmonyMethod(AccessTools.Method(typeof(PatchArrowCompat), nameof(Collect))));
                _bridge = bridge;
                DuoActionSlotPlugin.LogInfo("多槽战斗将按各槽实际目标绘制箭头，单向落在目标整排顶部，对抗按角色配对。");
            }
            catch (Exception error)
            {
                _retryAt = float.PositiveInfinity;
                DuoActionSlotPlugin.LogError("箭头兼容未启用，使用可视化模组原逻辑：" + error.Message);
            }
        }

        private static bool Collect(object __instance)
        {
            if (_bridge == null || !DuoActionSlotPlugin.ModEnabled) return true;
            try
            {
                var fight = BattleHelper.FightContent;
                if (fight == null) return true;
                var roles = new List<BattleRole>();
                if (fight.Allies != null) roles.AddRange(fight.Allies);
                if (fight.CurWaveEnemies != null) roles.AddRange(fight.CurWaveEnemies);
                roles.RemoveAll(role => !IsPresent(role));
                if (!roles.Any(SlotManager.IsMultiSlot)) return true;

                var batch = new ArrowBatch(_bridge, __instance);
                var rowTops = new Dictionary<BattleRole, Vector2>();
                var slots = new List<SlotArrow>();
                foreach (var role in roles) ReadSlots(role, batch, rowTops, slots);
                var duels = DrawDuels(batch, rowTops, slots);
                DrawOtherArrows(batch, rowTops, slots);
                batch.Publish(roles, slots.Count, duels);
                _drawErrorLogged = false;
                return false;
            }
            catch (Exception error)
            {
                if (!_drawErrorLogged)
                {
                    _drawErrorLogged = true;
                    DuoActionSlotPlugin.LogError("绘制多槽箭头失败，使用可视化模组原逻辑：" + error);
                }
                return true;
            }
        }

        private static bool IsPresent(BattleRole role) =>
            role != null && role.Data != null && !role.IsDeath && !role.IsEscape && !role.IsRemoved;

        private sealed class SlotArrow
        {
            internal BattleRole Role;
            internal BattleActiveBehaviorData Data;
            internal Vector2 ScreenTop;
            internal Vector2 Top;
            internal BattleRole[] Targets;
            internal bool Self;
            internal bool InDuel;
            internal DuelAction Kind;

            internal BattleRole DuelTarget =>
                Data.TargetSelectType == ETargetSelect.Enemy_Single && Targets.Length == 1 &&
                Targets[0].IsAlly != Role.IsAlly ? Targets[0] : null;
        }

        private enum DuelAction { Other, Attack, Technique }

        private static void ReadSlots(BattleRole role, ArrowBatch batch,
            Dictionary<BattleRole, Vector2> rowTops, List<SlotArrow> slots)
        {
            var hud = role.Model?.Hud;
            if (hud == null) return;
            Camera camera = hud.GetComponent<Canvas>()?.worldCamera;
            var state = SlotManager.Peek(role);
            bool multi = state != null && state.SlotCount > 1;
            int count = multi ? state.SlotCount : 1;
            var row = new SlotRow();

            for (int i = 0; i < count; i++)
            {
                RectTransform rect = multi ? ExtraActionSlotApi.GetSlotAnchor(role, i) : NativeSlot(hud);
                if (rect == null) continue;
                Vector2 top = row.Include(rect, camera);
                if (role.IsUnableAct) continue;

                var entry = multi ? state.GetSlot(i) : null;
                if (entry != null && (entry.Skipped || entry.Executed)) continue;
                var action = multi ? entry?.Data : role.CurrentBehaviourData;
                if (action == null || action.ActionFinish || action.TargetSelectType == ETargetSelect.None ||
                    (action.BattleSkillData == null && action.MagicData == null)) continue;

                if (!batch.TryLocal(top, out var local)) continue;
                var targets = action.Targets?.Where(IsPresent).Distinct().ToArray() ?? Array.Empty<BattleRole>();
                slots.Add(new SlotArrow
                {
                    Role = role, Data = action, ScreenTop = top, Top = local,
                    Self = action.TargetSelectType == ETargetSelect.Self || targets.Contains(role),
                    Targets = action.TargetSelectType == ETargetSelect.Self
                        ? Array.Empty<BattleRole>() : targets.Where(target => target != role).ToArray(),
                    Kind = _bridge.IsAttack(action) ? DuelAction.Attack :
                        _bridge.IsTechnique(action) ? DuelAction.Technique : DuelAction.Other
                });
            }

            // 整排落点包含分配到的槽位，选到一半时不会因为空槽暂时隐藏而左右跳。
            if (!row.HasSlots && NativeSlot(hud) is RectTransform native)
                row.Include(native, camera);
            if (row.HasSlots && batch.TryLocal(row.Top, out var rowTop)) rowTops.Add(role, rowTop);
        }

        private struct SlotRow
        {
            private float _left, _right, _top;
            internal bool HasSlots { get; private set; }
            internal Vector2 Top => new Vector2((_left + _right) * 0.5f, _top);

            internal Vector2 Include(RectTransform rect, Camera camera)
            {
                var bounds = rect.rect;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(bounds.xMin, bounds.yMax, 0f));
                Vector2 b = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(bounds.xMax, bounds.yMax, 0f));
                Vector2 center = (a + b) * 0.5f;
                float left = Mathf.Min(a.x, b.x);
                float right = Mathf.Max(a.x, b.x);
                _left = HasSlots ? Mathf.Min(_left, left) : left;
                _right = HasSlots ? Mathf.Max(_right, right) : right;
                _top = HasSlots ? Mathf.Max(_top, center.y) : center.y;
                HasSlots = true;
                return center;
            }
        }

        private static RectTransform NativeSlot(HUDElement hud)
        {
            var visible = _bridge.GetNativeSlot(hud, false);
            if (visible != null) return visible;
            if (hud.Trans_EditorAction is RectTransform editor && editor.gameObject.activeInHierarchy) return editor;
            return _bridge.GetNativeSlot(hud, true);
        }

        private static int DrawDuels(ArrowBatch batch, Dictionary<BattleRole, Vector2> rowTops, List<SlotArrow> slots)
        {
            var directed = new Dictionary<(BattleRole From, BattleRole To), List<SlotArrow>>();
            foreach (var slot in slots)
            {
                var target = slot.DuelTarget;
                if (target == null) continue;
                var pair = (slot.Role, target);
                if (!directed.TryGetValue(pair, out var entries)) directed.Add(pair, entries = new List<SlotArrow>());
                entries.Add(slot);
            }

            int duels = 0;
            foreach (var entry in directed)
            {
                var (from, to) = entry.Key;
                if (entry.Value[0].InDuel || !directed.TryGetValue((to, from), out var returning) ||
                    !rowTops.TryGetValue(from, out var fromTop) || !rowTops.TryGetValue(to, out var toTop)) continue;

                Vector2 offset = toTop - fromTop;
                float distance = offset.magnitude;
                if (distance < 4f) continue;
                Vector2 normal = new Vector2(-offset.y, offset.x) / distance;
                if (normal.y < 0f) normal = -normal;
                float arc = Mathf.Clamp(distance * _bridge.ArcFactor, _bridge.ArcMin, _bridge.ArcMax);
                Vector2 meeting = (fromTop + toTop) * 0.5f + normal * (arc * 0.5f);

                DrawDuelSide(batch, entry.Value, returning, meeting, fromTop);
                DrawDuelSide(batch, returning, entry.Value, meeting, toTop);
                duels++;
            }
            return duels;
        }

        private static void DrawDuelSide(ArrowBatch batch, List<SlotArrow> side, List<SlotArrow> opposite,
            Vector2 meeting, Vector2 rowTop)
        {
            bool opposingAttack = opposite.Any(slot => slot.Kind == DuelAction.Attack);
            bool opposingTechnique = opposite.Any(slot => slot.Kind == DuelAction.Technique);
            // 每侧只画一个箭头头，选离整排中心最近的参与槽。
            var lead = side[0];
            foreach (var slot in side)
            {
                if ((slot.Top - rowTop).sqrMagnitude < (lead.Top - rowTop).sqrMagnitude) lead = slot;
            }
            foreach (var slot in side)
            {
                Color color = slot.Kind == DuelAction.Attack && opposingAttack ? _bridge.Clash :
                    slot.Kind == DuelAction.Technique && opposingTechnique ? _bridge.TechniqueClash :
                    _bridge.DuelColor(slot.Data);
                batch.Add(slot.Top, meeting, color, false, slot == lead);
                slot.InDuel = true;
            }
        }

        private static void DrawOtherArrows(ArrowBatch batch, Dictionary<BattleRole, Vector2> rowTops, List<SlotArrow> slots)
        {
            var heads = new HashSet<BattleRole>();
            foreach (var slot in slots)
            {
                if (slot.InDuel) continue;
                if (slot.Self) batch.AddSelf(slot.Role, slot.ScreenTop);
                if (slot.Targets.Length == 0) continue;

                bool dashed = _bridge.IsRange(slot.Data.TargetSelectType);
                Color color = _bridge.PickColor(slot.Data, slot.Targets.Any(target => target.IsAlly != slot.Role.IsAlly));
                foreach (var target in slot.Targets)
                {
                    if (!rowTops.TryGetValue(target, out var to) || (to - slot.Top).sqrMagnitude < 4f) continue;
                    batch.Add(slot.Top, to, color, dashed, heads.Add(target));
                }
            }
        }

        private sealed class ArrowBatch
        {
            private readonly Bridge _style;
            private readonly IList _arrows, _selfArrows, _roles;
            private readonly StringBuilder _description;
            private readonly Graphic _graphic, _selfGraphic;
            private readonly Camera _camera, _selfCamera;
            private readonly List<object> _main = new List<object>();
            private readonly List<object> _self = new List<object>();

            internal ArrowBatch(Bridge style, object layer)
            {
                _style = style;
                _arrows = (IList)style.Specs.GetValue(layer);
                _selfArrows = (IList)style.SelfSpecs.GetValue(layer);
                _roles = (IList)style.Roles.GetValue(layer);
                _description = (StringBuilder)style.Description.GetValue(layer);
                _graphic = (Graphic)style.Graphic.GetValue(layer);
                _selfGraphic = (Graphic)style.SelfGraphic.GetValue(layer);
                _camera = ((Canvas)style.Canvas.GetValue(layer))?.worldCamera;
                _selfCamera = ((Canvas)style.SelfCanvas.GetValue(layer))?.worldCamera;
            }

            internal bool TryLocal(Vector2 screen, out Vector2 local) =>
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_graphic.rectTransform, screen, _camera, out local);

            internal void Add(Vector2 from, Vector2 to, Color color, bool dashed, bool head) =>
                _main.Add(_style.Spec(from, to, color, dashed, head, false));

            internal void AddSelf(BattleRole role, Vector2 from)
            {
                if (_selfGraphic == null || !_style.TryRoleTop(role, out var to)) return;
                var rect = _selfGraphic.rectTransform;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, from, _selfCamera, out var start) &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, to, _selfCamera, out var end))
                    _self.Add(_style.Spec(start, end, _style.Interference, true, true, true));
            }

            internal void Publish(List<BattleRole> roles, int slots, int duels)
            {
                try
                {
                    _roles.Clear();
                    foreach (var role in roles) _roles.Add(role);
                    foreach (var spec in _main) _arrows.Add(spec);
                    foreach (var spec in _self) _selfArrows.Add(spec);
                    _description.Append("多行动槽 ").Append(slots).Append(" 个动作，").Append(duels).Append(" 组对抗");
                }
                catch
                {
                    _arrows.Clear();
                    _selfArrows.Clear();
                    _description.Clear();
                    throw;
                }
            }
        }

        private delegate bool ScreenAnchor(BattleRole role, out Vector2 screen);

        private sealed class Bridge
        {
            internal readonly FieldInfo Specs, SelfSpecs, Roles, Description, Graphic, SelfGraphic, Canvas, SelfCanvas;
            internal readonly Func<HUDElement, bool, RectTransform> GetNativeSlot;
            internal readonly Func<BattleActiveBehaviorData, bool, Color> PickColor;
            internal readonly Func<BattleActiveBehaviorData, Color> DuelColor;
            internal readonly Func<BattleActiveBehaviorData, bool> IsAttack, IsTechnique;
            internal readonly Func<ETargetSelect, bool> IsRange;
            internal readonly ScreenAnchor TryRoleTop;
            internal readonly Color Clash, TechniqueClash, Interference;
            internal readonly float ArcFactor, ArcMin, ArcMax;
            private readonly Type _spec;
            private readonly FieldInfo _from, _to, _color, _dashed, _straight, _head, _ps1;

            internal Bridge(Type layer)
            {
                Specs = Field(layer, "_specs");
                SelfSpecs = Field(layer, "_selfSpecs");
                Roles = Field(layer, "_roles");
                Description = Field(layer, "_desc");
                Graphic = Field(layer, "Graphic");
                SelfGraphic = Field(layer, "SelfGraphic");
                Canvas = Field(layer, "Canvas");
                SelfCanvas = Field(layer, "SelfCanvas");
                GetNativeSlot = Method<Func<HUDElement, bool, RectTransform>>(layer, "GetSkillSlotRect");
                PickColor = Method<Func<BattleActiveBehaviorData, bool, Color>>(layer, "PickColor");
                DuelColor = Method<Func<BattleActiveBehaviorData, Color>>(layer, "DuelSideColor");
                IsAttack = Method<Func<BattleActiveBehaviorData, bool>>(layer, "IsAttackLike");
                IsTechnique = Method<Func<BattleActiveBehaviorData, bool>>(layer, "IsTechniqueAction");
                IsRange = Method<Func<ETargetSelect, bool>>(layer, "IsRange");
                TryRoleTop = Method<ScreenAnchor>(layer, "TryGetRoleTopScreen");

                Type style = layer.Assembly.GetType(Visualizer + "ArrowStyle", true);
                Clash = (Color)Field(style, "Clash").GetValue(null);
                TechniqueClash = (Color)Field(style, "TechniqueClash").GetValue(null);
                Interference = (Color)Field(style, "Interference").GetValue(null);
                ArcFactor = (float)Field(style, "ArcFactor").GetRawConstantValue();
                ArcMin = (float)Field(style, "ArcMin").GetRawConstantValue();
                ArcMax = (float)Field(style, "ArcMax").GetRawConstantValue();

                _spec = layer.Assembly.GetType(Visualizer + "ArrowSpec", true);
                _from = Field(_spec, "From");
                _to = Field(_spec, "To");
                _color = Field(_spec, "Color");
                _dashed = Field(_spec, "Dashed");
                _straight = Field(_spec, "Straight");
                _head = Field(_spec, "Head");
                _ps1 = Field(_spec, "PS1");
            }

            internal object Spec(Vector2 from, Vector2 to, Color color, bool dashed, bool head, bool straight)
            {
                object spec = Activator.CreateInstance(_spec);
                _from.SetValue(spec, from);
                _to.SetValue(spec, to);
                _color.SetValue(spec, color);
                _dashed.SetValue(spec, dashed);
                _straight.SetValue(spec, straight);
                _head.SetValue(spec, head);
                _ps1.SetValue(spec, 1f);
                return spec;
            }

            private static FieldInfo Field(Type type, string name) =>
                AccessTools.Field(type, name) ?? throw new MissingFieldException(type.FullName, name);

            private static T Method<T>(Type type, string name) where T : Delegate =>
                (T)(AccessTools.Method(type, name) ?? throw new MissingMethodException(type.FullName, name))
                    .CreateDelegate(typeof(T));
        }
    }
}
