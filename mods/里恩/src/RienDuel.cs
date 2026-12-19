using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace RienPartner
{
    internal static partial class Rien
    {
        // 锁血当轮保留正在执行的队首，原版和多槽都会自行移除它。其他人的行动照常。
        static void DropRemaining(List<BattleRole> queue,BattleRole boss){
            if(queue==null)return;
            for(int i=queue.Count-1;i>0;i--)if(queue[i]==boss)queue.RemoveAt(i);
        }

        static bool Stopped(BattleRole x){
            if(!IsRoofBoss(x)||StateFor(x)?.Roof is not {Open:true} r)return false;
            if(r.FinalRound>=0)return true;
            if(Hp(x)>RoofRules.DuelHp)return false;
            var f=BattleHelper.FightContent;
            r.FinalRound=f.Round;
            if(f.CurrentPhase==EFightPhase.ResultStage)DropRemaining(f.SequenceList,x);
            Plugin.RoofLog($"第 {f.Round} 回合触及 10 体力，里恩停止行动，下一回合进入对决");
            return true;
        }

        static DuelBoard Board {
            get {
                var f=BattleHelper.FightContent;
                return f!=null&&Finales.TryGetValue(f,out var end)?end.Board:null;
            }
        }

        // 临时选招数据，不登记到角色、存档或全局 BattleSkill 表。
        static BattleSkillData ForestCard(BattleRole lead){
#if DEP_CURRENT
            var card=new BattleSkillData{RoleKey=lead.Key};
#else
            var card=new BattleSkillData{Role=lead};
#endif
            var cfg=new BattleSkillTableData{
                Id=RoofRules.Forest,IsCover=true,ActionType=EBattleActionType.Attack,
                SkillType=ESkillType.Attack,NeedDice=false,CannotBeCancelled=true,
                MaxSelectCount=1,TargetSelectDatas={new TargetSelectData{TargetType=ETargetSelect.Enemy_Single}}
            };
            cfg.Name.TarKey="rien.partner.886335.Name";
            cfg.Name.InputText="森罗炎象";
            cfg.Description.TarKey="rien.partner.886335.Description";
            cfg.Description.InputText="锁定里恩｜无需检定\n下令战斗后与里恩展开最终对决。";
#if DEP_CURRENT
            InstallTemporary(card,lead,cfg);
#else
            card.Install(cfg);
#endif
            return card;
        }

        sealed class DuelBoard
        {
            public readonly BattleRole Lead,Boss;
            public readonly List<BattleSkillData> Menu;
            public bool Charging;
            readonly BattleFightContent fight;
            readonly FinaleState ending;
            readonly List<BattleRole> allies;
            readonly List<BattleNpcRole> enemies;
            readonly List<EBattleActionType> restrictions;
            readonly List<GameObject> hidden=new();
            readonly Dictionary<Button,(bool enabled,Color color)> buttons=new();
#if DEP_CURRENT
            readonly bool leadGrabbed,bossGrabbed,skip;
            readonly List<string> allyKeys,enemyKeys,controls,selected;
            readonly List<BattleRole> previousActors;
            readonly BattleRole previousControl;
            readonly bool wasHero,wasDecided,wasFinished;
            readonly List<BattleSkillData> originalSkills;
            readonly RoleData owner;
            readonly ForestSlot forestSlot=new();
            bool slotUnavailable;
            public void RefreshSlot(){
                if(slotUnavailable)return;
                try{forestSlot.Refresh(this,fight);}
                catch(Exception error){
                    // 临时 HUD 被回收时保留原生选招流程，不能让换图失败变成战败。
                    slotUnavailable=true;
                    forestSlot.Clear();
                    Plugin.Warn("森罗炎象行动槽刷新失败 "+error.Message);
                }
            }
#else
            readonly bool leadGrabbed,bossGrabbed,skip;
#endif
            public DuelBoard(BattleFightContent f,FinaleState state,BattleRole boss){
                fight=f;ending=state;Boss=boss;Lead=state.Lead;
#if DEP_CURRENT
                allies=f.Allies;enemies=f.CurWaveEnemies;
                allyKeys=f.BattleRecord.DynamicData.Allies.ToList();
                enemyKeys=f.BattleRecord.DynamicData.CurWaveEnemies.ToList();
                controls=f.BattleRecord.DynamicData.CurCanControlRoles.ToList();
                selected=f.BattleRecord.DynamicData.ActionSelectedRoles.ToList();
                previousActors=f.CurRoundControlRoleList.ToList();
                previousControl=f.CurControlRole;
                wasHero=Lead.IsHero;wasDecided=Lead.IsActionDecision;wasFinished=Lead.IsActionSelectionFinish;
                owner=Lead.Data;
                originalSkills=owner.BattleSkills;
#else
                allies=f.Allies;enemies=f.CurWaveEnemies;
#endif
                restrictions=Lead.OffActionTypes;
                leadGrabbed=Lead.IsGrabbed;bossGrabbed=boss.IsGrabbed;skip=Lead.SkipBattleAction;
                if(forestPortrait==null)forestPortrait=RoofSprite("森罗炎象卡");
                if(forestAction==null)forestAction=RoofSprite("森罗炎象行动");
                Menu=new List<BattleSkillData>{ForestCard(Lead)};
            }
            public bool Pair(BattleRole role)=>role==Lead||role==Boss;
            public bool Confirmed(){
                var a=Lead.CurrentBehaviourData;
                return Lead.IsActionDecision&&a?.ActionType==EBattleActionType.Attack&&
                    a.BattleSkillData==Menu[0]&&a.Targets?.Count==1&&a.Targets[0]==Boss;
            }
            void Hide(GameObject go){
                if(go==null||!go.activeSelf)return;
                hidden.Add(go);go.SetActive(false);
            }
#if DEP_CURRENT
            public async Task Prepare(){
#else
            public void Prepare(){
#endif
                ending.Board=this;
                // 仅更换本轮在场名单。AllAllies、原始队伍、生命状态及召唤归属原封保留。
                foreach(var other in allies.Concat<BattleRole>(enemies)){
                    if(Pair(other)||other?.Model==null)continue;
                    if(other.Model.Hud!=null)Hide(other.Model.Hud.gameObject);
                    Hide(other.Model.gameObject);
                }
#if DEP_CURRENT
                var roster=fight.BattleRecord.DynamicData;
                // 手动下令同时检查战斗记录和显示名单。对决替代 ActionStage，须在此重建两边。
                roster.CurCanControlRoles.Clear();roster.CurCanControlRoles.Add(Lead.Key);
                roster.ActionSelectedRoles.Clear();
                roster.Allies.Clear();roster.Allies.Add(Lead.Key);
                roster.CurWaveEnemies.Clear();roster.CurWaveEnemies.Add(Boss.Key);
                // 正式版从来源键两次反查，临时列表只存在于单机战斗选招期间。绝不改原列表。
                owner.BattleSkills=new List<BattleSkillData>(originalSkills){Menu[0]};
#else
                fight.Allies=new List<BattleRole>{Lead};
                fight.CurWaveEnemies=new List<BattleNpcRole>{(BattleNpcRole)Boss};
#endif
                Lead.IsGrabbed=Boss.IsGrabbed=Lead.SkipBattleAction=false;
                Lead.OffActionTypes=Enum.GetValues(typeof(EBattleActionType)).Cast<EBattleActionType>()
                    .Where(t=>t!=EBattleActionType.Attack).ToList();
#if DEP_CURRENT
                await fight.UpdateControlRoleOnRoundStart();
                if(ending.Board!=this)return;
#else
                fight.UpdateControlRoleOnRoundStart();
#endif
                fight.CurRoundControlRoleList.Clear();
                fight.CurRoundControlRoleList.Add(Lead);
                fight.SetCurrentControlRole(Lead);
                Lead.IsHero=true;
                Lead.IsActionDecision=Lead.IsActionSelectionFinish=false;
#if DEP_CURRENT
                // 正式版由 HUD 根据敌方行动自动刷新意图。
#else
                fight.IsOpenEnemeyDes=true;
#endif
                fight.BattlePerformPause=false;
                fight.NewSkillRecords.Clear();
            }
            public void Restrict(UIBattlePanel ui){
                foreach(var b in new[]{ui.Button_Attack,ui.Button_Skill,ui.Button_Magic,ui.Button_Escape,
                    ui.Button_UseLastSkill,ui.Button_ReorganizeEquip,ui.Button_ReorganizeItem,ui.Button_ChangeTeamPos}){
                    if(b==null)continue;
                    if(!buttons.TryGetValue(b,out var old)){
                        old=(b.interactable,b.targetGraphic==null?Color.white:b.targetGraphic.color);
                        buttons.Add(b,old);
                    }
                    b.interactable=b==ui.Button_Attack;
                    if(!b.interactable&&b.targetGraphic!=null)
                        b.targetGraphic.color=new Color(.42f,.42f,.42f,old.color.a);
                }
            }
            public void Restore(){
                if(ending.Board!=this)return;
                HideForestCard();
                ending.Board=null;
#if DEP_CURRENT
                forestSlot.Clear();
                owner.BattleSkills=originalSkills;
                var roster=fight.BattleRecord?.DynamicData;
                if(roster!=null){
                    roster.Allies.Clear();roster.Allies.AddRange(allyKeys);
                    roster.CurWaveEnemies.Clear();roster.CurWaveEnemies.AddRange(enemyKeys);
                    roster.CurCanControlRoles.Clear();roster.CurCanControlRoles.AddRange(controls);
                    roster.ActionSelectedRoles.Clear();roster.ActionSelectedRoles.AddRange(selected);
                    fight.CurRoundControlRoleList.Clear();fight.CurRoundControlRoleList.AddRange(previousActors);
                    fight.SetCurrentControlRole(previousControl);
                    Lead.IsHero=wasHero;Lead.IsActionDecision=wasDecided;Lead.IsActionSelectionFinish=wasFinished;
                }
#else
                fight.Allies=allies;fight.CurWaveEnemies=enemies;
#endif
                Lead.OffActionTypes=restrictions;
                Lead.IsGrabbed=leadGrabbed;Boss.IsGrabbed=bossGrabbed;Lead.SkipBattleAction=skip;
                foreach(var pair in buttons){
                    var b=pair.Key;if(b==null)continue;
                    b.interactable=pair.Value.enabled;
                    if(b.targetGraphic!=null)b.targetGraphic.color=pair.Value.color;
                }
                foreach(var go in hidden)if(go!=null)go.SetActive(true);
            }
        }

        // 从下一轮准备入口接管这一轮。避免普通回合的异常、AI、骰子和九段结算抢在下令前执行。
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.EnterPhase))]
        static class DuelRound {
            static bool Prefix(BattleFightContent __instance,EFightPhase __0,ref Task __result){
#if DEP_CURRENT
                var f=__instance;
                if(CoreHelper.IsInNetworkWorld||f.IsRestartBattleBreak||f.IsGiveUpBattleBreak)return true;
#else
                var f=__instance;
#endif
                if(__0!=EFightPhase.PreprepareStage||f.IsFightOver||f.CurrentResult!=EFightResult.None||
                   !Finales.TryGetValue(f,out var end)||!Current(f,end))return true;
                if(end.Board!=null){__result=Task.CompletedTask;return false;}
                var boss=RoofActor();
                if(StateFor(boss) is not {Roof:{} r} s||
                   !RoofRules.DuelDue(r.Open,Hp(boss),r.FinalRound,f.Round))return true;
                __result=Choose(f,end,boss,s);
                return false;
            }

            static async Task Choose(BattleFightContent f,FinaleState end,BattleRole boss,State s){
                var lead=end.Lead;
                bool Running()=>Current(f,end)&&!f.IsFightOver&&f.CurrentResult==EFightResult.None&&
                    !f.IsRestartBattleBreak&&!f.IsGiveUpBattleBreak;
                try{
                    if(!Alive(lead)||!f.Allies.Contains(lead)){
#if DEP_CURRENT
                        BattleFightContent.ServerSetBattleCurrentResult(f.Key,EFightResult.EnemeyWin);
#else
                        f.CurrentResult=EFightResult.EnemeyWin;
#endif
                        await f.CheckFightOver();
                        return;
                    }
                    var ui=PrefabSingleton<UIBattlePanel>.Instance;
                    var duel=new DuelBoard(f,end,boss);
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentPhase(f.Key,EFightPhase.PreprepareStage);
#else
                    f.CurrentPhase=EFightPhase.PreprepareStage;
#endif
                    var r=s.Roof;
                    r.FinalRound=r.FinalRound<0?f.Round-1:r.FinalRound;
                    r.Plans.Clear();r.Special=true;s.Ready=true;s.Version=Last-Replica;s.Target=lead;
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentPhase(f.Key,EFightPhase.ActionStage);
#else
                    f.CurrentPhase=EFightPhase.ActionStage;
#endif
#if DEP_CURRENT
                    await duel.Prepare();
                    if(!Running()||end.Board!=duel)return;
#else
                    duel.Prepare();
#endif
                    await ui.ShowRoundTip(EFightPhase.ActionStage);
                    if(!Running())return;
                    await lead.CurrentBehaviourData.Clear();
                    await boss.CurrentBehaviourData.Clear();
                    await RoofAI.Choose(boss,s,RoofSkill(boss,Last),new[]{lead});
                    if(!Running())return;
                    Plugin.RoofLog("终局对决，森罗炎象对 Furioso [Lacrimosa-Crescendo]，等待下令");
                    // 终局跳过常规行动轮，墨焰跟随等待下令这段时间，返回重选也不重播。
                    Aura.Track(boss);
                    duel.Charging=true;
                    try{
                        await ui.SwitchToShow(UIBattlePanel.EShowType.ActionShow);
                        // 返回重选、点中目标都不会设置 IsActionDecision。该标志由原生下令确认写入。
                        while(Running()&&!lead.IsDeath&&!duel.Confirmed()){
#if DEP_CURRENT
                            if(end.Board!=duel)return;
                            duel.RefreshSlot();
#endif
                            await Task.Yield();
                        }
                    }finally{
                        duel.Charging=false;
                        Aura.HideCharge(boss);
                    }
                    if(!Running())return;
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentPhase(f.Key,EFightPhase.ResultStage);
#else
                    f.CurrentPhase=EFightPhase.ResultStage;
#endif
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentResult(f.Key,lead.IsDeath?EFightResult.EnemeyWin:EFightResult.HeroWin);
#else
                    f.CurrentResult=lead.IsDeath?EFightResult.EnemeyWin:EFightResult.HeroWin;
#endif
                    // 和正常胜利共用 RoofEnding 的等待与跳过，交还原生战斗结束和接待结算。
                    await f.CheckFightOver();
                }catch(Exception e){
                    Plugin.Warn("终局对决中止 "+e);
#if DEP_CURRENT
                    if(Running()){BattleFightContent.ServerSetBattleCurrentResult(f.Key,EFightResult.EnemeyWin);await f.CheckFightOver();}
#else
                    if(Running()){f.CurrentResult=EFightResult.EnemeyWin;await f.CheckFightOver();}
#endif
                }finally{
                    end.Board?.Restore();
                }
            }
        }

        // 仅读取原生菜单里的技能列表。点击攻击前的可用性检查、返回后的重绘均读同一张临时卡。
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.GetAvailableBattleSkills))]
        static class DuelMenu {
            static void Postfix(BattleRole __0, ref List<BattleSkillData> __result){
                if(Board is {} duel&&__0==duel.Lead)__result=new List<BattleSkillData>(duel.Menu);
            }
        }
#else
        [HarmonyPatch]
        static class DuelMenu {
            static IEnumerable<MethodBase> TargetMethods(){
                foreach(var method in new[]{"_OnClickActionTypeButton","_ShowSkillSelectMenu"}){
                    var machine=AccessTools.Method(typeof(UIBattlePanel),method).GetCustomAttribute<AsyncStateMachineAttribute>();
                    yield return AccessTools.Method(machine.StateMachineType,"MoveNext");
                }
            }
            static List<BattleSkillData> Cards(RoleData owner){
                var duel=Board;
                return duel!=null&&owner==duel.Lead.Data?duel.Menu:owner.BattleSkills;
            }
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions){
                var field=AccessTools.Field(typeof(RoleData),nameof(RoleData.BattleSkills));
                var read=AccessTools.Method(typeof(DuelMenu),nameof(Cards));
                foreach(var ins in instructions){
                    if(ins.opcode==OpCodes.Ldfld&&Equals(ins.operand,field)){
                        ins.opcode=OpCodes.Call;ins.operand=read;
                    }
                    yield return ins;
                }
            }
        }
#endif

        [HarmonyPatch]
        static class DuelSlots {
            static bool Prepare()=>BaseSlots!=null;
            static MethodBase TargetMethod()=>AccessTools.Method("DuoActionSlot.SlotManager:CalcTargetCount");
            [HarmonyPriority(Priority.Last)]
            static void Postfix(BattleRole __0,ref int __result){
                if(Board?.Pair(__0)==true)__result=1;
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.IsUnableAct),MethodType.Getter)]
        static class DuelControl {
            static void Postfix(BattleRole __instance,ref bool __result){
                if(__result&&Board?.Pair(__instance)==true&&!__instance.IsDeath)__result=false;
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.CheckCanBeSelectedAsTarget))]
        static class DuelTarget {
            static void Postfix(BattleRole __instance,BattleRole __0,ref bool __result){
                if(!__result&&Board is {} b&&__instance==b.Boss&&__0==b.Lead)__result=true;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.UpdateSkillButtonElements))]
        static class DuelButtons {
            static void Postfix(UIBattlePanel __instance)=>Board?.Restrict(__instance);
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_ActiveLuckAtkButton")]
        static class DuelLuck {
            static void Prefix(ref bool __0){if(__0&&Board!=null)__0=false;}
        }
        [HarmonyPatch]
        static class DuelHotkeys {
            static IEnumerable<MethodBase> TargetMethods(){
                foreach(var name in new[]{"_OnClickReorganizeEquipButton","_OnClickReorganizeItemButton"})
                    yield return AccessTools.Method(typeof(UIBattlePanel),name);
            }
            static bool Prefix(ref Task __result){
                if(Board==null)return true;
                __result=Task.CompletedTask;return false;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.OnChangeTeammatePostionButtonClicked))]
        static class DuelPosition {
            static bool Prefix()=>Board==null;
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.OnClickLuckAtkButton))]
        static class DuelNoLuck {
            static bool Prefix()=>Board==null;
        }
    }
}
