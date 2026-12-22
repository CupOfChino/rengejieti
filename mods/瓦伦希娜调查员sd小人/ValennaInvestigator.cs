using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using ProjectX.Modding;
using UnityEngine;
using Obj=UnityEngine.Object;

// 模型独立运行，配套接待战就绪时再开放建卡联动。
public sealed partial class ValennaInvestigator : IProjectXMod {
    const string Owner="cupofchino.ValennaInvestigator", Model="valenna_investigator_v1", Prefix="va_inv_886511_", Face=Prefix+"portrait";
    const int Choice=886511, Career=886512, Encounter=886513;
    string root;
    RoleModelData model;
    CharacterCreationData choice;
    FactoryData<CharacterCreationData> menu;
    bool active;
    readonly Dictionary<string,(string file,int x,int y)> files=new Dictionary<string,(string,int,int)>(StringComparer.Ordinal);
    readonly Dictionary<string,Sprite> cache=new Dictionary<string,Sprite>(StringComparer.Ordinal);
    public void OnLoad(){RuntimeModLoader.OnModsLoaded+=Start;}
    static void Bind(string type,string method,ModPrefixHandler pre=null,ModPostfixHandler post=null){
        if(!ModHooks.Register(type,method,prefix:pre,postfix:post,owner:Owner))
            throw new MissingMethodException(type,method);
    }
    void Start(){
        RuntimeModLoader.OnModsLoaded-=Start;
        try{
            string p=RuntimeModLoader.LoadedMods.First(i=>ReferenceEquals(i.Instance,this)).SourcePath;
            var dir=Directory.Exists(p)?new DirectoryInfo(p):new FileInfo(p).Directory;
            if(dir.Name.Equals("plugins",StringComparison.OrdinalIgnoreCase))dir=dir.Parent;
            root=dir.FullName;
            ReadFrames();
            Bind("MODHelper","GetTarRoleModel",Sync);
            Bind("MODHelper","GetTarRoleModelAsync",Async);
            Bind("ResourceReferenceRuntimeBridge","GetRes",Image);
            Bind("ResourceLibraryHelper","HasRes",HasPortrait);
            Bind("UICharGenPanel","OpenInternalAsync",Menu);
            Bind("UICreateCharacterPanel","_InitInformationPage",Menu);
            Bind("RoleModel","PlayModelAnim",React);
            Bind("RoleModel","PlayAnimation",Attack);
            Bind("RoleModel","PlayMove",BeginStep);
            Bind("RoleModel","PlayIdle",EndStep);
            active=true;
            Debug.Log("[瓦伦希娜模型] 建卡入口已加载，动作 "+model.AnimationList.Count+" 组。");
        }catch(Exception e){OnUnload();Debug.LogError("[瓦伦希娜模型] 加载失败 "+e);return;}
        try{BindLink();}
        catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 联动入口不可用 "+e);}
    }
    static TextureResourceReference Icon(string id,int type)=>new TextureResourceReference{ReferenceType=(ETextureReferenceType)type,Key=id};
    void ReadFrames(){
        model=new RoleModelData{ModelName=Model,Speaker="",DefaultName="idle",IsAwakePlay=true,IsShowPre=true,
          PreAnimName="idle",AnimSpeed=1,ModelScale=Vector3.one,ShadowSize=Vector2.one,
          BackPos=new Vector2(-.24f,.36f),FrontPos=new Vector2(.24f,.36f),CenterPos=new Vector2(0,.41f),
          HeadPos=new Vector2(0,.81f),ModelBoxColiderSize=new Vector2(.52f,.82f),ModelBoxColiderCenter=new Vector2(0,.41f)};
        var face=Path.Combine(root,"frames","portrait.png");
        if(!File.Exists(face))throw new FileNotFoundException(face);
        files.Add(Face,(face,0,0));
        for(int i=0;i<5;i++) model.HeadIcons.Add(new HeadIconData{Type=(HeadIconData.EExpression)i,MatchParames=new List<string>(),IconResference=Icon(Face,1001)});
        foreach(string line in File.ReadAllLines(Path.Combine(root,"animation.bytes"))){
            if(string.IsNullOrWhiteSpace(line))continue;
            var a=line.Split('|');
            // 正式版 Play 会将 SpriteDatas 的 IntervalTime 重置为 0.1 秒。把 120 Hz 时值（24 帧跑步、30 帧行走）换成对应的 ShowCount。
            var clip=new SpriteAnimationData{Key=a[0],IsLoop=a[1]=="1",IntervalTime=.1f,FixedAnimCount=1,SpriteDatas=new List<SpriteConfigData>()};
            for(int i=2;i<a.Length;i++){
                var f=a[i].Split(',');string key=Prefix+f[0];
                if(f.Length!=4||Path.GetFileName(f[0])!=f[0])throw new InvalidDataException(line);
                var rec=(Path.Combine(root,"frames",f[0]+".png"),int.Parse(f[1]),int.Parse(f[2]));
                if(!File.Exists(rec.Item1))throw new FileNotFoundException(rec.Item1);
                files[key]=rec;
                clip.SpriteDatas.Add(new SpriteConfigData{AnimSprite=Icon(key,1018),ShowCount=int.Parse(f[3])/12f,ChildSprites=new List<ChildSpriteConfigData>()});
            }
            model.AnimationList.Add(clip);
        }
        choice=new CharacterCreationData{Index=Choice,Name="瓦伦希娜",RoleModelName=Model,CachePath=face,
          RoleModelReference=new PrefabResoureReference{ReferenceType=(EPrefabReferenceType)10002},HeadIconReferenece=Icon(Face,1001)};
    }
    bool Sync(object _,object[] a,ref object result){
        if(!active||!string.Equals(a[0] as string,Model,StringComparison.OrdinalIgnoreCase))return true;
        AddPartnerClips();
        result=model;return false;
    }
    bool Async(object self,object[] a,ref object result){
        if(Sync(self,a,ref result))return true;result=Task.FromResult(model);return false;
    }
    // 角色库先查已发布资源，未命中就隐藏 Image_Icon，不会进入下面的动态加载。
    bool HasPortrait(object _,object[] a,ref object result){
        if(!active||a.Length!=1||!(a[0] is TextureResourceReference icon)||
           (int)icon.ReferenceType!=1001||icon.Key!=Face||!files.ContainsKey(Face))return true;
        result=true;
        return false;
    }
    bool Image(object _,object[] a,ref object result){
        if(!active||a.Length<5||!(a[0] is EResourceType kind)||kind!=EResourceType.Texture||!(a[1] is int t)||
           !(a[2] is string key)||t!=(key==Face?1001:1018)||!files.TryGetValue(key,out var data))return true;
        Texture2D texture=null;
        try{
            if(!cache.TryGetValue(key,out var sprite)||sprite==null){
                texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(texture,File.ReadAllBytes(data.file),true))throw new InvalidDataException(key);
                texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;texture.name=key;
                var pivot=t==1001?new Vector2(.5f,.5f):new Vector2((float)data.x/texture.width,1f-(float)data.y/texture.height);
                sprite=Sprite.Create(texture,new Rect(0,0,texture.width,texture.height),pivot,t==1001?100f:550f,0,SpriteMeshType.FullRect);
                sprite.name=key;cache[key]=sprite;
            }
            result=Task.FromResult<object>(a[4] is true?(object)sprite.texture:sprite);return false;
        }catch(Exception e){if(texture!=null)Obj.Destroy(texture);Debug.LogWarning("[瓦伦希娜模型] 帧加载失败 "+e);return true;}
    }
    bool Menu(object self,object[] a,ref object result){
        if(!active||!Singleton<ResManager>.HasInstance)return true;
        var data=Singleton<ResManager>.Instance.Data?.CreationFactory?.Data;
        if(data?.UGC==null)return true;
        if(!data.GetAll().Any(x=>x!=null&&(x.Index==Choice||x.RoleModelName==Model||x.RoleModelReference?.Key==Model))){
            data.UGC.Add(choice);data.Invalidate();menu=data;
        }
        RegisterOptions();
        return true;
    }
    static bool OurHero(RoleData d)=>d is HeroRoleData && !(d is PartnerRoleData) &&
        (d.Custom_RoleModelName==Model||(string.IsNullOrEmpty(d.Custom_RoleModelName)&&d.Custom_ModelReference?.Key==Model));
    // 原生 OnAttack 共用 attack。按本次检定的武器判断，不根据背包或另一只手推断。
    static bool Melee(BattleActiveBehaviorData action){
        if(action?.ActionType!=EBattleActionType.Attack)return false;
        var skill=action.BattleSkillData;
        if(skill==null)return false;
        if(skill.IsUnarmedSkill)return true;
        var weapon=action.CurDiceCheckWeapon;
        if(weapon==null||weapon.Id==0)weapon=skill.CurrentWeapon;
        var config=weapon?.Config?.Weapon;
        if(config==null||config.WeaponTypes?.Contains(EWeaponType.Gun)==true)return false;
        return config.AttackType==EAttackType.Melee||
            config.AttackType==EAttackType.Both&&skill.GetSelfDiceCheckElement()?.Skill==EExploreSkill.Combat;
    }
    bool Attack(object self,object[] args,ref object result){
        if(!active||!(args[0] is RoleAnimationPlayRequest req)||
           (req.AnimationName!="attack"&&req.AnimationName!="brawl")||
           !(self is RoleModel m)||m==null||!OurHero(m.Role?.Data))return true;
        if(!Linked(m.Role.Data)&&(req.AnimationName=="brawl"||Melee(m.Role.CurrentBehaviourData)))return true;
        // 与模型没有该动作时一样返回，只跳过通用刀姿，射击和伙伴专属技能由各自入口播放。
        result=RoleAnimationPlayResult.Failed;
        return false;
    }
    sealed class Stamp{ public int Number; }
    readonly ConditionalWeakTable<RoleModel,Stamp> stamps=new ConditionalWeakTable<RoleModel,Stamp>();
    static bool CanMove(RoleModel m)=>m!=null&&OurHero(m.Role?.Data)&&!m.Role.IsDeath&&m.SpriteAnim!=null&&m.SpriteAnim.isActiveAndEnabled;
    bool BeginStep(object self,object[] a,ref object result){
        if(!active||!(self is RoleModel m)||!(a[0] is RoleMoveStateData state)||!CanMove(m))return true;
        string next=(int)state.MoveType==1?"walk":(int)state.MoveType==2?"run":null;
        if(next==null||!string.IsNullOrEmpty(state.Anim)&&state.Anim!=next)return true;
        var now=m.SpriteAnim.CurrentPlayAnimKey;
        if(now==next+"_start")return false;
        if(now!="idle"&&now!="walk_end"&&now!="run_end")return true;
        return Transition(m,next+"_start",next,a);
    }
    bool EndStep(object self,object[] a,ref object result){
        if(!active||a[0] is true||!(self is RoleModel m)||!CanMove(m))return true;
        var now=m.SpriteAnim.CurrentPlayAnimKey;
        if(now=="walk_end"||now=="run_end")return false;
        if(now=="walk_start")now="walk";
        if(now=="run_start")now="run";
        return now!="walk"&&now!="run"||Transition(m,now+"_end","idle",a);
    }
    bool Transition(RoleModel m,string part,string next,object[] a){
        if(!m.SpriteAnim.CheckExitAnim(part))return true;
        var stamp=stamps.GetValue(m,_=>new Stamp());
        int ticket=++stamp.Number;
        float seconds=m.PlaySpriteAnim(part,1f,a[1] is true,a[2] is true);
        if(seconds<=0)return true;
        _=FinishStep(m,stamp,ticket,part,next,seconds,a[1] is true,a[2] is true);
        return false;
    }
    async Task FinishStep(RoleModel m,Stamp stamp,int n,string part,string next,float seconds,bool send,bool player){
        try{
            await new WaitForSeconds(seconds);
            if(active&&stamp.Number==n&&CanMove(m)&&m.SpriteAnim.CurrentPlayAnimKey==part)
                m.PlaySpriteAnim(next,1f,send,player);
        }catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 步态衔接失败 "+e.Message);}
    }
    bool React(object self,object[] args,ref object result){
        string key=args[0] as string;
        if(!active||(key!="Hit"&&key!="Dodge")||!(self is RoleModel m)||m==null||!OurHero(m.Role?.Data))return true;
        var anim=m.SpriteAnim;
        if(anim==null||!anim.isActiveAndEnabled||m.Role.IsDeath)return true;
        key=key=="Hit"?"gethit":"dodge";
        if(!anim.CheckExitAnim(key))return true;
        var stamp=stamps.GetValue(m,_=>new Stamp());
        int ticket=++stamp.Number;
        m.PlaySpriteAnim(key,1f);
        _=Reset(m,stamp,ticket,key);return false;
    }
    async Task Reset(RoleModel m,Stamp stamp,int n,string key){
        try{
            await new WaitForSeconds(.233f);
            if(active&&stamp.Number==n&&m!=null&&m.Role!=null&&!m.Role.IsDeath&&m.SpriteAnim!=null&&m.SpriteAnim.CurrentPlayAnimKey==key)
                m.PlayIdle(isFight:true);
        }catch(Exception e){Debug.LogWarning("[瓦伦希娜模型] 回待机失败 "+e.Message);}
    }
    public void OnUnload(){
        RuntimeModLoader.OnModsLoaded-=Start;active=false;
        ModHooks.UnregisterOwner(Owner);
        RemoveOptions();clipsReady=false;
        if(menu!=null&&menu.UGC.Remove(choice))menu.Invalidate();
        menu=null;
        foreach(var s in cache.Values)if(s!=null){Obj.Destroy(s.texture);Obj.Destroy(s);}
        files.Clear();cache.Clear();model=null;choice=null;
    }
}
