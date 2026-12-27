#if DEP_CURRENT
using System;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using UnityEngine;

namespace BusCombat
{
    public static class ClashDamage
    {
        // 基础近战攻击的适配由场景作者显式选用。弹药、双持或有自己段落的技能应单独登记。
        public static ClashMove Melee(BattleActiveBehaviorData action,BattleRole target){
            if(action.Targets.Count!=1)return null;
            var power=WeaponPower(action,out var data);
            return power==null?null:new ClashMove(power,result=>Apply(action,target,result,data,1,true));
        }
        // 选槽时原生名单尚未写入。仅供单目标选招预览，不创建可执行的攻击。
        public static ClashPower PreviewMelee(BattleActiveBehaviorData action)=>WeaponPower(action,out _);
        static ClashPower WeaponPower(BattleActiveBehaviorData action,out DamageData data){
            data=null;
            var skill=action.BattleSkillData;
            if(skill?.Config==null||!skill.Config.NeedDamage||!skill.Config.UseWeaponDamage||
               skill.OffHandWeapon!=null||
               skill.Config.DiceConfig?.SelfDiceData?.Skill!=EExploreSkill.Combat)return null;
            data=skill.GetDamageData(false);
            if(string.IsNullOrWhiteSpace(data?.Value))return null;
            var dice=new DiceValueData();
            dice.FreshDiceValue(data.Value);
            int power=dice.GetValue(true);
            if(power<=0)return null;
            int n=Math.Max(1,skill.GetSkillEffectCount(false));
            var actor=action.Self;
            int db=actor.Data.DamageBonus?.GetValue(true)??0;
            var name=skill.Config.Name?.InputText;
            return new ClashPower(string.IsNullOrEmpty(name)?"近战攻击":name,power,
                (double)power/n,n,BattleClash.Heads(actor),modifier:db*.5);
        }

        // 逐段走原生伤害计算、护甲、护盾、受击和伤害事件。始终克隆模板，禁止修改共用技能表。
        public static async Task Apply(BattleActiveBehaviorData action,BattleRole target,ClashOutcome result,
            DamageData template,double factor=1,bool weapon=false){
            var actor=action.Self;
            var fight=actor.CurFightContent;
            var skill=action.BattleSkillData;
            int round=fight.Round;
            bool Live()=>fight==CurrentGame.FightContent&&fight.Round==round&&!fight.IsFightOver&&
                !fight.IsRestartBattleBreak&&!fight.IsGiveUpBattleBreak&&!CoreHelper.GameOptionIsBreak&&
                !actor.IsDeath&&!actor.IsRemoved&&!actor.IsEscape&&!target.IsDeath&&!target.IsRemoved&&!target.IsEscape;
            for(int i=result.Removed;i<result.Power.Length&&Live();i++){
                if(actor.Model!=null)actor.Model.PlayModelAnim("Attack");
                var dmg=template.Clone();
                dmg.Value=result.Power[i].ToString();
                dmg.DB_Bonus=0f;
                var extra=new DamageAdditionalData{Weapon=weapon?skill.MasterHandWeapon:null,DiceResult=EDiceResult.Success,
                    IsWeaponDamage=weapon,EnableChangeDamageValue=true,SourceType=EDamageSourceType.BattleSkill};
                var source=new DamageSourceRecord{Source=actor,BattleSkill=skill,SourceType=DamageSourceRecord.EDamageSourceType.BattleSkill};
                var log=new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,EffectType=EBattleLogEffectType.Damage};
                int raw=await CoreHelper.CalculationDamage(dmg,actor,target,extra);
                if(!Live())break;
                await target.OnHit(actor,(int)Math.Ceiling(Math.Max(0,raw)*factor),dmg,extra,source,log);
                for(float t=0;t<.18f&&Live();t+=Mathf.Max(.001f,Time.unscaledDeltaTime))await new WaitForEndOfFrame();
            }
        }
    }
}
#endif
