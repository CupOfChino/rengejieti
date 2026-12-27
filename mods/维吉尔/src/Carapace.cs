using System;
using System.Threading.Tasks;
using BusCombat;
using Game;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using B=BusCombat.BattleStatus;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        // 试战两项共用演练敌人，只有明确选了虫甲的那场启用。普通房间和其他模组不受影响。
        static bool HasCarapace(BattleRole x){
            if(x?.Data==null||x.IsAlly)return false;
            int id=x.Data.ConfigId;
            if(id!=R.Emperor&&(id!=Dummy||!trialShell))return false;
            var f=x.CurFightContent;
            return Live(f)&&(id==Dummy?Trial(f):Coins(f)&&!Trial(f));
        }
        static EmperorShell Carapace(BattleRole x){
            if(!HasCarapace(x)||!Alive(x))return null;
            var shell=For(x).Shell??=new EmperorShell();
            // 框架可能在 BeforeRoundStart 回调之前发放已排队的束缚。第一次读即建本轮快照。
            shell.Begin(Math.Max(1,x.CurFightContent.Round));
            return shell;
        }
        static void RefreshShell(BattleRole target,EmperorShell shell){
            if(target.GetBuff(EmperorShell.PestsId) is BuffData pests)pests.CurLayer=shell.Pests;
            if(target.GetBuff(EmperorShell.CloakId) is BuffData cloak)cloak.CurLayer=shell.Cloak;
            if(PrefabSingleton<UIBattlePanel>.HasInstance)
                PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(target);
        }
        static async Task ShellTurn(Task prior,BattleRole x,EBuffTriggerType phase){
            var f=x.CurFightContent;
            await prior;
            if(phase==EBuffTriggerType.BattleEnd){
                if(States.TryGetValue(f,out var roles)&&roles.TryGetValue(x,out var old))old.Shell=null;
                return;
            }
            if(!Live(f)||Carapace(x) is not {} shell)return;
            if(phase==EBuffTriggerType.RoundEnd){
                shell.End();
                RefreshShell(x,shell);
                return;
            }
            if(shell.Closed||shell.Displayed)return;
            shell.Displayed=true;
            foreach(int id in new[]{EmperorShell.PestsId,EmperorShell.CloakId}){
                if(x.GetBuff(id)==null)await B.GrantLayers(x,x,id,1,false,null);
                if(!Live(f)||!Alive(x))return;
            }
            RefreshShell(x,shell);
            if(shell.Exposed)await B.Grant(x,x,B.DefenceLevelDownId,10);
        }
        internal static int FilterStatus(BattleRole source,BattleRole target,int id,int count){
            if(BlockSpell(target))return 0;
            if(count<=0||source==target||!HasCarapace(target)||
                !EmperorShell.Blockable(id,true,false))return count;
            var config=Singleton<ResManager>.Instance.Data?.BuffFactory?.GetConfig(id);
            if(config?.BuffEffectType!=EBuffEffectType.Negative||Carapace(target) is not {} shell)return count;
            int left=shell.Filter(id,count,true,false);
            if(left!=count)RefreshShell(target,shell);
            return left;
        }
        // 批量施加先拦截完整层数。全挡则结束调用，有余量时虫甲已经耗尽，内部 AddBuff 不会再扣。
        [HarmonyPatch(typeof(B),nameof(B.Grant))]
        static class ShellGrant {
            static bool Prefix(BattleRole __0,BattleRole __1,int __2,ref int __3,ref Task __result)=>
                FilterBatch(__0,__1,__2,ref __3,ref __result);
        }
        [HarmonyPatch(typeof(B),nameof(B.GrantLayers))]
        static class ShellLayers {
            static bool Prefix(BattleRole __0,BattleRole __1,int __2,ref int __3,ref Task __result)=>
                FilterBatch(__0,__1,__2,ref __3,ref __result);
        }
        static bool FilterBatch(BattleRole source,BattleRole target,int id,ref int count,ref Task result){
            if(count<=0)return true;
            count=FilterStatus(source,target,id,count);
            if(count>0)return true;
            result=Task.CompletedTask;
            return false;
        }
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.AddBuff),new[]{typeof(BattleRole),typeof(BattleRole),
            typeof(int),typeof(bool),typeof(object[]),typeof(DyncBuffAttrData)})]
        static class ShellNative {
            static void Postfix(BattleRole __0,int __2,ref Task __result){
                if(__2==108&&IsEmperor(__0))__result=After(__result,__0);
            }
            static async Task After(Task prior,BattleRole x){
                await prior;
                if(Alive(x)&&B.Layers(x,108)>0)await CheckWrath(x,true);
            }
            [HarmonyPriority(Priority.First)]
            static bool Prefix(BattleRole __0,BattleRole __1,int __2,ref Task __result){
                if(FilterStatus(__1,__0,__2,1)>0)return true;
                __result=Task.CompletedTask;
                return false;
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage),new[]{typeof(uint),typeof(bool),typeof(bool),
            typeof(RoleHitData),typeof(BattleSettlementContext)})]
        static class CloakDamage {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(BattleRole __instance,ref uint __0,bool __1,bool __2,bool __runOriginal){
                if(!__runOriginal||__0==0||Carapace(__instance) is not {Cloak:>0} shell)return;
                uint raw=__0;
                __0=shell.Pay(raw);
                RefreshShell(__instance,shell);
                var model=__instance.Model;
                if(model==null||__0!=0)return;
                if(__1)model.PlayHit();
                if(__2&&model.Hud!=null)model.Hud.ShowHudNum((int)raw,model.transform,isHit:true);
            }
        }
    }
}
