using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        internal const int Staff=886111, Mask=886112, Terminal=886113, Suit=886114, Shield=886115, Tool=886116, Die=886117, Limit=886118;
        internal const int LostOracle=886361,OracleHand=886362,Reunion=886363,RoofSuit=886364,RoofTerminal=886365;
        internal const int First=886121, Replica=886130, Last=886132, Counter=886133, Father=886141, Oracle=886144;
        internal const int Concealed=886151, Wound=886152, Mark=886153, Blessing=886154, Karma=B.KarmaId, Hermes=886156,
            Addiction=886157, Heart=886158, Strong=B.StrongId, Sinking=B.SinkingId, Vulnerable=B.VulnerableId, Shin=B.ShinId, Unlock=886163, Order=886166;
        static bool Alive(BattleRole x)=>x?.Data!=null&&!x.IsDeath&&!x.IsEscape&&!x.IsRemoved;
        static bool IsRienPartner(RoleData d)=>d?.ConfigId==Plugin.Partner && (d is PartnerRoleData || d.ConfigData is PartnerData);
        // 只向配套建卡包声明已成功注册。独立模型从不依赖接待战的程序集。
        public static bool InvestigatorAvailable=>registration!=null;
        const string InvestigatorModel="rien_investigator_v1";
        const int InvestigatorCareer=886502;
        internal static bool IsRienInvestigator(RoleData d){
#if DEP_CURRENT
            return d is HeroRoleData and not PartnerRoleData &&
                d.Custom_ProfessionId==InvestigatorCareer &&
                (d.Custom_RoleModelName==InvestigatorModel ||
                    string.IsNullOrEmpty(d.Custom_RoleModelName)&&d.Custom_ModelReference?.Key==InvestigatorModel) &&
                d.Traits?.Exists(t=>t?.Id==Father)==true&&d.Traits.Exists(t=>t?.Id==886149)&&
                ProjectX.Modding.RuntimeModLoader.LoadedMods.Any(mod=>mod.Instance?.GetType().FullName=="RienInvestigator");
#else
            return false;
#endif
        }
        static bool Mine(BattleRole x)=>IsRienPartner(x?.Data)||IsRienInvestigator(x?.Data)||IsRoofBoss(x);
        // 技能版本、累计回合和左右脸均不决定面具。锁血当回合仍有假面。
        static bool Unmasked(BattleRole x)=>Layers(x,Wound)>0;
        static bool IsAddicted(BattleRole x)=>Mine(x)&&Unmasked(x)&&Layers(x,Addiction)>0;
        static bool Has(BattleRole x,int trait)=>x?.Data?.Traits?.Exists(t=>t?.Id==trait)==true;
        static bool Id(MOD_Dynamic_Item item,int id)=>item?.Config?.ItemId==id || item?.Id==id;
        static bool Wears(BattleRole x,int id){
            if((id is Mask or Staff)&&IsRoofBoss(x))return true;
            var data=x?.Data;
            if(data==null)return false;
            if(id==Staff)return data.Equips?.Exists(IsStaff)==true||data.Weapons?.Exists(IsStaff)==true;
            return data.Equips?.Exists(i=>Id(i,id))==true||data.Weapons?.Exists(i=>Id(i,id))==true;
        }
        static bool Skill(int id)=>id>=First&&id<=Last||id==Daughter;
        static int Layers(BattleRole x,int id)=>B.Layers(x,Effective(x,id));
        static IDisposable registration;
#if !DEP_CURRENT
        static GameEventManager events;
#endif
        static readonly ConditionalWeakTable<RoleData, SemaphoreSlim> Gates=new();
        static Sprite clashBadge,forestPortrait,forestAction;
        static Sprite RoofSprite(string name){
            if(string.IsNullOrEmpty(Sound.ResourceRoot))return null;
            var path=Path.Combine(Sound.ResourceRoot,"屋顶",name+".png");
            var texture=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            Sprite result=null;
            try{
                if(ImageConversion.LoadImage(texture,File.ReadAllBytes(path),true))
                    result=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            }catch(Exception error){Plugin.Warn(name+"读取失败 "+error.Message);}
            finally{if(result==null)UnityEngine.Object.Destroy(texture);}
            return result;
        }
        static void FreeRoofSprite(ref Sprite sprite){
            if(sprite==null)return;
            var texture=sprite.texture;
            UnityEngine.Object.Destroy(sprite);UnityEngine.Object.Destroy(texture);sprite=null;
        }
#if DEP_CURRENT
        // 单机版的旧框架没有这两个成员。避免 Register 在进入存档前就因缺少成员而中止。
        static bool legacyStaffLock;
        static void RegisterPartnerUI(BusProfile profile){
            var bind=typeof(BusProfile).GetMethod("LockPartnerMythicalItem",new[]{typeof(int),typeof(int)});
            legacyStaffLock=bind==null;
            if(legacyStaffLock)Plugin.Warn("旧版巴士框架，使用伙伴双蛇杖兼容锁定。");
            else bind.Invoke(profile,new object[]{Plugin.Partner,Staff});
        }

        // 旧单机版已经接入 FreshView。只替换本次绑定的操作回调，换人时原生 Clear/Init 会重置。
        [HarmonyPatch(typeof(UICharacterMythicalItemInfoGradeElement),nameof(UICharacterMythicalItemInfoGradeElement.FreshView))]
        static class LegacyStaffEdit {
            static void Postfix(UICharacterMythicalItemInfoGradeElement __instance){
                var row=__instance;
                if(!legacyStaffLock||row.OnClicked?.Target is not UICharacterMythicalItemInfoPage page||
                   page.ShowType!=EUICharacterMythicalItemInfoPanelEnterType.Edit||
                   page.CurLibraryData is not PartnerLibraryData||page.CurRole?.ConfigId!=Plugin.Partner||
                   row.ProjectionData is not {} slot||
                   page.CurRole.RoleMythicalItemDatas?.Find(g=>g?.Grade==slot.Grade)?.MythicalId!=Staff)return;
                var original=row.Data;
                row.OnClicked=Locked;
                // 原生箭头先改格子，再由 OnValueChanged 写入角色。此时只复原显示。
                row.OnValueChanged=element=>{element.Data=original;Locked(element);};
            }
            static void Locked(UICharacterMythicalItemInfoGradeElement row){
                row.ClickedElement=false;
                _=PrefabSingleton<UIMsgHintPanel>.Instance.ShowPopup(
                    new LocalizationKeyData{InputText="此伙伴不可编辑此神话物品"},needClick:false);
            }
        }
#endif
        internal static void Register()
        {
            var p=new BusProfile{DamageBonus=PersonalBonus,BeforeReduction=Reduce,StatusImpact=RoofImpact};
#if DEP_CURRENT
            RegisterPartnerUI(p);
#endif
            p.Skills.Add(Daughter,3);p.SkillTags[Daughter]=SkillTag.NoSupport;
            p.SkillColors.Add(Daughter,new Color32(255,222,45,255));
            for(int j=0;j<8;j++)p.Traits.Add(886340+j,new[]{3,2,1,3,0,0,1,1}[j]);
            if(typeof(BusProfile).GetField("TraitBadges")?.GetValue(p) is Dictionary<int,(Color32,Sprite)> badges){
                clashBadge=RoofSprite("对抗");
                if(clashBadge!=null)badges.Add(ClashTrait,(new Color32(96,239,94,255),clashBadge));
            }
            foreach(int id in new[]{886348,886349,886354,886355})p.Traits.Add(id,id==886354?1:id==886349?2:3);
            // 9-50 按每张卡自己的危险标识登记。强力技能判定独立于界面警告。
            for(int id=First;id<=Last;id++)
                p.Skills.Add(id,id==Last?0:id>=Replica?3:id>=First+6?2:0);
            Color32[] colors={new(89,223,79,255),new(73,114,250,255),new(55,211,255,255),new(248,59,54,255)};
            for(int id=First;id<=Last;id++)p.SkillColors.Add(id,colors[(id-First)/3]);
            for(int id=Replica;id<=Last;id++)p.SkillTags[id]=SkillTag.Ultimate;
            p.Skills.Add(Counter,0);
            p.SkillColors.Add(Counter,new Color32(232,180,80,255));
            p.Traits.Add(886149,0);
            int[] warnings={1,3,2,3,0,0};
            for(int n=0;n<warnings.Length;n++)p.Traits.Add(Father+n,warnings[n]);
            p.MeterActors.Add(Plugin.Partner);
            p.MeterActors.Add(RoofBoss);
            RoofMotion(true);RegisterRoofSlots(true);
            var deck=new Deck(3){Eligible=x=>Mine(x)&&!Wears(x,Die)};
            for(int t=0;t<3;t++){
                int id=First+3*t;
                deck.Add(id,4-t);
                deck.Variants.Add(id,new[]{id,id+1,id+2});
            }
            p.Hands.Add(Plugin.Partner,deck);
#if DEP_CURRENT
            p.BindHand(Plugin.Partner, actor => IsRienInvestigator(actor.Data));
#endif
            registration=BusApi.Register("ttrpg.rien.partner",p);
            BusApi.ActionIconChanged+=Seal.Selected;
#if !DEP_CURRENT
            Listen();
#endif
        }
#if DEP_CURRENT
        // 正式版不再广播 GamePlay.EnterModule。跟随单机角色自己的入本流程，等待原生初始化。
        [HarmonyPatch(typeof(GameNetRoleTrigger),nameof(GameNetRoleTrigger.EnterModule))]
        static class PartnerEntry {
            static void Postfix(BattleRole __0,ref Task __result){
                if(Mine(__0))__result=After(__result,__0);
            }
            static async Task After(Task prior,BattleRole role){
                await prior;
                await Prepare(role,true,entering:true);
            }
        }

        [HarmonyPatch(typeof(GameWorld),nameof(GameWorld.Install),new[]{typeof(BaseWorldCreateInfo)})]
        static class RestorePartnerGear {
            static void Postfix(ref Task __result)=>__result=After(__result);
            static async Task After(Task prior){
                await prior;
                foreach(var role in BattleHelper.GetAllTeamRoleList(containsHero:true).Distinct()){
                    if(!IsRienPartner(role?.Data)&&!IsRienInvestigator(role?.Data))continue;
                    try{await Prepare(role,true,entering:true);}
                    catch(Exception error){Plugin.Warn("里恩装备恢复失败 "+error);}
                }
            }
        }
#else
        internal static void Listen(){
            if(!Singleton<GameEventManager>.HasInstance || events==Singleton<GameEventManager>.Instance)return;
            if(events!=null)events.RemoveListener(EGameEvent_GamePlay.EnterModule,Enter);
            events=Singleton<GameEventManager>.Instance;
            events.AddListener(EGameEvent_GamePlay.EnterModule,Enter);
        }
#endif
        internal static void Stop(){
            ClearAim();DropOpening();ReleaseCinema();RoofMotion(false);RegisterRoofSlots(false);
            BusApi.ActionIconChanged-=Seal.Selected;
            registration?.Dispose();registration=null;
            HideForestCard();
            FreeRoofSprite(ref clashBadge);FreeRoofSprite(ref forestPortrait);FreeRoofSprite(ref forestAction);
#if DEP_CURRENT
            Aura.ClearAll();Sound.Shutdown();
#else
            if(events!=null)events.RemoveListener(EGameEvent_GamePlay.EnterModule,Enter);
            events=null;Aura.ClearAll();Sound.Shutdown();
#endif
        }
#if DEP_CURRENT
        // 单机剧本的持久文本现由 ModuleInfo.EventRecords 管理。只写里恩自有键。
        sealed class ModuleFlags {
            readonly ModuleInfoRecord record;
            public ModuleFlags(ModuleInfoRecord record){this.record=record;}
            public bool ContainsKey(string key)=>record.TryGetPlayerRoleContentStorage(key,out _);
            public bool TryGetValue(string key,out string value)=>record.TryGetPlayerRoleContentStorage(key,out value);
            public string this[string key]{set=>record.SetPlayerRoleContentStorage(key,value);}
        }
        static ModuleFlags Flags(){
            if(BattleHelper.Record==null)return null;
            var info=BattleHelper.ModuleInfo;
            return info==null?null:new ModuleFlags(info);
        }
#else
        static async Task Enter(int id,params object[] args){
            foreach(var role in (args??Array.Empty<object>()).OfType<BattleRole>())if(Mine(role))await Prepare(role,true);
        }
        static Dictionary<string,string> Flags(){
            var record=BattleHelper.Record;
            if(record==null)return null;
            record.MapSaveRecord??=new MapRecordData();
            return record.MapSaveRecord.ParamDict??=new Dictionary<string,string>();
        }
#endif
        static string Key(BattleRole role,string name)=>"rien.886101/"+role.Data.RoleLibraryKey+"/"+name;
        // 两张旧表仅供反序列化，均无属性或事件。旧档的 Config 可能尚未绑定，
        // 原版 RemoveTrait 按 Config.Id 查找会漏掉它们。按存档 Id 移除所有副本。
        internal static bool RetireLegacyTraits(RoleData d){
            if(!IsRienPartner(d)||d.Traits==null)return false;
            return d.Traits.RemoveAll(t=>{
                if(t?.Id is not (886147 or 886148))return false;
#if !DEP_CURRENT
                if(Singleton<GameEventManager>.HasInstance)t.ClearAllListener();
#endif
                return true;
            })>0;
        }
#if DEP_CURRENT
        // 调查员不继承伙伴的神话物品槽、奖励、整套行装或伙伴身份。只在副本物品表就绪后换装。
        static async Task EquipInvestigator(BattleRole x){
            var d=x.Data;
            var inventory=CoreHelper.RoleItems;
            if(string.IsNullOrEmpty(d.Key)||inventory==null||!inventory.TryGetValue(d.Key,out var items)||
               items?.BagItems==null||items.Weapons==null||items.Equips==null)return;
            var staff=d.Weapons.Find(IsStaff)??d.Equips.Find(IsStaff)??d.BagItems.Find(IsStaff);
            if(staff==null){
                var template=StaffTemplate(Staff);
                if(template!=null){
                    var config=Singleton<ResManager>.Instance.ItemFactory.GetData(template);
                    if(config!=null)await d.AddItem(config,showAddItemTip:false,triggerAutoEquip:false);
                    staff=d.BagItems.Find(IsStaff);
                }
            }
            var mask=d.Equips.Find(o=>Id(o,Mask))??d.BagItems.Find(o=>Id(o,Mask));
            if(mask==null){
                await d.AddItem(Mask,showAddItemTip:false,triggerAutoEquip:false);
                mask=d.BagItems.Find(o=>Id(o,Mask));
            }
            if(staff!=null&&!d.Weapons.Contains(staff)&&Configure(staff,x)){
                var old=d.Weapons.Where(o=>o!=null&&o.Id!=0&&!IsStaff(o)).Distinct().ToArray();
                if(d.Equips.Contains(staff))await staff.UnEquipItem(x,true);
                try{
                    foreach(var weapon in old)if(d.Weapons.Contains(weapon))await weapon.UnEquipWeapon(x,true);
                    if(!d.Equips.Contains(staff)&&d.BagItems.Contains(staff))await staff.EquipWeapon(x,0,false);
                }finally{
                    if(!d.Weapons.Exists(IsStaff)){
                        for(int i=0;i<old.Length;i++)
                            if(d.BagItems.Contains(old[i])&&!d.Weapons.Contains(old[i]))await old[i].EquipWeapon(x,i,false);
                    }
                }
            }
            if(mask!=null){
                await RestoreSlot(x,mask,Mask);
                if(!d.Equips.Contains(mask)){
                    var old=d.Equips.Where(o=>o!=null&&o.Id!=0&&mask.EquipType!=EEquipType.None&&o.EquipType==mask.EquipType).ToArray();
                    try{
                        foreach(var prior in old)await prior.UnEquipItem(x,true);
                        if(d.BagItems.Contains(mask))await mask.EquipItem(x,false);
                    }finally{
                        if(!d.Equips.Contains(mask))
                            foreach(var prior in old)if(d.BagItems.Contains(prior))await prior.EquipItem(x,false);
                    }
                }
            }
            if(!Wears(x,Mask)||!Wears(x,Staff))Plugin.Warn("里恩调查员入本装备未全部穿戴，请核对武器和假面栏。");
            if(Wears(x,Mask)&&Layers(x,Wound)==0&&Layers(x,Concealed)==0)await Set(x,x,Concealed,1);
            RefreshMask(x);
        }
#endif
        static async Task Prepare(BattleRole x,bool equip,bool entering=false){
            if(!Mine(x)||x.IsDeath)return;
            if(IsRoofBoss(x)){
                if(!Unmasked(x)&&Layers(x,Concealed)==0)await Set(x,x,Concealed,1);
                return;
            }
            var d=x.Data;
            var gate=Gates.GetValue(d,_=>new SemaphoreSlim(1));
            await gate.WaitAsync();
            try{
#if DEP_CURRENT
                if(IsRienInvestigator(d)){
                    if(d.BattleSkills?.Count>0)
                        for(int id=First;id<=Counter;id++)
                            if(!d.BattleSkills.Exists(k=>k.Id==id))await d.AddBattleSkill(id,false,new List<string>());
                    if(entering&&equip&&Flags()!=null)await EquipInvestigator(x);
                    return;
                }
#endif
                RetireLegacyTraits(d);
                for(int id=Father;id<=Father+5;id++)if(!Has(x,id))await TraitHelper.AddTrait(d,id,false,false,false,false);
                if(d.BattleSkills!=null&&!d.BattleSkills.Exists(k=>k.Id==Counter))
                {
#if DEP_CURRENT
                    // 4.0.1 只在 BattleSkills 为空时调用 FreshBattleSkill。进本前先补 886133 会让它跳过
                    // 整张技能表，只剩一张 ActionType=技能的技能，攻击菜单因此为空。
                    // 该技能已在伙伴配置的 CharacterSkillList 中，等 4.0.1 初始化后再兜底。
                    if(d.BattleSkills.Count>0)await d.AddBattleSkill(Counter,false,new List<string>());
#else
                    await x.AddBattleSkill(Counter,false,"rien.counter");
#endif
                }
                if(!Has(x,886149))await TraitHelper.AddTrait(d,886149,false,false,false,false);
                d.RoleMythicalItemDatas??=new List<MythicalGradeData>();
                var grade=d.RoleMythicalItemDatas.Find(o=>o?.Grade==EMythicalItemPriceGrade.First);
                if(grade==null)d.RoleMythicalItemDatas.Add(grade=new MythicalGradeData{Grade=EMythicalItemPriceGrade.First});
                if(grade.MythicalId<=0)grade.MythicalId=Staff;
#if DEP_CURRENT
                // 未登记的角色读到的是临时列表，不能据此发放道具或消耗发放标记。
                if(!equip||string.IsNullOrEmpty(d.Key))return;
                var inventory=CoreHelper.RoleItems;
                if(inventory==null||!inventory.TryGetValue(d.Key,out var items)||
                   items?.BagItems==null||items.Weapons==null||items.Equips==null)return;
#else
                if(!equip||d.BagItems==null||d.Weapons==null||d.Equips==null)return;
#endif
                await PreferOracle(d);
                var flags=Flags();
                for(int id=Staff;id<=Limit;id++){
                    var item=id==Staff?d.Weapons.Find(IsStaff)??d.Equips.Find(IsStaff)??d.BagItems.Find(IsStaff):
                        d.Equips.Find(o=>Id(o,id))??x.GetCurrentAllItem().Find(o=>Id(o,id));
                    string key=Key(x,"gear/"+id);
                    if(item==null && id>Mask && (flags==null||flags.ContainsKey(key)))continue;
                    if(item==null){
                        if(id==Staff){
                            var staff=Singleton<ResManager>.Instance.ItemFactory.GetData(StaffTemplate(Staff));
                            if(staff!=null)await d.AddItem(staff,showAddItemTip:false,triggerAutoEquip:false);
                        }
                        else if(id==Limit)await d.AddItem(id,1);
                        else await d.AddItem(id,showAddItemTip:false,triggerAutoEquip:false);
                        item=d.BagItems.Find(o=>Id(o,id));
                    }
                    if(item==null)continue;
                    if(flags!=null)flags[key]="1";
                    if(id==Mask||id==Suit)await RestoreSlot(x,item,id);
                    if(id==Staff){
#if DEP_CURRENT
                        if(d.Weapons.Any(w=>w!=null&&w.Id!=0&&!IsStaff(w)))continue;
#endif
                        if(Configure(item,x)&&!d.Weapons.Contains(item)){
                            // 旧档中已经穿戴的同一件物品要先撤销旧效果，避免重复加生命上限。
                            if(d.Equips.Contains(item))await item.UnEquipItem(x,true);
                            if(!d.Equips.Contains(item))await item.EquipWeapon(x,0,false);
                        }
                    }
                    if(id==Mask&&!d.Equips.Contains(item)){
#if DEP_CURRENT
                        if(item.EquipType!=EEquipType.None&&d.Equips.Any(other=>other!=null&&other.Id!=0&&other.EquipType==item.EquipType))continue;
#endif
                        await item.EquipItem(x,false);
                    }
                }
                if(Wears(x,Mask)&&Layers(x,Wound)==0&&Layers(x,Concealed)==0)await Set(x,x,Concealed,1);
                RefreshMask(x);
            }finally{gate.Release();}
        }

        // 原版的两处专用格分别是 Book 和 Cloth。旧版假面、西装都可能还与专用格装备同时穿着。
        static async Task RestoreSlot(BattleRole role, MOD_Dynamic_Item item, int id){
            var d=role.Data;
            var template=Singleton<ResManager>.Instance.ItemFactory.Find(id);
            if(template?.Equip==null)return;
#if DEP_CURRENT
            item.TargetRoleKey=role.Key;
#else
            item.SourceRole=role;
#endif
            if(item.Config?.Equip?.EquipType!=template.Equip.EquipType || id==Mask&&!item.Config.IsCantDisboard)
                item.Config=template;
            if(!d.Equips.Contains(item))return;
            var slot=item.EquipType;
            if(slot==EEquipType.None)return;
            foreach(var other in d.Equips.Where(i=>i!=null && i!=item && i.EquipType==slot).ToArray()){
                if(other.Config?.IsCantDisboard==true){
                    // 不强摘其它锁定物品。维持这件旧装备原有的普通位置，解除占用后再迁移。
                    var copy=CloneGear(template);
                    copy.Equip.EquipType=EEquipType.None;
                    item.Config=copy;
                    break;
                }
                await other.UnEquipItem(role);
            }
        }
        static ItemData CloneGear(ItemData source){
            var copy=(ItemData)CloneObject.Invoke(source,null);
            copy.EquipmentConfigData=(BaseEquipmentConfigData)CloneObject.Invoke(source.EquipmentConfigData,null);
            return copy;
        }

        // 保留同一把物品锁和物品 ID。仅复制实例的显示配置，不重穿装备，也不重复发放状态。
        static void RefreshMask(BattleRole role){
            if(!Mine(role)||!UpdateMaskArt(role))return;
            if(!PrefabSingleton<UIItemManagementPanel>.HasInstance)return;
            var panel=PrefabSingleton<UIItemManagementPanel>.Instance;
            if(panel!=null&&panel.isActiveAndEnabled&&panel.CurSelectRole==role)
                _=panel.UpdateCurSelectRoleWeaponAndEquip();
        }
        const string WoundDescription="rien.partner.886112.WoundDes";
        static bool UpdateMaskArt(BattleRole role){
            var item=role.Data?.Equips?.Find(o=>Id(o,Mask));
            if(item?.Config?.Equip==null)return false;
            var wound=Layers(role,Wound)>0?role.GetBuff(Wound)?.Config:null;
            bool switched=item.Config.ItemEffectDes?.TarKey==WoundDescription;
            if((wound!=null)==switched)return false;
            var template=Singleton<ResManager>.Instance.ItemFactory.Find(Mask);
            if(template?.Equip==null)return false;
            item.Config=MaskAppearance(template,wound,item.Config.Equip.EquipType);
            return true;
        }
        static ItemData MaskAppearance(ItemData template,BuffTableData wound,EEquipType slot){
            if(wound==null&&template.Equip.EquipType==slot)return template;
            var copy=CloneGear(template);
            copy.Equip.EquipType=slot;
            if(wound==null)return copy;
            copy.IconPath=wound.IconPath;
            copy.IconPathReference=wound.IconPathReference;
            copy.ItemName=new LocalizationItemKeyData{
                TarKey=wound.Name.TarKey,SheetKey=wound.Name.SheetKey,InputText=wound.Name.InputText
            };
            copy.Equip.OverrideDesc=copy.ItemEffectDes=new LocalizationItemKeyData{
                TarKey=WoundDescription,InputText="自动装备，不可卸下。获得灼烧着的伤口。战斗结束时若生命值高于上限的60%，恢复为遮盖伤口的假面。"
            };
            return copy;
        }
        [HarmonyPatch(typeof(UIItemManagementPanel),nameof(UIItemManagementPanel.UpdateCurSelectRoleWeaponAndEquip))]
        static class MaskInInventory {
            static void Prefix(UIItemManagementPanel __instance){
                var role=__instance.CurSelectRole;
                BindStaff(role);
                if(Mine(role))UpdateMaskArt(role);
            }
        }

        // 原生背包会直接读取 Config.ItemType，单独拦截 ItemType getter 会漏掉读档和转交。
        static readonly MethodInfo CloneObject=AccessTools.Method(typeof(object),"MemberwiseClone");
        const int StaffHand=886119;
        static bool IsOracle(MOD_Dynamic_Item item)=>Id(item,LostOracle)||Id(item,OracleHand);
        static bool IsStaff(MOD_Dynamic_Item item)=>Id(item,Staff)||Id(item,StaffHand)||IsOracle(item);
        static bool WearsOracle(BattleRole x)=>x?.Data?.Equips?.Exists(IsOracle)==true||x?.Data?.Weapons?.Exists(IsOracle)==true;
        static ItemData StaffTemplate(int form){
            // 工坊物品的原生 Id 来自 UniqueKey，表内 ItemId 才是模组编号。
            var factory=Singleton<ResManager>.Instance.ItemFactory;
            return factory.UGC?.Find(q=>q?.ItemId==form)??factory.Find(form);
        }
        static bool Configure(MOD_Dynamic_Item item,BattleRole owner){
            if(!IsStaff(item)||owner?.Data==null)return false;
            bool weapon=Mine(owner);
#if DEP_CURRENT
            item.TargetRoleKey=owner.Key;
#else
            item.SourceRole=owner;
#endif
            var cfg=item.Config;
            bool reward=IsOracle(item);
            int baseId=reward?LostOracle:Staff;
            if(cfg?.ItemId==baseId&&(weapon?cfg.Weapon?.DoubleWeapon==true&&cfg.IsCantDisboard:
                cfg.Equip?.EquipType==EEquipType.None&&!cfg.IsCantDisboard))return true;
            if(!Singleton<ResManager>.HasInstance)return false;
            var template=StaffTemplate(weapon?(reward?OracleHand:StaffHand):baseId);
            if(template==null||(weapon?template.Weapon==null:template.Equip==null))return false;
            var copy=CloneGear(template);
            copy.ItemId=baseId;
            copy.UniqueKey="rien_"+baseId;
            item.Config=copy;
            item.DamageDice=new DiceValueData();
            return true;
        }
        static void BindStaff(BattleRole owner){
            var d=owner?.Data;
            if(d==null)return;
            void Bind(List<MOD_Dynamic_Item> list){
                if(list!=null)foreach(var item in list)if(IsStaff(item))Configure(item,owner);
            }
            Bind(d.Weapons);Bind(d.Equips);Bind(d.BagItems);
        }
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.ItemType),MethodType.Getter)]
        static class ItemForm{
            static void Prefix(MOD_Dynamic_Item __instance){
                if(IsStaff(__instance))Configure(__instance,__instance.SourceRole);
            }
        }
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.Reload))]
        static class StaffReload{
#if DEP_CURRENT
            static void Postfix(MOD_Dynamic_Item __instance){
                if(IsStaff(__instance)&&Configure(__instance,__instance.SourceRole))__instance.DamageDice=new DiceValueData();
#else
            static void Postfix(MOD_Dynamic_Item __instance,BattleRole __0){
                if(IsStaff(__instance)&&Configure(__instance,__0))__instance.DamageDice=new DiceValueData();
#endif
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.FreshData))]
        static class LegacyTraits{
            static void Postfix(RoleData __instance,ref Task __result){
                if(IsRienPartner(__instance))__result=After(__result,__instance);
            }
            static async Task After(Task original,RoleData d){
                await original;
                // 老存档可能在添加「心——里恩」说明特质之前建立。只补说明，不发放心状态。
                if(RetireLegacyTraits(d)&&d.Role?.Data==d&&!Has(d.Role,886149))
                    await TraitHelper.AddTrait(d,886149,false,false,false,false);
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.FreshData))]
        static class StaffInventory{
            static void Postfix(RoleData __instance,ref Task __result){
                if(__instance.Weapons?.Exists(IsStaff)==true||__instance.Equips?.Exists(IsStaff)==true||
                   __instance.BagItems?.Exists(IsStaff)==true)__result=Restore(__result,__instance);
            }
            static async Task Restore(Task original,RoleData d){
                await original;
                var owner=d.Role;
                if(owner?.Data!=d||d.Weapons==null||d.Equips==null)return;
                BindStaff(owner);
                if(Mine(owner)){
                    var old=d.Equips.Find(IsStaff);
                    if(old!=null&&Configure(old,owner)){
                        await old.UnEquipItem(owner,true);
                        if(!d.Weapons.Exists(IsStaff)&&d.BagItems.Contains(old))await old.EquipWeapon(owner,0,false);
                    }
                    await PreferOracle(d);
                    return;
                }
                // 旧版误放在手中的杖只能回普通格。已满就还给背包，不挤掉其他装备。
                foreach(var item in d.Weapons.Where(IsStaff).Distinct().ToArray()){
                    if(!Configure(item,owner))continue;
                    await item.UnEquipWeapon(owner,true);
                    if(d.BagItems.Contains(item)&&d.Equips.Count(q=>q?.EquipType==EEquipType.None)<4)
                        await item.EquipItem(owner,false);
                }
            }
        }
        // 游戏对无伤害骰的武器仍创建一条带图标的空白攻击行。
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.GetWeaponDescription))]
        static class StaffDescription{
#if DEP_CURRENT
            static void Postfix(MOD_Dynamic_Item __instance,ref Task<string> __result){
                if(IsStaff(__instance)&&__instance.Config?.Weapon!=null)
                    __result=After(__result,__instance);
            }
            static readonly AccessTools.FieldRef<MOD_Dynamic_Item,List<ItemDescriptionTipElement>> Tips=
                AccessTools.FieldRefAccess<MOD_Dynamic_Item,List<ItemDescriptionTipElement>>("_itemDescTipElements");
            static async Task<string> After(Task<string> prior,MOD_Dynamic_Item item){
                var text=await prior;
                Tips(item)?.RemoveAll(row=>row.Type==EItemDescriptionType.DescWithIcon&&row.IconIndex==0);
                return text;
#else
            static void Postfix(MOD_Dynamic_Item __instance,List<ItemDescriptionTipElement> ____itemDescTipElements){
                if(IsStaff(__instance)&&__instance.Config?.Weapon!=null)
                    ____itemDescTipElements?.RemoveAll(row=>row.Type==EItemDescriptionType.DescWithIcon&&row.IconIndex==0);
#endif
            }
        }
        // 两个入包重载都会在事件通知前写 SourceRole，先按收件人准备好实例形态。
        [HarmonyPatch]
        static class StaffTransfer{
            static IEnumerable<MethodBase> TargetMethods()=>AccessTools.GetDeclaredMethods(typeof(RoleData))
                .Where(m=>m.Name==nameof(RoleData.AddItem)&&m.GetParameters().Length>0&&
                    (m.GetParameters()[0].ParameterType==typeof(MOD_Dynamic_Item)||
                     m.GetParameters()[0].ParameterType==typeof(List<MOD_Dynamic_Item>)));
            static void Prefix(RoleData __instance,object __0){
                if(__0 is MOD_Dynamic_Item single)Configure(single,__instance.Role);
                else if(__0 is List<MOD_Dynamic_Item> list)
                    foreach(var item in list)if(IsStaff(item))Configure(item,__instance.Role);
            }
            static void Postfix(RoleData __instance,object __0,ref Task __result){
                if(IsRienPartner(__instance)&&(__0 is MOD_Dynamic_Item item&&IsOracle(item)||
                    __0 is List<MOD_Dynamic_Item> items&&items.Exists(IsOracle)))__result=After(__result,__instance);
            }
            static async Task After(Task original,RoleData role){await original;await PreferOracle(role);}
        }
        // 仅允许通关版替换里恩自己的锁定原杖。切换失败时原杖归位，绝不强拆无关装备。
        static readonly HashSet<RoleData> SwitchingOracle=new();
        static async Task PreferOracle(RoleData d){
            var role=d?.Role;
            if(!IsRienPartner(d)||role?.Data!=d||d.BagItems==null||d.Weapons==null||d.Weapons.Exists(IsOracle))return;
            var better=d.BagItems.Find(IsOracle);
            var old=d.Weapons.Find(IsStaff);
#if DEP_CURRENT
            if(better==null||d.Weapons.Any(item=>item!=null&&item.Id!=0&&!IsStaff(item))||
#else
            if(better==null||d.Weapons.Any(item=>item!=null&&!IsStaff(item))||
#endif
               !Configure(better,role)||!SwitchingOracle.Add(d))return;
            try{
                if(old!=null)await old.UnEquipWeapon(role,true);
                if(!d.Weapons.Exists(IsStaff)&&d.BagItems.Contains(better))await better.EquipWeapon(role,0,false);
            }finally{
                try{
                    if(old!=null&&!d.Weapons.Exists(IsStaff)&&d.BagItems.Contains(old))await old.EquipWeapon(role,0,false);
                }finally{SwitchingOracle.Remove(d);}
            }
        }
        // 点击、拖拽、脚本直装都在替换其它装备和应用属性之前核对栏位。
        static bool StaffSlot(MOD_Dynamic_Item item,BattleRole owner,bool weapon,ref Task result){
            if(!IsStaff(item))return true;
            var d=owner?.Data;
            if(d!=null&&weapon==Mine(owner)&&d.Equips?.Contains(item)!=true&&d.Weapons?.Contains(item)!=true
               &&Configure(item,owner))return true;
            result=Task.CompletedTask;
            return false;
        }
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.EquipWeapon))]
        static class StaffWeapon{
            static bool Prefix(MOD_Dynamic_Item __instance,BattleRole __0,ref Task __result)=>
                StaffSlot(__instance,__0,true,ref __result);
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.AddEquip),new[]{typeof(MOD_Dynamic_Item)})]
        static class StaffEquipSlot{
            static bool Prefix(RoleData __instance,MOD_Dynamic_Item __0,ref Task __result)=>
                StaffSlot(__0,__instance.Role,false,ref __result);
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.EquipWeapon))]
        static class StaffWeaponSlot{
            static bool Prefix(RoleData __instance,MOD_Dynamic_Item __0,ref Task __result)=>
                StaffSlot(__0,__instance.Role,true,ref __result);
        }
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.FreshLibPartner))]
        static class Library{
            static void Postfix(HallWorld __instance,ref Task __result)=>__result=After(__result,__instance);
            static async Task After(Task original,HallWorld hall){
                await original;
                var d=hall.HallData.PartnerData.LibraryPartners.Find(q=>q?.BaseData?.ConfigId==Plugin.Partner)?.BaseData;
#if DEP_CURRENT
                if(d==null)return;
                d.ReloadConfigData();
                if(d.ConfigData is not PartnerData)return;
                if(d.Role==null){
                    var role=new BattleRole();
                    await role.Install(d,addListener:false,sendToServer:false);
                    d.SetCacheRole(role);
                }
#else
                if(d?.GetConfig() is not PartnerData template)return;
                d.ConfigData=template;d.Role??=new BattleRole{Data=d};
#endif
                await Prepare(d.Role,false);
            }
        }
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.EquipItem))]
        static class Wear{
            static bool Prefix(MOD_Dynamic_Item __instance,BattleRole __0,ref Task __result)=>
                StaffSlot(__instance,__0,false,ref __result);
            static void Postfix(MOD_Dynamic_Item __instance,BattleRole __0,ref Task __result){
                if(Id(__instance,Mask))__result=After(__result,__0);
            }
            static async Task After(Task original,BattleRole x){
                await original;
                if(Wears(x,Mask)&&Layers(x,Wound)==0)await Set(x,x,Concealed,1);
                RefreshMask(x);
            }
        }
        [HarmonyPatch(typeof(MOD_Dynamic_Item),nameof(MOD_Dynamic_Item.UnEquipItem))]
        static class TakeOff{
            // 保留游戏清档时的强制回收路径，普通卸下和同槽替换一律受锁约束。
            static bool Prefix(MOD_Dynamic_Item __instance,BattleRole __0,bool __1,ref Task __result){
                if(__1||!Id(__instance,Mask)||!Mine(__0)||__0.Data.Equips?.Contains(__instance)!=true)return true;
                __result=Task.CompletedTask;
                return false;
            }
            static void Postfix(MOD_Dynamic_Item __instance,BattleRole __0,ref Task __result){
                if(Id(__instance,Mask))__result=After(__result,__0);
            }
            static async Task After(Task original,BattleRole x){
                await original;
                if(x?.Data==null||Wears(x,Mask))return;
#if DEP_CURRENT
                await Clear(x,Concealed);await Clear(x,Wound);await Clear(x,Addiction);await ReleaseLock(x);
#else
                await Clear(x,Concealed);await Clear(x,Wound);await Clear(x,Addiction);ReleaseLock(x);
#endif
            }
        }
        [HarmonyPatch(typeof(UIItemManagementPanel),"_GetCanUseItemsInBattle")]
        static class UseEquipped{
            static void Postfix(UIItemManagementPanel __instance,List<MOD_Dynamic_Item> __result){
                var d=__instance.CurSelectRole?.Data;
                var item=d?.Equips?.Find(q=>Id(q,Limit));
                if(item!=null&&__result!=null&&!__result.Contains(item)&&item.GetCharge(d)>0&&item.CheckCanUseInBattle())__result.Add(item);
            }
        }
        [HarmonyPatch(typeof(Item_RoleAttrOption),nameof(Item_RoleAttrOption.Run))]
        static class Restore{
            static bool Prefix(Item_RoleAttrOption __instance,MOD_Dynamic_Item __0,BattleRole __1,BattleRole __2,MOD_Dynamic_Item __3,ref Task __result){
                if(__instance.SourceKey!="rien.limit.fullheal")return true;
                int missing=__2?.Data==null?0:MaxHp(__2)-Hp(__2);
                __result=missing<=0?Task.CompletedTask:new Item_RoleAttrOption{
                    Datas={new ChangeAttrData(ERoleExtraAttribute.CurrentHp,missing.ToString())}
                }.Run(__0,__1,__2,__3);
                return false;
            }
        }
    }
}
