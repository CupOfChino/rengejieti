using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using Game;
using Game.SkillData;
using HarmonyLib;

namespace ValennaBattle
{
    internal static class ValennaBossSkillPool
    {
        private static readonly int[] DisplayedSkills = { 885129, 885128, 885126 };

        private static readonly int[] LucioSkills = { 885304, 885303, 885305 };
        private static int[] SkillsFor(BattleRole role) => ValennaBossEncounter.IsLucio(role) ? LucioSkills :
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
                __instance.Text_Des.text = Clean(__instance.Text_Des.text);
                __instance.Text_Des_Detail.text = Clean(__instance.Text_Des_Detail.text);
            }

            private static string Clean(string text) => text?.Replace("\u2063", "").Replace("\u2064", "");
        }
    }
}
