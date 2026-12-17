using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class ValennaReceptionWeapons
    {
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class WeaponHit
        {
            private static void Postfix(BattleRole __instance, BattleRole __0, DamageAdditionalData __3,
                bool __runOriginal, ref Task __result)
            {
                if (!__runOriginal || !BattleHelper.IsInBattle || __0 == null || __3?.IsWeaponDamage != true) return;
                if (ValennaKit.IsItem(__3.Weapon, ValennaBossEncounter.Gunblade))
                    __result = Gunshot(__result, __0, __instance);
                else if (ValennaKit.IsItem(__3.Weapon, ValennaBossEncounter.Cutlass))
                    __result = Cut(__result, __0, __instance, __3.SourceType == EDamageSourceType.StrickBack);
            }
        }

        private static async Task Gunshot(Task original, BattleRole source, BattleRole target)
        {
            await original;
            if (!BattleHelper.IsInBattle || !StrikeSequence.CanHit(source) || !StrikeSequence.CanHit(target)) return;
            var shot = new DiceResultData
            {
#if DEP_CURRENT
                Key = source.Key, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.LongRange,
#else
                Role = source, CheckType = EDiceValueType.Skill, CheckId = (int)EExploreSkill.LongRange,
#endif
                OriginSkill = EExploreSkill.LongRange,
                CheckValue = BattleHelper.GetDiceCheckValue(source, EExploreSkill.LongRange)
            };
            await BattleHelper.UpdateDiceResultData(new List<DiceResultData> { shot });
            BuffData ammo = source.GetBuff(StrikeProfiles.AccelBulletId);
            if (!shot.IsSuccess || ammo == null || ammo.DisableBuff || ammo.CurLayer <= 0 ||
                !StrikeSequence.CanHit(target)) return;
            await ammo.ChangeLayer(source, -1);
            await BattleStatus.Grant(source, source, StrikeProfiles.BreathId, 1, true, null);
            await BattleStatus.Grant(source, target, StrikeProfiles.BurnId, 1, true, null);
            await target.AddBuff(source, StrikeProfiles.TremorId);

            var data = new DamageData { Value = "1D6", DamageType = EDamageType.Ordinary, DB_Bonus = 0 };
            var extra = new DamageAdditionalData { SourceType = EDamageSourceType.Other, EnableChangeDamageValue = true };
#if DEP_CURRENT
            int harm = await BattleHelper.CalculationDamage(data, source, target, extra);
#else
            int harm = BattleHelper.CalculationDamage(data, source, target, extra);
#endif
            var hit = new RoleHitData(data, extra, harm, 0, false) { Attacker = source, Target = target };
            await target.SetDamage((uint)Math.Max(0, harm), hitData: hit);
            if (StrikeSequence.CanHit(target)) await Tremor.BurstBatch(source, target, 1);
        }

        private static async Task Cut(Task original, BattleRole source, BattleRole target, bool counter)
        {
            await original;
            if (!BattleHelper.IsInBattle || !StrikeSequence.CanHit(source) || !StrikeSequence.CanHit(target)) return;
            await target.AddBuff(source, StrikeProfiles.TremorId);
            await target.AddBuff(source, StrikeProfiles.TremorId);
            if (!counter || Tremor.CountLayers(target) <= 0) return;
            await target.AddBuff(source, StrikeProfiles.ScorchTremorId);
            await Tremor.BurstBatch(source, target, 1);
        }

        [HarmonyPatch]
        private static class OffHandPenalty
        {
            private static MethodBase TargetMethod()
            {
                var method = AccessTools.Method(typeof(BattleActiveBehaviorData),
                    nameof(BattleActiveBehaviorData.DiceShowAndTriggerEffectProcess));
                return AccessTools.Method(method.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, "MoveNext");
            }

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
            {
                var body = instructions.ToList();
                var action = AccessTools.Field(__originalMethod.DeclaringType, "<>4__this");
                var dice = AccessTools.Field(typeof(DiceResultData), nameof(DiceResultData.TmpPunishDice));
                var penalty = AccessTools.Method(typeof(OffHandPenalty), nameof(GetPenalty));
#if DEP_CURRENT
                // IL 在 add 和 stfld 之间插入了同步标记。以读骰、常量和加法为锚点。
                int read = body.FindIndex(0, body.Count - 2, instruction => instruction.LoadsField(dice));
                int index = read + 3;
                if (read < 0 || body[index - 1].opcode != OpCodes.Add || body[index - 2].opcode != OpCodes.Ldc_I4_1 ||
                    !body.Skip(index).Take(8).Any(i => i.StoresField(dice)))
#else
                int index = body.FindIndex(0, body.Count - 2, instruction => instruction.StoresField(dice));
                if (index < 2 || body[index - 1].opcode != OpCodes.Add || body[index - 2].opcode != OpCodes.Ldc_I4_1)
#endif
                {
                    ValennaPlugin.Instance.Warn("副本武器找不到副手惩罚骰入口。");
                    return body;
                }
                body[index - 2].opcode = OpCodes.Ldarg_0;
                body[index - 2].operand = null;
                body.InsertRange(index - 1, new[] {
                    new CodeInstruction(OpCodes.Ldfld, action),
                    new CodeInstruction(OpCodes.Call, penalty)
                });
                return body;
            }

            private static int GetPenalty(BattleActiveBehaviorData action)
            {
                var weapon = action.BattleSkillData?.OffHandWeapon;
                return ValennaKit.IsItem(weapon, ValennaBossEncounter.Gunblade) ||
                    ValennaKit.IsItem(weapon, ValennaBossEncounter.Cutlass) ? 0 : 1;
            }
        }
    }
}
