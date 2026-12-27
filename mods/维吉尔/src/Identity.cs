using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;
using UnityEngine;
using R=Vergil945.Rules;

namespace Vergil945 {
internal sealed partial class Investigator {
    const int Career=886532, Encounter=886533;
    static readonly int[] Passive={R.GuideTrait,R.Gaze,887414,887422,887416,887417,887418};
    FactoryData<CareerData> occupations;
    FactoryData<TraitData> traits;
    CareerData occupation;
    TraitData marker;
    void BindIdentity(){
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
        Bind("UICharGenOccupationElement","Fresh",post:CareerRow);
        Bind("UICharGenTraitSwitchElement","Fresh",post:EncounterRow);
    }
    bool Hall(object self,object[] args,ref object result){RegisterOptions();return true;}
    void RegisterOptions(){
        if(!active||!Singleton<ResManager>.HasInstance)return;
        try{
            var source=Singleton<ResManager>.Instance.Data;
            var c=source?.CareerFactory?.Data;var t=source?.TraitFactory?.Data;
            if(c?.UGC==null||t?.UGC==null)return;
            if(occupation==null){
                occupation=new CareerData{Id=Career,CachePath=System.IO.Path.Combine(root,"career.886532"),
                    Name=new LocalizationCareerKeyData{InputText="收尾人"},
                    Des=new LocalizationCareerKeyData{TarKey="vg945.Career.886532.Des",InputText="建卡时所有调查技能的分配上限为90。与「维吉里乌斯」模型及专属遭遇「猩红视线」一同选择时，建卡后获得维吉里乌斯的战斗特质与技能。"}};
                marker=new TraitData{Id=Encounter,Type=(ETraitType)1,IsCanCreateGet=false,IsCloseInherit=true,CanRepeate=false,CanCollect=false,
                    CachePath=System.IO.Path.Combine(root,"encounter.886533"),
                    Localization_Name=new LocalizationTraitKeyData{InputText="猩红视线"},
                    Localization_Des=new LocalizationTraitKeyData{TarKey="vg945.Encounter.886533.Des",InputText="维吉里乌斯的专属遭遇。与「维吉里乌斯」模型及「收尾人」职业一同选择时，建卡后获得维吉里乌斯的特质与技能，进入剧本时自动装备超高温罗马短剑。"}};
            }
            if(c.GetAll().Any(o=>o!=null&&o.Id==Career&&!ReferenceEquals(o,occupation))||
               t.GetAll().Any(o=>o!=null&&o.Id==Encounter&&!ReferenceEquals(o,marker)))return;
            if(!c.UGC.Contains(occupation)){c.UGC.Insert(0,occupation);c.Invalidate();}
            if(!t.UGC.Contains(marker)){t.UGC.Add(marker);t.Invalidate();}
            occupations=c;traits=t;
        }catch(Exception e){Debug.LogWarning("[维吉里乌斯模型] 联动配置未就绪 "+e.Message);}
    }
    bool IsChosen(UICharGenPanel p)=>!(p is null)&&p.CurCreationData?.RoleModelName==Model&&
        p.CurCreationData.Index==Choice&&marker!=null&&traits?.UGC?.Contains(marker)==true&&active;
    void Options(object self,object[] args,ref object result){
        if(!(self is UICharGenPanel p)||!(result is List<TraitData> list)||marker==null)return;
        list.RemoveAll(t=>ReferenceEquals(t,marker));
        if(!IsChosen(p))return;
        string slot=args.Length>0?args[0] as string:null;
        if(p.Traits?.Exists(t=>t!=null&&t.Key!=slot&&t.TraitId==Encounter)!=true)list.Insert(0,marker);
    }
    // 只装饰建卡按钮。复用的行由游戏 Fresh 写回原文。
    static void Highlight(Component row,UnityEngine.UI.Text label,string title){
        if(row==null||label==null)return;
        row.transform.SetAsFirstSibling();
        label.text=label.supportRichText?"<color=#D49C39>◆</color> <b>"+title+"</b>":"◆ "+title;
    }
    void CareerRow(object self,object[] args,ref object result){
        if(occupation!=null&&ReferenceEquals(args[0],occupation)&&self is UICharGenOccupationElement row)
            Highlight(row,row.Text_SelfName,"收尾人");
    }
    void EncounterRow(object self,object[] args,ref object result){
        if(marker!=null&&args[0] is int id&&id==Encounter&&self is UICharGenTraitSwitchElement row)
            Highlight(row,row.Text_Name,"猩红视线");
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
            row.ValueChange?.Target is UICharGenPanel panel&&panel.CurCareer?.Id==Career&&active)
            row.MaxValue=90;
        return true;
    }
    static bool Has(RoleData d,int id)=>d?.Traits?.Exists(t=>t?.Id==id)==true;
    static bool Chosen(RoleData d)=>OurHero(d)&&d.Custom_ProfessionId==Career;
    static bool Qualifies(RoleData d)=>Chosen(d)&&Has(d,Encounter);
    // 建卡标记已由正式特质替代。仅认建卡自带的正式特质，不认临时借来的视线。
    internal static bool Linked(RoleData d)=>Chosen(d)&&
        d.Traits?.Exists(t=>t?.Id==R.Gaze&&t.IsInitGet)==true&&
        d.Traits.Exists(t=>t?.Id==R.GuideTrait&&t.IsInitGet);
    internal static bool Eligible(RoleData d)=>Qualifies(d)||Linked(d);
    static bool Complete(RoleData d)=>!Has(d,Encounter)&&Passive.All(id=>d.Traits.Exists(t=>t?.Id==id&&t.IsInitGet));
    static bool Ready()=>Passive.All(id=>TraitHelper.GetTraitConfig(id)!=null);

    bool StoreCard(object self,object[] args,ref object result){
        if(active&&args.Length>0&&args[0] is RoleLibraryData card){
            try{EnsureBase(card);}catch(Exception e){Debug.LogWarning("[维吉尔] 建卡特质补齐失败 "+e);}
        }
        return true;
    }
    static void EnsureBase(RoleLibraryData card){
        var d=card?.BaseData;
        if(!Eligible(d)||Complete(d)||!Ready())return;
        var added=new List<MOD_Dynamic_Trait>();
        foreach(int id in Passive){
            if(Has(d,id))continue;
            added.Add(new MOD_Dynamic_Trait{
                Id=id,SourceKey=GameHelper.GetGuid(),TargetRoleKey=d.Key??"",HallRoleData=d,
                RepeatCount=1,CurrentState=ETraitState.Wake,FutureState=ETraitState.Wake,IsInitGet=true
            });
        }
        d.Traits.AddRange(added);
        foreach(var t in d.Traits)if(t!=null&&Array.IndexOf(Passive,t.Id)>=0)t.IsInitGet=true;
        d.Traits.RemoveAll(t=>t?.Id==Encounter);
        card.TraitStates?.Remove(Encounter);
    }

    internal static async Task RestoreIdentity(RoleData d){
        if(!Eligible(d))return;
        if(!string.IsNullOrEmpty(d.RoleLibraryKey)){
            var card=CoreHelper.HallData?.HallLibrary?.LibraryRoles?.Find(c=>c?.Key==d.RoleLibraryKey);
            if(card!=null&&!ReferenceEquals(card.BaseData,d))EnsureBase(card);
        }
        if(Complete(d)||!Ready())return;
        foreach(int id in Passive){
            if(!Has(d,id))await TraitHelper.AddTrait(d,id,false,false,false,true,true);
            var trait=d.Traits.Find(t=>t?.Id==id);
            if(trait==null)return;
            trait.IsInitGet=true;
        }
        if(Has(d,Encounter))await TraitHelper.RemoveTrait(d,Encounter,false);
    }
    void RemoveOptions(){
        if(occupations!=null&&occupations.UGC.Remove(occupation))occupations.Invalidate();
        if(traits!=null&&traits.UGC.Remove(marker))traits.Invalidate();
        occupations=null;traits=null;occupation=null;marker=null;
    }
}
}
