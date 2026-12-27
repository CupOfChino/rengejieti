using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static class Gear
    {
        static readonly ConditionalWeakTable<RoleData,SemaphoreSlim> Gates=new();
        static bool Partner(RoleData d)=>d?.ConfigId==R.Partner;
        static bool Sword(MOD_Dynamic_Item i)=>i?.Id==R.Sword||i?.Config?.ItemId==R.Sword;
        internal static void FixProjection(RoleData d){
            if(!Partner(d))return;
            var slots=d.RoleMythicalItemDatas??=new List<MythicalGradeData>();
            var first=slots.Find(g=>g?.Grade==EMythicalItemPriceGrade.First);
            if(first==null)slots.Add(first=new MythicalGradeData{Grade=EMythicalItemPriceGrade.First});
            if(first.MythicalId!=R.Sword)first.MythicalId=R.Sword;
        }

        [HarmonyPatch(typeof(GameNetRoleTrigger),nameof(GameNetRoleTrigger.EnterModule))]
        static class Enter {
            static void Postfix(BattleRole __0,ref Task __result){
                if(Partner(__0?.Data)||Investigator.Eligible(__0?.Data))__result=Prepare(__result,__0);
            }
        }
        [HarmonyPatch(typeof(GameWorld),nameof(GameWorld.Install),new[]{typeof(BaseWorldCreateInfo)})]
        static class Load {
            static void Postfix(ref Task __result)=>__result=Prepare(__result,null);
        }
        // 剧本安装与单人入本可能相继调用。先等待原生物品表建立，再按角色串行处理。
        static async Task Prepare(Task prior,BattleRole role){
            await prior;
            if(CoreHelper.IsInNetworkWorld)return;
            if(role!=null)await Ensure(role);
            else foreach(var member in CoreHelper.GetAllTeamRoleList(containsHero:true).Distinct().ToArray())
                await Ensure(member);
        }
        static async Task Ensure(BattleRole actor){
            var d=actor?.Data;
            if(d==null||actor.IsDeath||(!Partner(d)&&!Investigator.Eligible(d)))return;
            var gate=Gates.GetValue(d,_=>new SemaphoreSlim(1,1));
            await gate.WaitAsync();
            try{
                if(Partner(d))FixProjection(d);
                else{
                    await Investigator.RestoreIdentity(d);
                    if(!Investigator.Linked(d))return;
                }
                await EnsureSkills(d);
                if(string.IsNullOrEmpty(d.Key)||CoreHelper.RoleItems==null||
                    !CoreHelper.RoleItems.TryGetValue(d.Key,out var items)||items?.BagItems==null||items.Weapons==null)return;
                await Wear(actor);
            }catch(Exception e){Debug.LogWarning("[维吉尔] 入本检查失败 "+e);}
            finally{gate.Release();}
        }

        // 不抢在原生技能初始化前创建首项。后续重建技能列表也要补齐调查员手牌和行动。
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.FreshBattleSkill))]
        static class Skills {
            static void Postfix(RoleData __instance,ref Task __result){
                if(Investigator.Linked(__instance))__result=After(__result,__instance);
            }
            static async Task After(Task prior,RoleData d){
                await prior;
                if(!CoreHelper.IsInNetworkWorld&&Investigator.Linked(d))await EnsureSkills(d);
            }
        }
        static async Task EnsureSkills(RoleData d){
            if(d.BattleSkills==null||d.BattleSkills.Count==0)return;
            for(int id=R.First;id<=R.Funeral;id++)
                if(!d.BattleSkills.Exists(s=>s?.Id==id))await d.AddBattleSkill(id,false,new List<string>());
            if(!d.BattleSkills.Exists(s=>s?.Id==R.Transform))await d.AddBattleSkill(R.Transform,false,new List<string>());
        }
        static async Task Wear(BattleRole actor){
            var d=actor.Data;
            if(d.Weapons.Exists(Sword))return;
            // 伙伴的原生神话投影会先发一把，读档以及自建卡优先复用已有实例。
            var sword=d.BagItems.Find(Sword);
            if(sword==null){
                var factory=Singleton<ResManager>.Instance.Data.ItemFactory;
                var template=factory.Data.UGC?.Find(i=>i?.ItemId==R.Sword)??factory.Find(R.Sword);
                if(template==null)return;
                var instance=factory.GetData(template);
                if(instance==null)return;
                await d.AddItem(instance,showAddItemTip:false,triggerAutoEquip:false);
                sword=d.BagItems.Find(Sword);
                if(sword==null||d.Weapons.Exists(Sword))return;
            }
            await EquipBoth(actor,sword,d.Weapons,d.BagItems);
        }
        // 双槽只卸一次同一实例。旧武器回背包，若穿戴失败按原槽位穿回。
        static async Task EquipBoth(BattleRole actor,MOD_Dynamic_Item sword,List<MOD_Dynamic_Item> hands,List<MOD_Dynamic_Item> bag){
            if(hands.Exists(Sword)||!Sword(sword)||!bag.Contains(sword))return;
            var before=hands.ToArray();
            var old=before.Where(w=>w!=null&&w.Id!=0).Distinct().ToArray();
            try{
                foreach(var w in old){
                    if(hands.Contains(w))await w.UnEquipWeapon(actor,true);
                    if(hands.Contains(w)||!bag.Contains(w))return;
                }
                await sword.EquipWeapon(actor,0,false);
            }finally{
                if(!hands.Exists(Sword))
                    foreach(var w in old)if(bag.Contains(w)&&!hands.Contains(w))
                        await w.EquipWeapon(actor,Array.IndexOf(before,w),false);
            }
        }
    }
}
