using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MOD;

namespace AttackTargetVisualizer
{
    [HarmonyPatch]
    internal static class SecretTraitAvailability
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
#if BUS_GAMEPLAY
            // 工坊运行时不能读 IL。与 Build-CallSites 一起更新已核验的编号，两处必须选同一组。
            // WakeCrazyTrait 的另一个同型谓词只判断 CurrentState，不能一并排除。
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic;
            var closure = typeof(RoleData).GetNestedType("<>c", flags);
            var index = new[] { "353", "351", "350", "341", "340", "338", "337" }.Single(i =>
                closure?.GetMethod("<CheckCrazyTraitState>b__" + i + "_0", flags | BindingFlags.Static | BindingFlags.Instance,
                    null, new[] { typeof(MOD_Dynamic_Trait) }, null)?.ReturnType == typeof(bool));
            yield return Predicate(typeof(RoleData), "<>c__DisplayClass" + index + "_0", "<CheckCrazyTraitState>b__2", typeof(TraitData));
            yield return Predicate(typeof(RoleData), "<>c", "<CheckCrazyTraitState>b__" + index + "_0", typeof(MOD_Dynamic_Trait));
            yield return Predicate(typeof(TraitHelper), "<>c", "<WakeCrazyTrait>b__28_0", typeof(MOD_Dynamic_Trait));
        }

        private static MethodInfo Predicate(Type owner, string closure, string name, Type argument)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic;
            var method = owner.GetNestedType(closure, flags)?.GetMethod(name,
                flags | BindingFlags.Static | BindingFlags.Instance, null, new[] { argument }, null);
            if (method?.ReturnType != typeof(bool)) throw new MissingMethodException(owner.FullName, name);
            return method;
        }
#else
            var type = AccessTools.Field(typeof(TraitData), nameof(TraitData.Type));
            var isCrazy = AccessTools.PropertyGetter(typeof(MOD_Dynamic_Trait), nameof(MOD_Dynamic_Trait.IsCrazyTrait));
            yield return FindPredicate(typeof(RoleData), nameof(RoleData.CheckCrazyTraitState), typeof(TraitData), type);
            yield return FindPredicate(typeof(RoleData), nameof(RoleData.CheckCrazyTraitState), typeof(MOD_Dynamic_Trait), isCrazy);
            yield return FindPredicate(typeof(TraitHelper), nameof(TraitHelper.WakeCrazyTrait), typeof(MOD_Dynamic_Trait), isCrazy);
        }

        private static MethodInfo FindPredicate(Type owner, string entry, Type argument, MemberInfo selectionMember)
        {
            string prefix = "<" + entry + ">b__";
            return owner.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(AccessTools.GetDeclaredMethods)
                .Single(method => method.Name.StartsWith(prefix, StringComparison.Ordinal) &&
                    method.ReturnType == typeof(bool) && method.GetParameters().Length == 1 &&
                    method.GetParameters()[0].ParameterType == argument &&
                    PatchProcessor.GetOriginalInstructions(method).Any(instruction => Equals(instruction.operand, selectionMember)));
        }
#endif

        private static void Postfix(object __0, ref bool __result)
        {
            if (!__result) return;
            int id = __0 is TraitData config ? config.Id : (__0 as MOD_Dynamic_Trait)?.Id ?? 0;
            if (SecretTraits.IsOurSecretTrait(id)) __result = false;
        }
    }

    [HarmonyPatch(typeof(UICharacterTraitInfoPanel), nameof(UICharacterTraitInfoPanel.Open))]
    internal static class HideDefaultSecretTraits
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var field = AccessTools.Field(typeof(RoleData), nameof(RoleData.Traits));
            var visible = AccessTools.Method(typeof(HideDefaultSecretTraits), nameof(VisibleTraits));
            foreach (var instruction in instructions)
            {
                if (instruction.LoadsField(field))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = visible;
                }
                yield return instruction;
            }
        }

        private static List<MOD_Dynamic_Trait> VisibleTraits(RoleData role)
        {
#if DEP_CURRENT
            bool allow = SecretTraitAccess.Permitted(role);
            return role.Traits.Where(trait => trait != null &&
                (allow || !SecretTraits.IsOurSecretTrait(trait.Id))).ToList();
#else
            return role.Traits.Where(trait => trait != null &&
                (trait.IsInitGet || trait.CurrentState != ETraitState.Sleepy || !SecretTraits.IsOurSecretTrait(trait.Id))).ToList();
#endif
        }
    }
}
