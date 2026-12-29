using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;
using UnityEngine;

// 接待战提供版本握手和战斗识别。未加载配套接待战时不注册任何额外配置。
public sealed partial class RienInvestigator {
    static readonly int[] Passive={886141,886142,886143,886144,886145,886146,886149};
    FactoryData<CareerData> occupations;
    FactoryData<TraitData> traits;
    CareerData occupation;
    TraitData marker;
    bool hooks;
    PropertyInfo ready;
    bool Available(){
        if(!active||!hooks)return false;
        try{
            if(ready==null){
                foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){
                    ready=asm.GetType("RienPartner.Rien",false)?.GetProperty("InvestigatorAvailable",BindingFlags.Static|BindingFlags.Public);
                    if(ready!=null)break;
                }
            }
            return ready?.GetValue(null) is true;
        }catch(Exception){return false;}
    }
    static bool Has(RoleData d,int id)=>d?.Traits?.Exists(x=>x?.Id==id)==true;
    bool Linked(RoleData d)=>OurHero(d)&&d.Custom_ProfessionId==Career&&Has(d,886141)&&Has(d,886149)&&Available();
    void BindLink(){
        Bind("HallWorld","InitData",Hall);
        Bind("UICharGenPanel","GetEncounterTraits",post:Options);
        Bind("UICharGenPanel","_OnModelClick",post:ChangeModel);
        Bind("UICharGenPanel","CompleteCheck",Check);
        Bind("UICharGenPanel","CompleteCharacterCreationAsync",Check);
        if(!ModHooks.Register("HallWorld","AddLibraryRole",prefix:StoreCard,parameterTypeNames:new[]{"RoleLibraryData"},owner:Owner))
            throw new MissingMethodException("HallWorld","AddLibraryRole(RoleLibraryData)");
        if(!ModHooks.Register("RoleGrowthHelper","BuildRole",prefix:StoreCard,parameterTypeNames:new[]{"RoleLibraryData"},owner:Owner))
            throw new MissingMethodException("RoleGrowthHelper","BuildRole(RoleLibraryData)");
        Bind("UICharGenSkillElement","FreshElemens",RaiseLimit);
        Bind("GameNetRoleTrigger","EnterModule",post:Entry);
        Bind("GameWorld","Install",post:Resume);
        Bind("RoleData","FreshBattleSkill",post:Skills);
        hooks=true;
        Bind("UICharGenOccupationElement","Fresh",post:CareerRow);
        Bind("UICharGenTraitSwitchElement","Fresh",post:EncounterRow);
    }
    bool Hall(object self,object[] args,ref object result){RegisterOptions();return true;}
    void RegisterOptions(){
        if(!Available()||!Singleton<ResManager>.HasInstance)return;
        try{
            var source=Singleton<ResManager>.Instance.Data;
            var c=source?.CareerFactory?.Data;var t=source?.TraitFactory?.Data;
            if(c?.UGC==null||t?.UGC==null)return;
            if(occupation==null){
                occupation=new CareerData{Id=Career,CachePath=System.IO.Path.Combine(root,"career.886502"),
                    Name=new LocalizationCareerKeyData{InputText="神谕代行者"},
                    Des=new LocalizationCareerKeyData()};
                marker=new TraitData{Id=Encounter,Type=(ETraitType)1,IsCanCreateGet=false,IsCloseInherit=true,CanRepeate=false,CanCollect=false,
                    CachePath=System.IO.Path.Combine(root,"encounter.886503"),
                    Localization_Name=new LocalizationTraitKeyData{InputText="食指父辈"},
                    Localization_Des=new LocalizationTraitKeyData()};
            }
            if(c.GetAll().Any(o=>o!=null&&o.Id==Career&&!ReferenceEquals(o,occupation))||
               t.GetAll().Any(o=>o!=null&&o.Id==Encounter&&!ReferenceEquals(o,marker)))return;
            // 选项名称用于接待战识别，说明中的选项名与实际按钮保持一致。
            var lang=Singleton<LocalizationHandler>.HasInstance?Singleton<LocalizationHandler>.Instance:null;
            bool english=lang!=null&&(lang.CurrentLanguage=="English"||
                string.Equals(lang.CurrentLanguageCode,"en",StringComparison.OrdinalIgnoreCase));
            occupation.Des.InputText=english
                ?"During character creation, you can allocate up to 90 points to each investigation skill. Choose the Rien model and the “食指父辈” encounter to start with Rien’s combat traits and skills."
                :"建卡时，每项调查技能的分配上限为90。与「里恩」模型及专属遭遇「食指父辈」一同选择时，建卡后获得里恩的战斗特质与技能。";
            marker.Localization_Des.InputText=english
                ?"Rien’s exclusive encounter. Choose the Rien model and the “神谕代行者” career to start with Rien’s combat traits and skills. On entering a scenario, you receive Rien’s full kit and automatically equip the Caduceus and mask."
                :"里恩的专属遭遇。与「里恩」模型及「神谕代行者」职业一同选择时，建卡后获得里恩的战斗特质与技能。进入剧本时获得全套行装，自动装备双蛇杖与假面。";
            if(!c.UGC.Contains(occupation)){c.UGC.Insert(0,occupation);c.Invalidate();}
            if(!t.UGC.Contains(marker)){t.UGC.Add(marker);t.Invalidate();}
            occupations=c;traits=t;
        }catch(Exception e){Debug.LogWarning("[里恩模型] 联动配置未就绪 "+e.Message);}
    }
    bool IsChosen(UICharGenPanel p)=>!(p is null)&&p.CurCreationData?.RoleModelName==Model&&
        p.CurCreationData.Index==Choice&&marker!=null&&traits?.UGC?.Contains(marker)==true&&Available();
    void Options(object self,object[] args,ref object result){
        if(!(self is UICharGenPanel p)||!(result is List<TraitData> list)||marker==null)return;
        list.RemoveAll(t=>ReferenceEquals(t,marker));
        if(!IsChosen(p))return;
        string slot=args.Length>0?args[0] as string:null;
        if(p.Traits?.Exists(t=>t!=null&&t.Key!=slot&&t.TraitId==Encounter)!=true)list.Insert(0,marker);
    }
    // 只装饰建卡按钮。保留职业原名供接待战识别，复用的行由游戏 Fresh 写回原文。
    static void Highlight(Component row,UnityEngine.UI.Text label,string title){
        if(row==null||label==null)return;
        row.transform.SetAsFirstSibling();
        label.text=label.supportRichText?"<color=#D49C39>◆</color> <b>"+title+"</b>":"◆ "+title;
    }
    void CareerRow(object self,object[] args,ref object result){
        if(occupation!=null&&ReferenceEquals(args[0],occupation)&&self is UICharGenOccupationElement row)
            Highlight(row,row.Text_SelfName,"神谕代行者");
    }
    void EncounterRow(object self,object[] args,ref object result){
        if(marker!=null&&args[0] is int id&&id==Encounter&&self is UICharGenTraitSwitchElement row)
            Highlight(row,row.Text_Name,"食指父辈");
    }
    void Sanitize(UICharGenPanel p){
        if(p?.Traits==null||IsChosen(p)||marker==null)return;
        foreach(var entry in p.Traits){
            if(entry?.TraitId!=Encounter)continue;
            // 面板已装配时由游戏一并更新已选数量和右侧资料。未装配的模板只清值，保留槽位的 Key。
            if(p.TabElements?.Count>0&&p.Button_Empty!=null)p.SetTrait(entry.Key,0);
            else entry.TraitId=0;
        }
    }
    void ChangeModel(object self,object[] args,ref object result){
        if(self is UICharGenPanel p&&result is Task task&&marker!=null)result=Changed(task,p);
    }
    async Task Changed(Task task,UICharGenPanel p){await task;if(active&&p!=null)Sanitize(p);}
    bool Check(object self,object[] args,ref object result){if(self is UICharGenPanel p)Sanitize(p);return true;}
    bool RaiseLimit(object self,object[] args,ref object result){
        // Fresh 已设置原生上限和指向当前面板 SetSkill 的回调。切职业复用行时原生会重算。
        if(occupation!=null&&self is UICharGenSkillElement row&&row.MaxValue!=90&&
            row.ValueChange?.Target is UICharGenPanel panel&&panel.CurCareer?.Id==Career&&Available())
            row.MaxValue=90;
        return true;
    }
    bool Qualifies(RoleData d)=>OurHero(d)&&d.Custom_ProfessionId==Career&&Has(d,Encounter)&&Available();
    bool Eligible(RoleData d)=>Qualifies(d)||Linked(d);
    // 新卡在入库前写 BaseData，旧卡在游戏从底卡生成调查员之前补齐。仅修改本角色的记录。
    bool StoreCard(object self,object[] args,ref object result){
        if(args.Length>0&&args[0] is RoleLibraryData card){
            try{EnsureBase(card);}catch(Exception e){Debug.LogWarning("[里恩模型] 角色库特质补齐失败 "+e);}
        }
        return true;
    }
    static bool Complete(RoleData d)=>Passive.All(id=>d.Traits.Exists(t=>t?.Id==id&&t.IsInitGet))&&!Has(d,Encounter);
    void EnsureBase(RoleLibraryData card){
        var d=card?.BaseData;
        if(!Eligible(d)||Complete(d))return;
        if(Passive.Any(id=>TraitHelper.GetTraitConfig(id)==null)){
            Debug.LogWarning("[里恩模型] 等待接待战的七项特质就绪，保留建卡选择。");return;
        }
        // 与原生 BuildRole 的特质记录相同。此时还没有副本战斗单位，不能向场景发动态奖励。
        var additions=new List<MOD_Dynamic_Trait>();
        foreach(int id in Passive){
            if(Has(d,id))continue;
            additions.Add(new MOD_Dynamic_Trait{
                Id=id,SourceKey=GameHelper.GetGuid(),TargetRoleKey=d.Key??"",HallRoleData=d,
                RepeatCount=1,CurrentState=ETraitState.Wake,FutureState=ETraitState.Wake,IsInitGet=true
            });
        }
        d.Traits.AddRange(additions);
        foreach(var t in d.Traits)if(t!=null&&Array.IndexOf(Passive,t.Id)>=0)t.IsInitGet=true;
        d.Traits.RemoveAll(t=>t?.Id==Encounter);
        card.TraitStates?.Remove(Encounter);
        Debug.Log("[里恩模型] 角色库已登记里恩身份与永久特质，新增 "+additions.Count+" 项。");
    }
    void Skills(object self,object[] args,ref object result){
        if(self is RoleData d&&result is Task task&&Linked(d))result=FillSkills(task,d);
    }
    async Task FillSkills(Task prior,RoleData d){
        await prior;
        if(!Linked(d)||d.BattleSkills==null)return;
        for(int id=886121;id<=886133;id++)
            if(!d.BattleSkills.Exists(x=>x?.Id==id))await d.AddBattleSkill(id,false,new List<string>());
    }
    void Entry(object self,object[] args,ref object result){
        if(result is Task task&&args[0] is BattleRole actor&&Eligible(actor.Data))
            result=AfterEntry(task,actor);
    }
    void Resume(object self,object[] args,ref object result){
        if(result is Task task&&Available())result=AfterEntry(task,null);
    }
    async Task AfterEntry(Task prior,BattleRole actor){
        await prior;
        try{
            if(!Available()||CoreHelper.IsInNetworkWorld)return;
            if(actor!=null)await EnsureActor(actor);
            else foreach(var role in CoreHelper.GetAllTeamRoleList(containsHero:true).Distinct())await EnsureActor(role);
        }catch(Exception e){Debug.LogWarning("[里恩模型] 入本检查失败 "+e);}
    }
    async Task EnsureActor(BattleRole actor){
        var d=actor?.Data;
        if(!Eligible(d)||actor.IsDeath)return;
        if(!string.IsNullOrEmpty(d.RoleLibraryKey)){
            var card=CoreHelper.HallData?.HallLibrary?.LibraryRoles?.Find(c=>c?.Key==d.RoleLibraryKey);
            if(card!=null&&!ReferenceEquals(card.BaseData,d))EnsureBase(card);
        }
        if(!Complete(d)){
            if(Passive.Any(id=>TraitHelper.GetTraitConfig(id)==null))return;
            foreach(int id in Passive){
                if(!Has(d,id))await TraitHelper.AddTrait(d,id,false,false,false,true,true);
                var t=d.Traits.Find(v=>v?.Id==id);
                if(t==null)return;
                t.IsInitGet=true;
            }
            if(Has(d,Encounter))await TraitHelper.RemoveTrait(d,Encounter,false);
        }
        if(!Linked(d))return;
        if(d.BattleSkills?.Count>0)await FillSkills(Task.CompletedTask,d);
        await SupplyKit(actor,ready.DeclaringType);
    }
    // 只对已经完成身份联动的单机调查员执行。保留伙伴主武器的形态转换和失败回穿逻辑。
    static bool KitItem(MOD_Dynamic_Item item,int id){
        if(item==null)return false;
        int number=item.Config?.ItemId??0;
        if(number==0)number=item.Id;
        return number==id||id==886111&&(number==886119||number==886361||number==886362);
    }
    static async Task SupplyKit(BattleRole actor,Type partner){
        var d=actor.Data;
        if(string.IsNullOrEmpty(d.Key)||CoreHelper.World is HallWorldInstance)return;
        var inventory=CoreHelper.RoleItems;
        var info=CoreHelper.ModuleInfo;
        if(inventory==null){
            Debug.LogWarning("[里恩模型] 副本背包未就绪，待副本加载完成后重查。");return;
        }
        // 新建空背包有可能尚无记录。与原生 InitBagItems 一样按角色键注册，不能向临时列表写物品。
        if(!inventory.ContainsKey(d.Key))RoleData.AddItemRecord(d.Key);
        if(!inventory.TryGetValue(d.Key,out var items)||items?.BagItems==null||items.Weapons==null||items.Equips==null){
            Debug.LogWarning("[里恩模型] 未取得角色的实际背包，未记录装备发放。");return;
        }
        MOD_Dynamic_Item Find(int id)=>items.Weapons.Find(i=>KitItem(i,id))??items.Equips.Find(i=>KitItem(i,id))??
            items.BagItems.Find(i=>KitItem(i,id));
        var factory=Singleton<ResManager>.Instance.Data.ItemFactory;
        string prefix="rien.886501/"+(string.IsNullOrEmpty(d.RoleLibraryKey)?d.Key:d.RoleLibraryKey)+"/gear/";
        int added=0;
        async Task Grant(int id){
            // 额外六件按副本、角色、物品记账。已经转交或消耗的物品在读档时不复制。
            string key=prefix+id;
            if(id>886112&&info!=null&&info.TryGetPlayerRoleContentStorage(key,out _))return;
            if(Find(id)==null){
                // 工坊物品的动态 Id 可能来自 UniqueKey，按表内 ItemId 找原始模板。
                var template=factory.UGC?.Find(q=>q?.ItemId==id)??factory.Find(id);
                var item=template?.ItemId==id?factory.GetData(template):null;
                if(item==null){Debug.LogWarning("[里恩模型] 未找到行装模板 "+id);return;}
                await d.AddItem(item,showAddItemTip:false,triggerAutoEquip:false);
                var received=Find(id);
                if(received==null){Debug.LogWarning("[里恩模型] 行装未入包 "+id);return;}
                if(id==886118)await received.SetCharge(actor,1,false);
                added++;
            }
            if(id>886112)info?.SetPlayerRoleContentStorage(key,"1");
        }
        for(int id=886111;id<=886118;id++){
            try{await Grant(id);}
            catch(Exception e){Debug.LogWarning("[里恩模型] 行装发放失败 "+id+" "+e);}
        }
        bool MaskOn()=>items.Equips.Exists(i=>KitItem(i,886112));
        bool StaffOn()=>items.Weapons.Exists(i=>KitItem(i,886111));
        if(!MaskOn()||!StaffOn()){
            var equip=partner.GetMethod("EquipInvestigator",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,
                null,new[]{typeof(BattleRole)},null);
            if(equip?.Invoke(null,new object[]{actor}) is Task task)await task;
            else Debug.LogWarning("[里恩模型] 接待战缺少调查员穿戴方法。");
        }
        Debug.Log("[里恩模型] 调查员行装现有 "+Enumerable.Range(886111,8).Count(id=>Find(id)!=null)+
            "/8，新增 "+added+"，假面 "+MaskOn()+"，双蛇杖 "+StaffOn()+"。");
    }
    void RemoveOptions(){
        if(occupations!=null&&occupations.UGC.Remove(occupation))occupations.Invalidate();
        if(traits!=null&&traits.UGC.Remove(marker))traits.Invalidate();
        occupations=null;traits=null;occupation=null;marker=null;hooks=false;ready=null;
    }
}
