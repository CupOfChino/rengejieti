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
public sealed partial class ValennaInvestigator {
    static readonly int[] Passive={885141,885142,885143,885144,885145,885146,885147,885155,885156};
    FactoryData<CareerData> occupations;
    FactoryData<TraitData> traits;
    CareerData occupation;
    TraitData marker;
    bool hooks;
    PropertyInfo ready;
    bool clipsReady;
    // 伙伴的技能序列用 valenna_* 查动作。只复制这些帧的配置，不共享播放器改写的计时和 Sprite 缓存。
    void AddPartnerClips(){
        if(clipsReady||!Available())return;
        try{
            var source=MODHelper.GetTarRoleModel("valenna_test_model");
            if(source?.AnimationList==null)return;
            var clips=source.AnimationList.Where(c=>c?.Key?.StartsWith("valenna_",StringComparison.Ordinal)==true&&
                c.SpriteDatas?.Count>0&&!model.AnimationList.Exists(x=>x.Key==c.Key))
                .Select(c=>new SpriteAnimationData{
                    Key=c.Key,IsLoop=c.IsLoop,IntervalTime=c.IntervalTime,FixedAnimCount=c.FixedAnimCount,
                    SpriteDatas=c.SpriteDatas.Select(f=>new SpriteConfigData{
                        // 预知眼直接播放，不走 StrikeSequence 的攻击转向。只给本模型使用朝右的同一张 miss。
                        AnimSprite=c.Key=="valenna_prescience_dodge"&&f.AnimSprite?.Key=="valenna_pose_dodge"
                            ?Icon(Prefix+"evade",1018):f.AnimSprite,
                        ShowCount=f.ShowCount,ChildSprites=new List<ChildSpriteConfigData>()
                    }).ToList()
                }).ToList();
            model.AnimationList.AddRange(clips);
            clipsReady=clips.Count>0;
        }catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 伙伴动作未就绪 "+e.Message);}
    }
    bool Available(){
        if(!active||!hooks)return false;
        try{
            if(ready==null){
                foreach(var asm in AppDomain.CurrentDomain.GetAssemblies()){
                    ready=asm.GetType("ValennaBattle.ValennaPlugin",false)?.GetProperty("InvestigatorAvailable",BindingFlags.Static|BindingFlags.Public);
                    if(ready!=null)break;
                }
            }
            return ready?.GetValue(null) is true;
        }catch(Exception){return false;}
    }
    static bool Has(RoleData d,int id)=>d?.Traits?.Exists(x=>x?.Id==id)==true;
    bool Linked(RoleData d)=>OurHero(d)&&d.Custom_ProfessionId==Career&&d.Traits?.Exists(t=>t?.Id==885141&&t.IsInitGet)==true&&d.Traits.Exists(t=>t?.Id==885156&&t.IsInitGet)&&Available();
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
                occupation=new CareerData{Id=Career,CachePath=System.IO.Path.Combine(root,"career.886512"),
                    Name=new LocalizationCareerKeyData{InputText="拇指父辈"},
                    Des=new LocalizationCareerKeyData()};
                marker=new TraitData{Id=Encounter,Type=(ETraitType)1,IsCanCreateGet=false,IsCloseInherit=true,CanRepeate=false,CanCollect=false,
                    CachePath=System.IO.Path.Combine(root,"encounter.886513"),
                    Localization_Name=new LocalizationTraitKeyData{InputText="拇指父辈"},
                    Localization_Des=new LocalizationTraitKeyData()};
            }
            if(c.GetAll().Any(o=>o!=null&&o.Id==Career&&!ReferenceEquals(o,occupation))||
               t.GetAll().Any(o=>o!=null&&o.Id==Encounter&&!ReferenceEquals(o,marker)))return;
            // 选项名称用于接待战识别，说明中的选项名与实际按钮保持一致。
            var lang=Singleton<LocalizationHandler>.HasInstance?Singleton<LocalizationHandler>.Instance:null;
            bool english=lang!=null&&(lang.CurrentLanguage=="English"||
                string.Equals(lang.CurrentLanguageCode,"en",StringComparison.OrdinalIgnoreCase));
            occupation.Des.InputText=english
                ?"During character creation, you can allocate up to 90 points to each investigation skill. Choose the Valencina model and the “拇指父辈” encounter to start with Valencina’s combat traits and skills."
                :"建卡时，每项调查技能的分配上限为90。与「瓦伦希娜」模型及专属遭遇「拇指父辈」一同选择时，建卡后获得瓦伦希娜的战斗特质与技能。";
            marker.Localization_Des.InputText=english
                ?"Valencina’s exclusive encounter. Choose the Valencina model and the “拇指父辈” career to start with Valencina’s combat traits and skills. On entering a scenario, you receive Valencina’s full kit and automatically equip both weapons, the hat and the precognitive eye."
                :"瓦伦希娜的专属遭遇。与「瓦伦希娜」模型及「拇指父辈」职业一同选择时，建卡后获得瓦伦希娜的战斗特质与技能。进入剧本时获得全套行装，自动装备双武器、帽子与预知眼。";
            if(!c.UGC.Contains(occupation)){c.UGC.Insert(0,occupation);c.Invalidate();}
            if(!t.UGC.Contains(marker)){t.UGC.Add(marker);t.Invalidate();}
            occupations=c;traits=t;
        }catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 联动配置未就绪 "+e.Message);}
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
            Highlight(row,row.Text_SelfName,"拇指父辈");
    }
    void EncounterRow(object self,object[] args,ref object result){
        if(marker!=null&&args[0] is int id&&id==Encounter&&self is UICharGenTraitSwitchElement row)
            Highlight(row,row.Text_Name,"拇指父辈");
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
            try{EnsureBase(card);}catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 角色库特质补齐失败 "+e);}
        }
        return true;
    }
    static bool Complete(RoleData d)=>Passive.All(id=>d.Traits.Exists(t=>t?.Id==id&&t.IsInitGet))&&!Has(d,Encounter);
    void EnsureBase(RoleLibraryData card){
        var d=card?.BaseData;
        if(!Eligible(d)||Complete(d))return;
        if(Passive.Any(id=>TraitHelper.GetTraitConfig(id)==null)){
            Debug.LogWarning("[瓦伦希娜模型] 等待接待战的九项特质就绪，保留建卡选择。");return;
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
        Debug.Log("[瓦伦希娜模型] 角色库已登记瓦伦希娜身份与永久特质，新增 "+additions.Count+" 项。");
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
            if(actor!=null)await EnsureActor(actor,true);
            else foreach(var role in CoreHelper.GetAllTeamRoleList(containsHero:true).Distinct())await EnsureActor(role,false);
        }catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 入本检查失败 "+e);}
    }
    async Task EnsureActor(BattleRole actor,bool entering){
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
        // 由接待战维护装备、物资与技能。等待原生入本后再补领，读档不重发开局奖励。
        var supply=ready.DeclaringType.GetMethod("PrepareInvestigator",BindingFlags.Static|BindingFlags.Public);
        if(supply?.Invoke(null,new object[]{actor,entering}) is Task task)await task;
    }
    void RemoveOptions(){
        if(occupations!=null&&occupations.UGC.Remove(occupation))occupations.Invalidate();
        if(traits!=null&&traits.UGC.Remove(marker))traits.Invalidate();
        occupations=null;traits=null;occupation=null;marker=null;hooks=false;ready=null;
    }
}
