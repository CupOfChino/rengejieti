using System;
using System.Collections.Generic;
using AttackTargetVisualizer;
using Game;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BusCoop
{
    internal sealed class Arrows
    {
        sealed class Layer
        {
            internal readonly GameObject Root;
            internal readonly Canvas Canvas;
            internal readonly ArrowGraphic Graphic;
            internal readonly List<ArrowSpec> Lines = new();
            internal Layer(Canvas sample, int offset)
            {
                var parent = PrefabSingleton<UIRoot>.Instance.Trans_ChildElement;
                Root = new GameObject("BusCoopArrows", typeof(RectTransform));
                try
                {
                    Root.transform.SetParent(parent, false);
                    Root.layer = sample.gameObject.layer;
                    Canvas = Root.AddComponent<Canvas>();
                    Root.AddComponent<CanvasScaler>();
                    UIRoot.AddCanvas(Root, sample.sortingOrder + offset);
                    Canvas.renderMode = sample.renderMode;
                    Canvas.worldCamera = sample.worldCamera;
                    Canvas.planeDistance = sample.planeDistance;
                    Canvas.overrideSorting = sample.overrideSorting;
                    Canvas.sortingLayerID = sample.sortingLayerID;
                    Canvas.sortingOrder = sample.sortingOrder + offset;
                    Canvas.pixelPerfect = sample.pixelPerfect;
                    var go = new GameObject("Arcs", typeof(RectTransform), typeof(CanvasRenderer));
                    go.layer = Root.layer;
                    var rt = (RectTransform)go.transform;
                    rt.SetParent(Root.transform, false);
                    rt.anchorMin = rt.offsetMin = rt.offsetMax = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = rt.offsetMax = Vector2.zero;
                    Graphic = go.AddComponent<ArrowGraphic>();
                    Graphic.raycastTarget = false;
                    Graphic.color = Color.white;
                }
                catch { Object.Destroy(Root); throw; }
            }
            internal void Line(Vector2 start, Vector2 end, Color color, bool dash, bool head,
                float from = 0, float to = 1, bool straight = false)
            {
                var rt = Graphic.rectTransform;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, start, Canvas.worldCamera, out var a) ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, end, Canvas.worldCamera, out var b)) return;
                Lines.Add(new ArrowSpec { From = a, To = b, Color = color, Dashed = dash,
                    Straight = straight, PS0 = from, PS1 = to, Head = head });
            }
            internal void Flush()
            {
                Graphic.DashPhase = Time.unscaledTime * ArrowStyle.DashSpeed % (ArrowStyle.DashLength + ArrowStyle.DashGap);
                Graphic.SetArrows(Lines);
                Lines.Clear();
            }
        }

        Layer top, under;
        readonly List<BattleRole> actors = new();
        readonly HashSet<BattleRole> done = new(), heads = new(), seen = new();
        readonly Dictionary<BattleRole, Vector2> points = new();
        readonly Dictionary<string, BattleRole> visible = new(StringComparer.Ordinal);
        readonly Dictionary<BattleRole, BattleActiveBehaviorData> moves = new();
        readonly Dictionary<int, BattleRole> anchors = new();
        View lastView;
        int[] own, ready;
        static bool Active(Transform t) => t != null && t.gameObject.activeInHierarchy;
        static RectTransform Anchor(HUDElement hud)
        {
            if (!Active(hud.Trans_SkillShow)) return null;
            if (hud.Anim_SkillShow != null && Active(hud.Anim_SkillShow.transform))
                return hud.Anim_SkillShow.transform as RectTransform;
            if (hud.Button_SkillIcon != null && Active(hud.Button_SkillIcon.transform))
                return hud.Button_SkillIcon.transform as RectTransform;
            return hud.Trans_SkillShow as RectTransform;
        }
        static bool Range(ETargetSelect type) => type is ETargetSelect.All or ETargetSelect.All_Random or
            ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random or ETargetSelect.Self_All or ETargetSelect.Self_Random;
        static bool Throw(BattleActiveBehaviorData a) => a.ActionType == EBattleActionType.Throw ||
            a.BattleSkillData?.Config?.ActionType == EBattleActionType.Throw;
        static bool Attack(BattleActiveBehaviorData a) => a.IsAttackAction || Throw(a);
        static bool Technique(BattleActiveBehaviorData a) => !Attack(a) &&
            (a.ActionType == EBattleActionType.Skill || a.BattleSkillData?.Config?.ActionType == EBattleActionType.Skill);
        static Color Hue(BattleActiveBehaviorData a, bool hostile)
        {
            if (Throw(a)) return ArrowStyle.Hostile;
            if (a.BattleSkillData?.Id is 7 or 11 or 12 or 14 or 28 or 33 or 36 or 39 or 42 or 1002 or 1006 or 1012)
                return ArrowStyle.Interference;
            return hostile ? ArrowStyle.Hostile : ArrowStyle.Friendly;
        }

        internal void Frame(BattleFightContent fight, string me, Camera camera)
        {
            if (fight.CurrentPhase != EFightPhase.ActionStage || !PrefabSingleton<UIRoot>.HasInstance ||
                PrefabSingleton<UIRoot>.Instance.Trans_ChildElement == null) { Hide(); return; }
            var view = Sync.Local(fight.Key);
            if (!ReferenceEquals(lastView, view))
            {
                lastView = view;
                own = view?.Personal(SlotView.Arrows);
                ready = view?.Shared(SlotView.Arrows);
            }
            bool saved = SlotView.HasArrows(own, fight.Round) || SlotView.HasArrows(ready, fight.Round);
            anchors.Clear();
            actors.Clear(); points.Clear(); visible.Clear(); moves.Clear(); done.Clear(); heads.Clear();
            if (fight.Allies != null) actors.AddRange(fight.Allies);
            if (fight.CurWaveEnemies != null) actors.AddRange(fight.CurWaveEnemies);
            Canvas sample = null;
            foreach (var r in actors)
            {
                if (r == null || string.IsNullOrEmpty(r.Key) || r.IsDeath || r.IsRemoved || r.IsEscape || r.Model == null) continue;
                var hud = r.Model.Hud;
                if (hud == null || !hud.gameObject.activeInHierarchy) continue;
                var slot = Anchor(hud);
                var anchor = slot != null ? slot : Active(hud.Trans_EditorAction) ? hud.Trans_EditorAction as RectTransform : null;
                if (anchor == null) continue;
                var canvas = hud.GetComponent<Canvas>() ?? hud.GetComponentInParent<Canvas>();
                if (canvas == null || !canvas.isActiveAndEnabled) continue;
                if (sample == null) sample = canvas;
                var point = anchor.TransformPoint(new Vector3(anchor.rect.center.x, anchor.rect.yMax, 0));
                points[r] = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, point);
                visible[r.Key] = visible.ContainsKey(r.Key) ? null : r;
                if (saved)
                {
                    int token = PartyCards.Token(r.Key);
                    anchors[token] = anchors.ContainsKey(token) ? null : r;
                }
                var selecting = hud.IsSkillIconMarkerMode(EBattleHudSkillIconMarkerMode.LocalSelectingHint);
                if (!ArrowRules.Visible(slot != null, selecting && LocalSelection.Mine(fight, r, me),
                    r.IsAlly, selecting, r.IsActionSelectionFinish) ||
                    r.IsUnableAct) continue;
                var action = r.CurrentBehaviourData;
                if (action == null || action.ActionFinish || (action.BattleSkillData == null && action.MagicData == null)
                    || action.TargetSelectType == ETargetSelect.None) continue;
                moves[r] = action;
            }
            if (sample == null || (moves.Count == 0 && !saved)) { Hide(); return; }
            if (top?.Root == null || under?.Root == null || top.Canvas.worldCamera != sample.worldCamera)
            {
                Release();
                top = new Layer(sample, 10);
                under = new Layer(sample, -1);
            }
            top.Root.SetActive(true);
            under.Root.SetActive(true);
            foreach (var pair in moves)
            {
                var src = pair.Key;
                var a = pair.Value;
                if (done.Contains(src)) continue;
                var from = points[src];
                bool self = a.TargetSelectType == ETargetSelect.Self;
                seen.Clear();
                // 369 的 Targets 每次读取都会分配新列表，再全局查角色。这里仅解析本场可见的战斗键。
                if (!self && a.TargetsKey != null)
                    foreach (var key in a.TargetsKey)
                    {
                        if (key == null || !visible.TryGetValue(key, out var t) || t == null) continue;
                        if (t == src) self = true;
                        else seen.Add(t);
                    }
                if (self)
                {
                    var head = src.Model.Trans_Head != null ? src.Model.Trans_Head : src.Model.Trans_Center;
                    if (head != null)
                    {
                        var at = camera.WorldToScreenPoint(head.position);
                        if (at.z > 0) under.Line(from, at, ArrowStyle.Interference, true, true, straight: true);
                    }
                }
                foreach (var dst in seen)
                {
                    bool hostile = src.IsAlly != dst.IsAlly;
                    if (hostile && seen.Count == 1 && moves.TryGetValue(dst, out var b) &&
                        b.TargetsKey is List<string> back &&
                        ArrowRules.Duel(hostile, a.TargetSelectType == ETargetSelect.Enemy_Single, a.TargetsKey.Count,
                            b.TargetSelectType == ETargetSelect.Enemy_Single, back.Count, back.Contains(src.Key) && visible[src.Key] == src))
                    {
                        bool clash = Attack(a) && Attack(b), tech = Technique(a) && Technique(b);
                        Color Side(BattleActiveBehaviorData x) => clash ? ArrowStyle.Clash :
                            tech ? ArrowStyle.TechniqueClash : Technique(x) ? ArrowStyle.Interference : Hue(x, true);
                        top.Line(from, points[dst], Side(a), false, true, 0, .5f);
                        top.Line(from, points[dst], Side(b), false, true, 1, .5f);
                        done.Add(dst);
                    }
                    else top.Line(from, points[dst], Hue(a, hostile), Range(a.TargetSelectType), heads.Add(dst));
                }
            }
            if (saved)
            {
                DrawExtra(own, false, fight, me);
                DrawExtra(ready, true, fight, me);
            }
            top.Flush(); under.Flush();
        }
        void DrawExtra(int[] data, bool shared, BattleFightContent fight, string local)
        {
            if (!SlotView.HasArrows(data, fight.Round)) return;
            for (int j = 1; j < data.Length; j += SlotView.ArrowWidth)
            {
                if (!anchors.TryGetValue(data[j], out var actor) || actor == null || !actor.IsAlly || actor.IsUnableAct ||
                    !anchors.TryGetValue(data[j + 2], out var target) || target == null) continue;
                if (shared ? !actor.IsActionSelectionFinish && !fight.IsOrdinaryActionReady(actor) &&
                    fight.ActionSelectedRoles?.Contains(actor.Key) != true : !fight.CanPlayerControlBattleRole(actor, local)) continue;
                float side = data[j + 1] == 0 ? -1 : 1;
                var from = points[actor] + new Vector2(side * 27f, 4f);
                if (actor == target)
                    under.Line(from, from + new Vector2(0, -48), ArrowStyle.Interference, true, true, straight: true);
                else
                    top.Line(from, points[target], target.IsAlly ? ArrowStyle.Friendly : ArrowStyle.Hostile, true, heads.Add(target));
            }
        }
        internal void Hide()
        {
            if (top?.Root != null && top.Root.activeSelf) top.Root.SetActive(false);
            if (under?.Root != null && under.Root.activeSelf) under.Root.SetActive(false);
        }
        void Release()
        {
            if (top?.Root != null) Object.Destroy(top.Root);
            if (under?.Root != null) Object.Destroy(under.Root);
            top = under = null;
        }
        internal void Clear()
        {
            Release();
            anchors.Clear();
            lastView = null;
            own = ready = null;
            actors.Clear(); done.Clear(); heads.Clear(); seen.Clear(); points.Clear(); visible.Clear(); moves.Clear();
        }
    }
}
