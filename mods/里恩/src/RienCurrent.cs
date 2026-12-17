#if DEP_CURRENT
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace RienPartner
{
    internal static partial class Rien
    {
        static readonly Func<BattleActiveBehaviorData,string,BattleSkillData,Task> EquipTemporary =
            AccessTools.MethodDelegate<Func<BattleActiveBehaviorData,string,BattleSkillData,Task>>(
                AccessTools.Method(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.EquipSkill),
                    new[]{typeof(string),typeof(BattleSkillData)}));
        // 新版 Install 仅记 ID 和来源键。森罗炎象、反击不是全局技能，配置随实例释放。
        static readonly ConditionalWeakTable<BattleSkillData,BattleSkillTableData> TemporaryConfigs=new();

        // 终局只允许选择这张卡。前一回合的限定技能仍保留在角色身上，不影响对决。
        [HarmonyPatch(typeof(BattleSkillSelectionUtility),nameof(BattleSkillSelectionUtility.HasRestriction),new[]{typeof(BattleRole)})]
        static class DuelSelection {
            static void Postfix(BattleRole __0,ref bool __result){
                if(__result&&Board is {} duel&&__0==duel.Lead)__result=false;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),"IsBattleActionRestricted")]
        static class DuelEntry {
            static void Postfix(EBattleActionType __0,ref bool __result){
                if(Board!=null)__result=__0!=EBattleActionType.Attack;
            }
        }
        [HarmonyPatch(typeof(BattleActionSealUtility),nameof(BattleActionSealUtility.IsBattleSkillSealed))]
        static class ForestSeal {
            static void Postfix(BattleRole __0,BattleSkillData __1,ref bool __result){
                if(__result&&Board is {} duel&&__0==duel.Lead&&ReferenceEquals(__1,duel.Menu[0]))__result=false;
            }
        }
        static void InstallTemporary(BattleSkillData skill,BattleRole owner,BattleSkillTableData cfg){
            TemporaryConfigs.Add(skill,cfg);
            skill.Install(cfg,owner.Key);
        }
        [HarmonyPatch(typeof(BattleSkillData),nameof(BattleSkillData.Config),MethodType.Getter)]
        static class TemporaryConfig {
            static bool Prefix(BattleSkillData __instance, ref BattleSkillTableData __result){
                if(!TemporaryConfigs.TryGetValue(__instance,out var cfg))return true;
                __result=cfg;
                return false;
            }
        }
    }
}
#endif
