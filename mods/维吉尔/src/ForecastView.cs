using System.IO;
using Game.SkillData;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusCombat;
using Game;
using MOD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        // 只在生死局和独立试战的选招阶段读行动槽。悬停不注册按钮回调，也不改变箭头。
        internal static class ForecastView
        {
            static readonly List<RaycastResult> hits=new();
            static BattleFightContent owner;
            static float poll;
            static bool failed;
            static Board board;
            internal static void Clear(BattleFightContent f=null){
                if(f!=null&&!ReferenceEquals(owner,f))return;
                board?.Dispose();board=null;hits.Clear();owner=null;failed=false;poll=0;
            }
            static bool Selecting(BattleFightContent f){
                if(!Application.isFocused||f.CurrentPhase!=EFightPhase.ActionStage||f.BattlePerformPause||
                    f.CurrentResult!=EFightResult.None||CoreHelper.GameOptionIsBreak||
                    !PrefabSingleton<UIBattlePanel>.HasInstance)return false;
                var ui=PrefabSingleton<UIBattlePanel>.Instance;
                if(ui==null||!ui.IsOpen||ui.IsInNovelState||ui.IsInBattleEnhanceSelect||ui.IsBattleActionRunning||
                    ui.IsUsingItem||ui.Trans_BattleLog.gameObject.activeInHierarchy||
                    ui.ShowType is not (UIBattlePanel.EShowType.ActionShow or UIBattlePanel.EShowType.TargetSelect))return false;
                var top=PrefabSingleton<UIRoot>.HasInstance?PrefabSingleton<UIRoot>.Instance.CurrentPanel:null;
                return top==null||top==ui.gameObject;
            }
            static BattleActiveBehaviorData At(BattleRole role,Transform hit){
                if(!Alive(role))return null;
                int n=Count?.Invoke(role)??1;
                for(int i=0;i<n;i++){
                    var rect=SlotAnchor?.Invoke(role,i);
                    if(rect==null&&n==1)rect=role.Model?.Hud?.Button_SkillIcon?.transform as RectTransform;
                    if(rect==null||!hit.IsChildOf(rect))continue;
                    return n==1?role.CurrentBehaviourData:Slot?.Invoke(role,i);
                }
                return null;
            }
            static BattleActiveBehaviorData Hover(BattleFightContent f){
                var es=EventSystem.current;
                if(es==null)return null;
                try{
                    es.RaycastAll(new PointerEventData(es){position=Input.mousePosition},hits);
                    if(hits.Count==0||hits[0].gameObject==null)return null;
                    var hit=hits[0].gameObject.transform;
                    foreach(var x in f.CurWaveEnemies)if(At(x,hit) is {} e)return e;
                    foreach(var x in f.Allies)if(At(x,hit) is {} a)return a;
                    return null;
                }finally{hits.Clear();}
            }
            static ForecastCard Pair(BattleActiveBehaviorData us,BattleActiveBehaviorData enemy,bool testing){
                if(us?.BattleSkillData?.Config==null||!Alive(us.Self)||!us.Self.IsAlly)return null;
                ClashPower p;
                if(testing){
                    var raw=Mine(us.Self)&&R.Attack(us.BattleSkillData.Id)?
                        Strike.Preview(us,enemy.Self):ClashDamage.PreviewMelee(us);
                    if(raw==null)return null;
                    p=AdjustPower(us.Self,raw);
                }else p=Describe(us,enemy.Self)?.Power;
                var q=Describe(enemy,us.Self)?.Power;
                if(p==null||q==null)return null;
                string who=Assist(us.Self)?"维吉里乌斯":us.Self.Data.Name;
                return new ForecastCard((testing?"试接":"当前")+"  ·  "+who,p,q);
            }
            static bool Refresh(BattleFightContent f){
                var hover=Hover(f);
                if(hover?.BattleSkillData?.Config==null||hover.ActionFinish||hover.IsRunning||
                    hover.ActionType!=EBattleActionType.Attack||BattleClash.Consumed(hover))return false;
                var opponent=BattleClash.PreviewOpponent(hover);
                var enemy=hover.Self.IsAlly?opponent:hover;
                var us=hover.Self.IsAlly?hover:opponent;
                if(enemy!=null&&!IsEmperor(enemy.Self)&&!Spar(enemy.Self))return false;
                int id=enemy?.BattleSkillData?.Id??0;
                string status="";
                var pick=menu;
                ForecastCard pair=null;
                // 一次只展示鼠标所在槽的配对。选人时可接的敌槽显示试接，已锁槽仍显示实际双方。
                if(!hover.Self.IsAlly&&pick!=null&&pick.CanPickSlot&&pick.Active()&&
                    pick.Action!=us&&Array.IndexOf(pick.Pool,enemy.Self)>=0&&id!=K.Heart){
                    if(BattleClash.CanPreviewClaim(pick.Action,enemy)){
                        pair=Pair(pick.Action,enemy,true);
                        if(pair!=null)us=pick.Action;
                        else status="所选技能无法拼点";
                    }else status="无法接走此槽";
                }
                if(pair==null&&enemy!=null)pair=Pair(us,enemy,false);
                ClashPower solo=null;
                BattleRole target=null;
                if(pair==null){
                    target=BattleClash.MainTarget(hover);
                    if(target==null&&hover.Targets!=null)
                        foreach(var x in hover.Targets)if(Alive(x)&&x.IsAlly!=hover.Self.IsAlly){target=x;break;}
                    if(!Alive(target))return false;
                    if(id==K.Guard)solo=AdjustPower(enemy.Self,EmperorStrike.Describe(enemy,target).Power);
                    else solo=Describe(hover,target)?.Power;
                    if(solo==null)return false;
                    if(hover.Self.IsAlly){us=hover;enemy=null;id=0;}else us=null;
                    if(status.Length==0)status=id==K.Guard?"定向防御":id==K.Heart?"锁定葬礼":"单方攻击";
                }
                int aid=us?.BattleSkillData?.Id??0;
                int allyBonus=us==null||!R.Attack(aid)?-1:Strike.SkillBonus(us,enemy?.Self??target);
                int foeBonus=K.Get(id) is {} m&&m.Hits?EmperorStrike.SkillBonus(m,us?.Self??target):-1;
                board??=new Board();
                board.Show(hover,us?.BattleSkillData,enemy?.BattleSkillData,pair,aid,id,allyBonus,foeBonus,status,solo);
                return true;
            }
            static Vector3 pointer;
            internal static void Tick(){
                if(!CurrentGame.IsInBattle){if(owner!=null)Clear();return;}
                var f=CurrentGame.FightContent;
                if(owner!=null&&!ReferenceEquals(owner,f))Clear();
                if(failed)return;
                try{
                    if(!Live(f)||!Coins(f)){if(owner!=null)Clear();return;}
                    owner=f;
                    if(!Selecting(f)){board?.Hide();poll=0;return;}
                    var pos=Input.mousePosition;
                    if(Time.unscaledTime<poll&&pos==pointer)return;
                    pointer=pos;poll=Time.unscaledTime+.1f;
                    if(!BattleClash.Enabled(f)||!Refresh(f))board?.Hide();
                }catch(Exception ex){
                    Clear();owner=f;failed=true;
                    Debug.LogWarning("[VG945] 本场停止拼点预览，保留实际拼点。"+ex);
                }
            }

            sealed class Board
            {
                sealed class Cell {
                    internal RectTransform Rect;
                    internal Text Text;
                    internal Image Image;
                    internal bool HasBadge;
                }
                static Font font;
                readonly List<Cell> words=new(),images=new();
                readonly Dictionary<int,Task<Sprite>> statusIcons=new();
                readonly Sprite[] tiles=new Sprite[12];
                readonly Texture2D[] originals=new Texture2D[12];
                readonly GameObject root;
                readonly Texture2D atlas;
                int revision;
                BattleSkillData left,right;
                ForecastCard shown;
                BattleActiveBehaviorData hovered;
                ForecastPages first,second;
                ForecastTerms firstTerms,secondTerms;
                int firstPage,secondPage,leftTerm,rightTerm;
                float opened;
                Sprite firstIcon,secondIcon;
                ClashPower single;
                string message;
                int aBonus,bBonus;
                internal Board(){
                    if(font==null){
                        var fonts=MODToolConfig.Instance?.LocalizationFonts;
                        if(fonts!=null)foreach(var f in fonts)if(f!=null&&f.HasCharacter('拼')){font=f;break;}
                        if(font==null)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},40);
                    }
                    atlas=new Texture2D(2,2,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                    try{
                        string dir=Path.Combine(Plugin.Resources,"vfx","vergilius","field");
                        string path=Path.Combine(dir,"forecast.png");
                        if(!ImageConversion.LoadImage(atlas,File.ReadAllBytes(path),true)||atlas.width!=1024||atlas.height!=1024)
                            throw new InvalidDataException(path);
                        for(int i=0;i<tiles.Length;i++){
                            // Wiki 的硬币和攻击容量直接读取原 PNG，不经过染色或二次打图集。
                            string file=i switch{4=>"coin.png",5=>"coin-red.png",6=>"coin-sever.png",11=>"weight.png",_=>null};
                            if(file!=null){
                                var tex=originals[i]=new Texture2D(2,2,TextureFormat.RGBA32,false){
                                    filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                                if(!ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(dir,file)),true))throw new InvalidDataException(file);
                                tiles[i]=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                                continue;
                            }
                            var uv=new Rect(i%4*256,768-i/4*256,256,256);
                            tiles[i]=Sprite.Create(atlas,uv,new Vector2(.5f,.5f),100,0,SpriteMeshType.FullRect);
                        }
                        root=new GameObject("拼点预览",typeof(RectTransform),typeof(Canvas));
                        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=31900;
                        var scaler=root.AddComponent<CanvasScaler>();
                        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                        scaler.referenceResolution=new Vector2(1920,1080);
                        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
                    }catch{Dispose();throw;}
                }
                Cell NewCell(bool word){
                    var rect=new GameObject("VG945",typeof(RectTransform)).GetComponent<RectTransform>();
                    rect.SetParent(root.transform,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,1);
                    var c=new Cell{Rect=rect};
                    if(word){
                        var t=c.Text=rect.gameObject.AddComponent<Text>();
                        t.raycastTarget=false;t.font=font;t.fontStyle=FontStyle.Bold;t.alignment=TextAnchor.MiddleCenter;
                        t.supportRichText=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=12;
                        t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Truncate;
                        var shadow=rect.gameObject.AddComponent<Shadow>();
                        shadow.effectColor=new Color(0,0,0,.95f);shadow.effectDistance=new Vector2(1.5f,-1.5f);
                    }else{
                        c.Image=rect.gameObject.AddComponent<Image>();c.Image.raycastTarget=false;
                    }
                    return c;
                }
                async void Icon(BattleSkillData skill,Image image,int version,bool ally){
                    try{
                        Sprite icon=null;
                        await skill.GetIcon(sprite=>icon=sprite);
                        if(version!=revision||image==null||root==null||!root.activeSelf||icon==null)return;
                        if(ally)firstIcon=icon;else secondIcon=icon;
                        image.sprite=icon;image.enabled=true;
                    }catch(Exception ex){if(version==revision)Debug.LogWarning("[VG945] 技能图标 "+ex.Message);}
                }
                static async Task<Sprite> LoadStatus(int id){
                    if(!Singleton<ResManager>.HasInstance)return null;
                    var icon=Singleton<ResManager>.Instance.Data?.BuffFactory?.GetConfig(id)?.IconPathReference;
                    if(icon==null)return null;
                    Sprite result=null;
                    await icon.GetResLoad((Sprite sprite)=>result=sprite);
                    return result;
                }
                async void StatusIcon(int id,Image image,int version){
                    // 同一条说明可能多次提到流血，复用正在进行的读取。资源由游戏持有。
                    if(!statusIcons.TryGetValue(id,out var pending))statusIcons[id]=pending=LoadStatus(id);
                    Sprite sprite=null;
                    try{sprite=await pending;}
                    catch(Exception ex){if(version==revision)Debug.LogWarning("[VG945] 状态图标 "+id+" "+ex.Message);}
                    if(sprite==null){
                        if(statusIcons.TryGetValue(id,out var current)&&current==pending)statusIcons.Remove(id);
                        return;
                    }
                    if(version!=revision||image==null||root==null||!root.activeSelf)return;
                    image.sprite=sprite;image.enabled=true;
                }
                static bool Same(ClashPower p,ClashPower q)=>p==q||p!=null&&q!=null&&
                    p.Name==q.Name&&p.Base==q.Base&&p.Face==q.Face&&p.Heads==q.Heads&&p.Count==q.Count&&
                    p.Modifier==q.Modifier&&p.ZeroCoins==q.ZeroCoins&&p.Coin==q.Coin&&p.AntiRed==q.AntiRed;
                static ForecastPages Pages(BattleSkillData skill,int id){
                    if(skill==null)return null;
                    string normal=skill.NormalDesc?.GetValue();
                    if(string.IsNullOrWhiteSpace(normal))normal=skill.Config?.Description?.InputText??"";
                    string effect=skill.EffectDesc?.GetValue();
                    if(!string.IsNullOrWhiteSpace(effect)&&effect!=normal)normal+=(normal.Length==0?"":"\n")+effect;
                    return new ForecastPages(id,normal);
                }
                static (string,string) Explain(int id){
                    try{
                        var state=Singleton<ResManager>.Instance.Data?.BuffFactory?.GetConfig(id);
                        return (state?.Name?.GetValue()??state?.Name?.InputText,state?.Des?.GetValue()??state?.Des?.InputText);
                    }catch(Exception ex){
                        Debug.LogWarning("[VG945] 状态说明 "+id+" "+ex.Message);
                        return default;
                    }
                }
                internal void Show(BattleActiveBehaviorData hover,BattleSkillData a,BattleSkillData b,ForecastCard pair,int aid,int bid,
                    int ab,int bb,string status,ClashPower solo){
                    bool changed=!root.activeSelf||hovered!=hover||left!=a||right!=b;
                    if(changed){
                        hovered=hover;opened=Time.unscaledTime;
                        first=Pages(a,aid);second=Pages(b,bid);
                        firstTerms=a==null?null:new ForecastTerms(aid,first,a.Config?.BuffsLink,Explain);
                        secondTerms=b==null?null:new ForecastTerms(bid,second,b.Config?.BuffsLink,Explain);
                        firstIcon=secondIcon=null;
                    }
                    int page=(int)((Time.unscaledTime-opened)/ForecastPages.Seconds);
                    int la=page%(first?.Pages.Count??1),lb=page%(second?.Pages.Count??1);
                    int ta=page%(firstTerms?.Count??1),tb=page%(secondTerms?.Count??1);
                    if(!changed&&la==firstPage&&lb==secondPage&&ta==leftTerm&&tb==rightTerm&&message==status&&aBonus==ab&&bBonus==bb&&
                        shown?.Label==pair?.Label&&Same(shown?.Ally,pair?.Ally)&&Same(shown?.Enemy,pair?.Enemy)&&Same(single,solo))return;
                    firstPage=la;secondPage=lb;leftTerm=ta;rightTerm=tb;
                    shown=pair;left=a;right=b;message=status;aBonus=ab;bBonus=bb;single=solo;
                    var parts=ForecastPanel.Make(pair,aid,bid,ab,bb,status,solo).Parts;
                    if(first!=null)parts.AddRange(first.Render(-1,la));
                    if(second!=null)parts.AddRange(second.Render(1,lb));
                    if(firstTerms!=null)parts.AddRange(firstTerms.Render(-1,ta));
                    if(secondTerms!=null)parts.AddRange(secondTerms.Render(1,tb));
                    revision++;root.SetActive(true);
                    int nw=0,ni=0;
                    foreach(var p in parts){
                        bool word=p.Kind==ForecastPanel.Text||p.Kind==ForecastPanel.Body;
                        var cells=word?words:images;
                        int index=word?nw++:ni++;
                        if(index==cells.Count)cells.Add(NewCell(word));
                        var c=cells[index];
                        var t=c.Rect;t.gameObject.SetActive(true);t.SetAsLastSibling();
                        t.anchoredPosition=new Vector2(p.X,-p.Y);t.sizeDelta=new Vector2(Math.Abs(p.W),p.H);
                        t.localScale=new Vector3(p.W<0?-1:1,1,1);t.localRotation=Quaternion.Euler(0,0,-p.Angle);
                        var col=new Color32((byte)(p.Rgb>>16),(byte)(p.Rgb>>8),(byte)p.Rgb,(byte)p.Alpha);
                        if(word){
                            c.Text.alignment=p.Kind==ForecastPanel.Body?TextAnchor.MiddleLeft:TextAnchor.MiddleCenter;
                            c.Text.color=col;c.Text.fontSize=p.Font;c.Text.resizeTextMaxSize=p.Font;c.Text.text=p.Value;
                            // 标题和正文共用对象池。换槽时由框架清掉上一个技能的警告。
                            if(c.HasBadge||p.HeadingId!=0){
                                BusApi.SetSkillHeadingBadge(c.Text,p.HeadingId);
                                c.HasBadge=p.Warning>0;
                            }
                        }else{
                            bool icon=p.Kind==ForecastPanel.Left||p.Kind==ForecastPanel.Right||p.Kind==ForecastPanel.Buff;
                            c.Image.enabled=!icon;c.Image.color=col;c.Image.preserveAspect=icon;
                            c.Image.sprite=p.Kind>=0?tiles[p.Kind]:null;
                            if(p.Kind==ForecastPanel.Buff)StatusIcon(int.Parse(p.Value),c.Image,revision);
                            else if(icon){
                                bool ally=p.Kind==ForecastPanel.Left;
                                var cached=ally?firstIcon:secondIcon;
                                if(cached!=null){c.Image.sprite=cached;c.Image.enabled=true;}
                                else Icon(ally?a:b,c.Image,revision,ally);
                            }
                        }
                    }
                    while(nw<words.Count)words[nw++].Rect.gameObject.SetActive(false);
                    while(ni<images.Count)images[ni++].Rect.gameObject.SetActive(false);
                }
                internal void Hide(){if(root!=null&&root.activeSelf){revision++;root.SetActive(false);}}
                internal void Dispose(){
                    Hide();if(root!=null)UnityEngine.Object.Destroy(root);
                    statusIcons.Clear();
                    foreach(var s in tiles)if(s!=null)UnityEngine.Object.Destroy(s);
                    foreach(var tex in originals)if(tex!=null)UnityEngine.Object.Destroy(tex);
                    if(atlas!=null)UnityEngine.Object.Destroy(atlas);
                }
            }
        }
    }
}
