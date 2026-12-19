using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Game;
using Game.SkillData;
using HarmonyLib;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ValennaBattle
{
#if DEP_CURRENT
    // 临时助战没有调查员卡片。给模型本体单独留一个点击区，避开上方行动槽和下方状态栏。
    internal sealed class GuideInspector : MonoBehaviour, IPointerClickHandler
    {
        private static GuideInspector _body;
        private static bool _opening;
        private RectTransform _area, _parent;
        private Canvas _canvas;
        private BattleRole _guide;
        private UIBattlePanel _panel;

        internal static void Clear()
        {
            if (_body != null)
            {
                _body.gameObject.SetActive(false);
                Destroy(_body.gameObject);
            }
            _body = null;
        }

        private static bool Allowed(UIBattlePanel panel) =>
            panel != null && panel.IsOpen && !panel.IsChangeTeamPos && panel.gameObject.activeInHierarchy &&
            panel.ShowType != UIBattlePanel.EShowType.ActionPerform &&
            (panel.IsCheckingRoleInfo || panel.ShowType is UIBattlePanel.EShowType.ActionShow or UIBattlePanel.EShowType.ActionSelect) &&
            (!PrefabSingleton<UINewCharacterInfoPanel>.HasInstance || !PrefabSingleton<UINewCharacterInfoPanel>.Instance.IsOpen);

        internal static void Track(BattleRole guide, SpriteRenderer sprite, bool acting)
        {
            var panel = PrefabSingleton<UIBattlePanel>.HasInstance ? PrefabSingleton<UIBattlePanel>.Instance : null;
            var camera = !acting && !_opening && Allowed(panel) && sprite.isVisible
                ? BattleHelper.BattleCam ?? Camera.main : null;
            if (camera == null)
            {
                if (_body != null && _body.gameObject.activeSelf) _body.gameObject.SetActive(false);
                return;
            }
            if (_body == null || _body._panel != panel)
            {
                Clear();
                if (!(panel.transform is RectTransform parent)) return;
                var node = new GameObject("VergiliusDetail", typeof(RectTransform), typeof(Image));
                var image = node.GetComponent<Image>();
                image.color = new Color(1f, 1f, 1f, .001f);
                image.raycastTarget = true;
                var area = image.rectTransform;
                area.SetParent(parent, false);
                area.anchorMin = area.anchorMax = parent.pivot;
                _body = node.AddComponent<GuideInspector>();
                _body._area = area;
                _body._panel = panel;
                _body._parent = parent;
                _body._canvas = panel.GetComponentInParent<Canvas>();
                ValennaPlugin.Instance.Report("向导详情已绑定小人。");
            }
            var b = _body;
            b._guide = guide;
            var ui = b._canvas != null && b._canvas.renderMode != RenderMode.ScreenSpaceOverlay ? b._canvas.worldCamera : null;
            var bounds = sprite.bounds;
            var center = camera.WorldToScreenPoint(bounds.center);
            var top = camera.WorldToScreenPoint(bounds.center + Vector3.up * bounds.extents.y);
            if (center.z <= 0 || !RectTransformUtility.ScreenPointToLocalPointInRectangle(b._parent, center, ui, out var point) ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(b._parent, top, ui, out var upper))
            {
                b.gameObject.SetActive(false);
                return;
            }
            float height = Mathf.Abs(upper.y - point.y) * 2f;
            b._area.anchoredPosition = point;
            b._area.sizeDelta = new Vector2(height * .53f, height * .89f);
            if (!b.gameObject.activeSelf) b.gameObject.SetActive(true);
        }

        public void OnPointerClick(PointerEventData data)
        {
            if (!Allowed(_panel) || data.button == PointerEventData.InputButton.Middle) return;
            data.Use();
            Open(_panel, _guide, "模型");
        }

        internal static void Open(UIBattlePanel panel, BattleRole guide, string from)
        {
            if (!_opening && guide?.Model != null && BattleHelper.IsInBattle)
                _ = Show(panel, guide, from);
        }

        private static bool Showing(BattleRole guide) => PrefabSingleton<UINewCharacterInfoPanel>.HasInstance &&
            PrefabSingleton<UINewCharacterInfoPanel>.Instance.IsOpen &&
            PrefabSingleton<UINewCharacterInfoPanel>.Instance.CurRole == guide;

        private static async Task Show(UIBattlePanel panel, BattleRole guide, string from)
        {
            var fight = BattleHelper.FightContent;
            _opening = true;
            try
            {
                ValennaPlugin.Instance.Report($"向导详情点击 {from}，阶段 {panel.ShowType}。");
                try
                {
                    if (guide.Model.Hud != null) panel.ForceHud(guide.Model.Hud);
                    panel.SetBackButtonLayer(5);
                    await panel.ShowCharacterDetailInfo(guide);
                }
                catch (Exception error) { ValennaPlugin.Instance.Warn($"向导战斗页入口异常 {error.Message}"); }
                if (panel == null || fight != BattleHelper.FightContent || !BattleHelper.IsInBattle || guide.IsDeath) return;
                if (!Showing(guide))
                {
                    ValennaPlugin.Instance.Report("向导详情改用战斗角色数据打开。");
                    await PrefabSingleton<UINewCharacterInfoPanel>.Instance.Open(guide.Data, null,
                        ENewCharacterInfoPanelShowType.SingleRole, true, ENewCharacterInfoSubPanelType.BaseInfo, -1, false, guide);
                }
                ValennaPlugin.Instance.Report($"向导详情显示结果 {Showing(guide)}。");
            }
            catch (Exception error) { ValennaPlugin.Instance.Warn($"向导详情打开失败 {error}"); }
            finally { _opening = false; }
        }
    }
#endif
    internal static class ValennaBossSkillPool
    {
        private static readonly int[] DisplayedSkills = { 885129, 885128, 885126 };

#if DEP_CURRENT
        private static readonly int[] GuideSkills = { 885401, 885402, 885403, 885404, 885405 };

        // 临时助战不在调查员名册中。使用当前战斗对象的单人详情，保留原版关闭及导航。
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.OnPointerClick))]
        private static class InspectGuide
        {
            private static bool Prefix(HUDElement __instance, UnityEngine.EventSystems.BaseEventData __0)
            {
                if (!PrefabSingleton<UIBattlePanel>.HasInstance || !BattleHelper.IsInBattle) return true;
                var panel = PrefabSingleton<UIBattlePanel>.Instance;
                if (panel.IsChangeTeamPos || panel.ShowType == UIBattlePanel.EShowType.ActionPerform) return true;
                bool detail = panel.IsCheckingRoleInfo || __0 is UnityEngine.EventSystems.PointerEventData mouse &&
                    (mouse.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right ||
                     mouse.button == UnityEngine.EventSystems.PointerEventData.InputButton.Left &&
                     panel.ShowType is UIBattlePanel.EShowType.ActionShow or UIBattlePanel.EShowType.ActionSelect);
                if (!detail) return true;
                var guide = BattleHelper.FightContent?.Allies?.Find(ValennaBossBattle.IsGuide);
                if (guide?.Model == null || guide.Model.Hud != __instance) return true;
                GuideInspector.Open(panel, guide, "HUD");
                return false;
            }
        }

        [HarmonyPatch(typeof(UINewCharacterInfoPanel), nameof(UINewCharacterInfoPanel.Open),
            new[] { typeof(BattleRole), typeof(RoleLibraryData), typeof(ENewCharacterInfoPanelShowType),
                typeof(bool), typeof(ENewCharacterInfoSubPanelType), typeof(int), typeof(bool) })]
        private static class GuideDetails
        {
            private static void Prefix(BattleRole __0, ref ENewCharacterInfoPanelShowType __2)
            {
                if (ValennaBossBattle.IsGuide(__0)) __2 = ENewCharacterInfoPanelShowType.SingleRole;
            }
        }
#endif
        private static readonly int[] LucioSkills = { 885304, 885303, 885305 };
        private static int[] SkillsFor(BattleRole role) =>
#if DEP_CURRENT
            ValennaBossBattle.IsGuide(role) ? GuideSkills :
#endif
            ValennaBossEncounter.IsLucio(role) ? LucioSkills :
            ValennaBossEncounter.IsBoss(role) ? DisplayedSkills : null;

        [HarmonyPatch(typeof(UINewCharacterInfoPanel), nameof(UINewCharacterInfoPanel.InitSubPanels))]
        private static class ShowBossTab
        {
            private static void Postfix(UINewCharacterInfoPanel __instance)
            {
                if (SkillsFor(__instance.CurRole) == null) return;
                var panels = __instance.subPanelDatas;
                if (panels.Exists(panel => panel.SubPanelType == ENewCharacterInfoSubPanelType.SpecialSkill)) return;

                int skill = panels.FindIndex(panel => panel.SubPanelType == ENewCharacterInfoSubPanelType.Skill);
                panels.Insert(skill + 1, new UINewCharacterInfoSubPanelData(
                    ENewCharacterInfoSubPanelType.SpecialSkill, "特殊技能"));
            }
        }

        [HarmonyPatch]
        private static class ShowBossMoves
        {
            private static MethodBase TargetMethod()
            {
                var open = typeof(UICharacterSpecailSkillInfoPanel).GetMethod(nameof(UICharacterSpecailSkillInfoPanel.Open));
                var state = open.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType;
                return state.GetMethod("MoveNext", BindingFlags.Instance | BindingFlags.NonPublic);
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions,
                MethodBase __originalMethod)
            {
                var body = instructions.ToList();
                var findAll = typeof(List<BattleSkillData>).GetMethod(nameof(List<BattleSkillData>.FindAll));
                int filter = body.FindIndex(instruction => instruction.opcode == OpCodes.Callvirt &&
                    Equals(instruction.operand, findAll));
                var panel = __originalMethod.DeclaringType.GetField("<>4__this",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (filter < 0 || panel == null)
                {
                    ValennaPlugin.Instance.Warn("新版角色详情找不到特殊技能的原版筛选入口。");
                    return body;
                }

                body[filter].opcode = OpCodes.Ldarg_0;
                body[filter].operand = null;
                body.Insert(filter + 1, new CodeInstruction(OpCodes.Ldfld, panel));
                body.Insert(filter + 2, new CodeInstruction(OpCodes.Call, typeof(ShowBossMoves)
                    .GetMethod(nameof(ChooseSkills), BindingFlags.Static | BindingFlags.NonPublic)));
                return body;
            }

            private static List<BattleSkillData> ChooseSkills(List<BattleSkillData> skills,
                Predicate<BattleSkillData> original, UICharacterSpecailSkillInfoPanel panel)
            {
#if DEP_CURRENT
                var role = panel.CurRole?.Role;
#else
                var role = panel.CurRole;
#endif
                var ids = SkillsFor(role);
                if (ids == null) return skills.FindAll(original);

                // 只限制详情页展示。AI 和头顶行动槽继续使用各自的实际招式。
                var shown = new List<BattleSkillData>(ids.Length);
                foreach (int id in ids)
                {
                    var skill = skills.Find(entry => entry?.Id == id && !entry.IsMonsterSkill);
                    if (skill?.Config == null)
                    {
#if DEP_CURRENT
                        skill = new BattleSkillData { Id = id, RoleKey = role.Key };
                        skill.Reload(role.Key);
#else
                        skill = new BattleSkillData { Id = id, Role = role };
                        skill.Reload(role);
#endif
                    }
                    if (skill.Config != null) shown.Add(skill);
                }
                return shown;
            }
        }

        [HarmonyPatch(typeof(UICharacterSpecailSkillInfoElement), nameof(UICharacterSpecailSkillInfoElement.Fresh))]
        private static class CleanCardDescription
        {
#if DEP_CURRENT
            private static void Postfix(UICharacterSpecailSkillInfoElement __instance, BattleSkillData __0,
                BattleRole __1, ref System.Threading.Tasks.Task __result) =>
                __result = ValennaRuntime.After(__result, () => Apply(__instance, __0, __1));

            private static void Apply(UICharacterSpecailSkillInfoElement __instance, BattleSkillData __0, BattleRole actor)
#else
            private static void Postfix(UICharacterSpecailSkillInfoElement __instance, BattleSkillData __0)
#endif
            {
#if DEP_CURRENT
                // 新版技能页是子页面，角色由 Fresh 的第二个参数提供。异步完成时按钮可能已被复用。
                if (__instance == null || !ReferenceEquals(__instance.Data, __0)) return;
                var ids = SkillsFor(actor ?? __0?.Role);
#else
                var ids = PrefabSingleton<UICharacterSpecailSkillInfoPanel>.HasInstance
                    ? SkillsFor(PrefabSingleton<UICharacterSpecailSkillInfoPanel>.Instance.CurRole) : null;
#endif
                bool featured = __0 != null && ids != null && Array.IndexOf(ids, __0.Id) >= 0;
#if DEP_CURRENT
                BusCombat.BusApi.SetSkillHeadingBadge(__instance.Text_Name, featured ? __0.Id : 0);
#else
                ValennaWarningArt.SetTraitHeadingBadge(__instance.Text_Name, featured ? ValennaWarningArt.Level(__0.Id) : 0);
#endif
                if (!featured) return;
#if DEP_CURRENT
                // 特殊技能页会直接写入 Text，两个布局都需要在异步绑定完成后渲染段号及状态。
                BusCombat.BusApi.Decorate(__instance.Text_Des);
                BusCombat.BusApi.Decorate(__instance.Text_Des_Detail);
#else
                __instance.Text_Des.text = Clean(__instance.Text_Des.text);
                __instance.Text_Des_Detail.text = Clean(__instance.Text_Des_Detail.text);
#endif
            }

            private static string Clean(string text) => text?.Replace("\u2063", "").Replace("\u2064", "");
        }
    }
}
