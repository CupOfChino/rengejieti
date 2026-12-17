using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace TableCompanions
{
    internal static class PartnerRosterVisibility
    {
        private static bool IsOnHold(RoleLibraryData card)
        {
            return card is PartnerLibraryData &&
                (card.BaseData?.ConfigId == CardRules.Lily || card.BaseData?.ConfigId == CardRules.Xiaotang);
        }

        [HarmonyPatch(typeof(UIPartnerPanel), nameof(UIPartnerPanel.Fresh))]
        private static class PartnerAlbum
        {
            private static void Postfix(UIPartnerPanel __instance)
            {
                for (int index = __instance.Elements.Count - 1; index >= 0; index--)
                {
                    var element = __instance.Elements[index];
                    if (!IsOnHold(element.Data)) continue;
                    __instance.Elements.RemoveAt(index);
                    __instance.Pool_Role.Recycle(element.transform);
                }
            }
        }

        [HarmonyPatch]
        private static class PartnerSelectors
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(UIRoleSelectPanel), nameof(UIRoleSelectPanel.FreshCards));
#if DEP_CURRENT
                var refresh = AccessTools.Method(typeof(UIInterludePanel), nameof(UIInterludePanel.FreshLibRole));
                var machine = refresh.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>();
                yield return AccessTools.Method(machine.StateMachineType, "MoveNext");
#else
                yield return AccessTools.Method(typeof(UIInterludePanel), nameof(UIInterludePanel.FreshLibRole));
#endif
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var getRoles = AccessTools.PropertyGetter(typeof(HallWorld), nameof(HallWorld.ALLRole));
                var getVisibleRoles = AccessTools.Method(typeof(PartnerSelectors), nameof(VisibleRoles));
                foreach (var instruction in instructions)
                {
                    if (instruction.Calls(getRoles))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = getVisibleRoles;
                    }
                    yield return instruction;
                }
            }

            private static List<RoleLibraryData> VisibleRoles(HallWorld hall)
            {
                // ALLRole builds a new list. Saved party membership and progression stay in the library.
                var cards = new List<RoleLibraryData>(hall.ALLRole);
                cards.RemoveAll(IsOnHold);
                return cards;
            }
        }
    }
}
