#Requires -Version 7.2
# 单独的 pwsh 进程运行。只模拟场景树、字体测量和已注册的特质，不运行游戏或第三方插件。
param([string]$Items, [string]$LegacyDll, [string]$CecilPath)
$ErrorActionPreference='Stop'
$src="$PSScriptRoot/../src"
function Get-PageCode([string]$file,[string]$first,[string]$end=''){
    $s=[IO.File]::ReadAllText("$src/$file.cs")
    $i=$s.IndexOf($first,[StringComparison]::Ordinal)
    if($i -lt 0){throw "缺少 $file $first"}
    if(!$end){return $s.Substring($i)}
    $n=$s.IndexOf($end,$i,[StringComparison]::Ordinal)
    if($n -le $i){throw "缺少 $file $end"}
    $s.Substring($i,$n-$i)
}
$mocks=@'
#define DEP_CURRENT
#pragma warning disable 0649,0414
using System.Collections.Generic;
using System.Linq;
using BusCombat;
using System.Threading.Tasks;
'@
$tests=@'
namespace Game {}
namespace MOD {}
namespace HarmonyLib { class HarmonyPatch:Attribute { public HarmonyPatch(Type t,string m){} } }
namespace BepInEx.Bootstrap {
    class Plugin {public object Instance=>this;}
    static class Chainloader {public static Dictionary<string,Plugin> PluginInfos=new();}
}
namespace UnityEngine {
    class Component {
        public GameObject gameObject;
        public Transform transform=>gameObject.transform;
        public T GetComponent<T>() where T:class=>gameObject.GetComponent<T>();
        public T GetComponentInParent<T>() where T:class=>GetComponent<T>()??transform.parent?.GetComponentInParent<T>();
        public T[] GetComponentsInChildren<T>(bool inactive)=>gameObject.list.OfType<T>()
            .Concat(transform.children.Where(c=>inactive||c.gameObject.activeSelf).SelectMany(c=>c.GetComponentsInChildren<T>(inactive))).ToArray();
    }
    class MonoBehaviour:Component {public bool enabled=true;}
    class GameObject {
        public readonly List<Component> list=new();public RectTransform transform;public bool activeSelf=true;public string name;
        public GameObject(string n,params Type[] types){name=n;transform=AddComponent<RectTransform>();
            foreach(var t in types)if(t!=typeof(RectTransform))Add((Component)Activator.CreateInstance(t));}
        void Add(Component c){list.Add(c);c.gameObject=this;}
        public T AddComponent<T>()where T:Component,new(){var c=new T();Add(c);return c;}
        public T GetComponent<T>()where T:class=>list.OfType<T>().FirstOrDefault();
        public void SetActive(bool state)=>activeSelf=state;
    }
    class Transform:Component {
        public List<Transform> children=new();public Transform parent;
        public void SetParent(Transform p,bool world){parent?.children.Remove(this);parent=p;p.children.Add(this);}
        public Transform Find(string n)=>children.Find(c=>c.gameObject.name==n);
    }
    class RectTransform:Transform {
        public Rect rect=new(0,0,101,29);public Vector2 anchorMin,anchorMax,offsetMin,offsetMax,sizeDelta,pivot,anchoredPosition;
        public void SetAsFirstSibling(){} public void SetAsLastSibling(){}
    }
    struct Rect {public float height,width;public Rect(float x,float y,float w,float h){width=w;height=h;}}
    record struct Vector2(float x,float y){public static Vector2 one=>new(1,1);public static Vector2 up=>new(0,1);public static Vector2 zero=>default;}
    record struct Color(float r,float g,float b,float a){public static Color clear=>default;}
    record struct Color32(byte r,byte g,byte b,byte a){public static implicit operator Color(Color32 c)=>new(c.r,c.g,c.b,c.a);}
    class Texture {public TextureWrapMode wrapMode;public float width=24,height=8;}
    enum TextureWrapMode {Repeat}
    class Sprite {public Texture texture=new();public Rect rect=new(0,0,12,12);public string key;}
    class CanvasRenderer:Component {public void SetAlpha(float v){}}
    class RectOffset {public int left,right,top,bottom;public RectOffset(int l,int r,int t,int b){left=l;right=r;top=t;bottom=b;}}
    enum TextAnchor {MiddleCenter}
    static class Time {public static float unscaledTime=>0;}
    static class Mathf {
        public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
        public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
        public static int CeilToInt(float v)=>(int)Math.Ceiling(v); public static int FloorToInt(float v)=>(int)Math.Floor(v);
        public static float Max(float a,float b)=>Math.Max(a,b);public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Min(float a,float b)=>Math.Min(a,b);public static bool Approximately(float a,float b)=>a==b;
        public static float Cos(float x)=>1;public static float Repeat(float a,float b)=>0;
    }
}
namespace UnityEngine.UI {
    class Graphic:MonoBehaviour {public RectTransform rectTransform=>gameObject.transform;public Color color;public bool raycastTarget=true;
        public CanvasRenderer canvasRenderer=>GetComponent<CanvasRenderer>();}
    class MaskableGraphic:Graphic {public void SetVerticesDirty(){}}
    class Image:Graphic {public Sprite sprite;public bool preserveAspect;}
    class RawImage:Graphic {public Texture texture;public Rect uvRect;}
    class LayoutElement:Component {public bool ignoreLayout;}
    class HorizontalLayoutGroup:Component {public RectOffset padding;}
    class Navigation {public enum Mode{None}public Mode mode;}
    class Selectable:Component {public enum Transition{None} public Transition transition;public Navigation navigation;}
    class Button:Selectable {public Click onClick=new();public class Click {public Action Fire;public void AddListener(Action a){Fire+=a;}}}
    class Text:Graphic {
        public string text="同名特质警告测试";public object font=new();public int fontSize=10;public bool resizeTextForBestFit=true;
        public TextAnchor alignment;public int pixelsPerUnit=1;public Text cachedTextGeneratorForLayout=>this;
        public Text GetGenerationSettings(Vector2 v)=>this;public float GetPreferredWidth(string s,Text t)=>s.Length*t.fontSize;
    }
}
class MOD_Dynamic_Trait {public int Id;public MOD_Dynamic_Trait Config=>this;public MOD_Dynamic_Trait Localization_Des=>this;public string GetValue()=>"正文";}
class UICharacterTraitInfoPanel:MonoBehaviour {public bool IsOpen=true;public Transform Anim_Content;public Text Text_Name;public void Open(){}}
class UISpecialityInfoElement:MonoBehaviour {public Text Text_Name,Text_Desc;public MOD_Dynamic_Trait Data;}
class UICharacterBaseTraitElement:MonoBehaviour {public Text Text_UnSelectedName;public Button Button_Select;public RectTransform RectTrans;public UICharacterBaseTraitElement ImageSwitch_UnSelect=>this;}
class UIExperienceTraitElement:UICharacterBaseTraitElement {}
class LegacyTraitCardHandler:MonoBehaviour {public CardData Card=new();}
class CardData {public RectTransform Rect;public MOD_Dynamic_Trait Trait;public int TraitId;public Text UnselectedText,SelectedText,SleepyCrazyText;}
namespace RienPartner {
    static class RienTraitHooks {static bool Own(MOD_Dynamic_Trait t)=>t.Id==886340;}
    static class RienTraitReader {internal static void Open(UICharacterTraitInfoPanel p,MOD_Dynamic_Trait t)=>CheckTraits.rien++;}
}
namespace BusCombat {
    class BusTraitReader {internal static void Open(UICharacterTraitInfoPanel p,MOD_Dynamic_Trait t)=>CheckTraits.bus++;}
    static class BusPlugin {public static void LogError(string s)=>throw new Exception(s);}
    static class StatusText {public static bool IsEnglish;}
    static class BurstArt {internal static Sprite Get(string id)=>new(){key=id};}
    public static partial class BusApi {
        internal static int SkillLevel(int id)=>0;
        internal static int TraitLevel(int id)=>id switch {885413=>1,885412 or 886340=>3,42=>2,_=>0};
        internal static object Reader(int id)=>id==885412?new object():null;
        internal static (Color32 color,Sprite icon) TraitBadge(int id)=>id==885412?(default,new Sprite{key="ally3"}):default;
        internal static void Decorate(Text t){}
    }
    internal sealed class BusSkillFrame:MaskableGraphic {
'@
$parts=@(
    $mocks
    (Get-PageCode BetterTraitPage 'using System;' '#endif')
    $tests
    (Get-PageCode SkillFrame 'internal const string OverlayName' 'internal static bool TryColor')
    (Get-PageCode SkillFrame 'private static void Show(Transform' '[HarmonyPatch(typeof(BattleSkillSelectElement)')
    '}'
    (Get-PageCode BusTraitHooks 'internal sealed class BusTraitTitle')
    (Get-PageCode WarningArt 'namespace BusCombat')
    'namespace BusCombat { static class BindNative {'
    (Get-PageCode InlineRules 'private static void SetPageTraitWarning' '#endif').Replace('private static','internal static')
    (Get-PageCode InlineRules 'private static async Task AfterBinding' '#else').Replace('private static','internal static')
    ('{' + (Get-PageCode InlineRules 'BusSkillFrame.SetTraitWarning(__instance.transform' '[HarmonyPatch(typeof(UICharacterTraitInfoElement)'))
    '}'
)
$run=@'
public static class CheckTraits {
    public static int rien,bus;
    static int n;
    static void Test(bool ok,string label){if(!ok)throw new Exception(label);n++;}
    static RectTransform Make(string name,Transform parent=null){
        var t=new GameObject(name).transform;if(parent!=null)t.SetParent(parent,false);return t;
    }
    static Text Title(Transform p)=>Make("Name",p).gameObject.AddComponent<Text>();
    static void Open(UICharacterTraitInfoPanel p)=>typeof(BetterTraitPage).GetNestedType("BindList",BindingFlags.NonPublic)
        .GetMethod("Postfix",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{p});
    public static int Run(){
        var page=Make("Page").gameObject.AddComponent<UICharacterTraitInfoPanel>();
        page.Anim_Content=Make("Anim",page.transform);
        Open(page);
        foreach(var row in new UICharacterBaseTraitElement[]{Make("a").gameObject.AddComponent<UICharacterBaseTraitElement>(),
            Make("b").gameObject.AddComponent<UIExperienceTraitElement>()}){
            row.RectTrans=(RectTransform)row.transform;row.Text_UnSelectedName=Title(row.transform);
            BindNative.SetPageTraitWarning(row,42);
            var frame=row.transform.Find("BusSkillFrame");Test(frame.gameObject.activeSelf,"原版基础及经历");
            Test(frame.Find("DangerRight").GetComponent<Image>().sprite.key=="danger_2","原版等级");
            BindNative.SetPageTraitWarning(row,0);Test(!frame.gameObject.activeSelf&&row.Text_UnSelectedName.fontSize==10,"原版回收");
        }
        var root=Make("DepLegacyTraitRoot",page.Anim_Content);
        var card=Make("LegacyTraitCard",root);
        var h=Make("Button_Select",card).gameObject.AddComponent<LegacyTraitCardHandler>();
        var c=h.Card;c.Rect=card;c.TraitId=885412;c.Trait=new(){Id=885412};
        c.UnselectedText=Title(card);c.SelectedText=Title(card);c.SleepyCrazyText=Title(card);
        root.gameObject.SetActive(false);Open(page);Test(card.Find("BusSkillFrame")==null,"关闭三栏后不接管");
        root.gameObject.SetActive(true);card.gameObject.SetActive(false);Open(page);card.gameObject.SetActive(true);
        var overlay=card.Find("BusSkillFrame");var left=overlay.Find("DangerLeft").GetComponent<Image>();
        var right=overlay.Find("DangerRight").GetComponent<Image>();var strip=overlay.Find("WarningStrip").GetComponent<RawImage>();
        Test(left.sprite.key=="ally3"&&right.sprite.key=="ally3"&&strip.enabled,"隐藏卡搜索后显示友方三级");
        Test(!left.raycastTarget&&!right.raycastTarget&&!strip.raycastTarget&&!overlay.GetComponent<BusSkillFrame>().raycastTarget,"射线透传");
        Test(14.5f+right.rectTransform.anchoredPosition.y+right.rectTransform.sizeDelta.y/2<29-9.5f,"开关垂直净空");
        Test(strip.rectTransform.sizeDelta.x/2<=-20&&right.rectTransform.anchoredPosition.x<=-7,"开关和箭头净空");
        foreach(var t in new[]{c.UnselectedText,c.SelectedText,c.SleepyCrazyText})Test(t.fontSize<10&&!t.resizeTextForBestFit,"三态标题适配");
        card.SetParent(Make("排序分组",root),false);Open(page);
        Test(card.children.Count(t=>t.gameObject.name=="BusSkillFrame")==1,"重开和排序未叠加");
        c.Trait=new(){Id=885413};Open(page);Test(left.sprite.key=="danger_1"&&!strip.enabled,"降级清理警戒带");
        c.Trait=new(){Id=7};Open(page);Test(!overlay.gameObject.activeSelf,"同名普通特质");
        foreach(var t in new[]{c.UnselectedText,c.SelectedText,c.SleepyCrazyText})Test(t.fontSize==10&&t.resizeTextForBestFit,"三态标题还原");
        c.Trait=new(){Id=42};Open(page);Test(overlay.gameObject.activeSelf&&strip.enabled,"重绑二级");
        c.Trait=null;Open(page);Test(!overlay.gameObject.activeSelf,"回收卡残留旧编号");
        var d=Make("Detail",page.Anim_Content).gameObject.AddComponent<UISpecialityInfoElement>();
        d.Text_Name=page.Text_Name=Title(d.transform);d.Text_Desc=Title(d.transform);
        d.Text_Desc.text="<color=#EBCB91>点击特质固定，滚动查看详情</color>\n正文";
        var wait=new TaskCompletionSource<bool>();d.Data=new(){Id=885412};var pending=BindNative.AfterBinding(wait.Task,d,d.Data);
        d.Data=new(){Id=885412};wait.SetResult(true);pending.GetAwaiter().GetResult();
        Test(d.transform.Find("BusSkillFrame")==null,"同编号旧任务忽略");
        void Detail()=>BindNative.AfterBinding(Task.CompletedTask,d,d.Data).GetAwaiter().GetResult();
        Detail();
        var badge=d.Text_Name.transform.Find("BusTraitDanger").GetComponent<Image>();
        var btn=d.Text_Name.transform.Find("BusTraitReadMore").GetComponent<Button>();
        Test(badge.sprite.key=="ally3"&&d.Text_Desc.text.Contains("点标题"),"详情标题与提示");
        btn.onClick.Fire();Test(bus==1,"框架双栏");
        BetterTraitPage.ResetDetail(d);Test(!btn.gameObject.activeSelf&&!badge.enabled,"关闭详情清空");
        d.Data=new(){Id=886340};Detail();Test(!btn.gameObject.activeSelf&&badge.enabled,"没有里恩时只画注册警告");
        Chainloader.PluginInfos["ttrpg.rien.partner"]=new();Detail();Detail();btn.onClick.Fire();
        Test(rien==1&&bus==1,"里恩专属阅读只触发一次");
        BetterTraitPage.ResetDetail(d);root.gameObject.SetActive(false);Detail();
        Test(!btn.gameObject.activeSelf&&badge.sprite.key=="danger_3"&&badge.enabled,"热切回原版仍有详情警告");
        return n;
    }
}
'@
$code=(($parts+@($run)) -join [Environment]::NewLine).Replace('public static partial class BusApi','internal static partial class BusApi')
Add-Type -TypeDefinition $code
"PASS 两套特质界面 $([CheckTraits]::Run()) 项"
if(!$Items -and !$LegacyDll){return}
if(!$CecilPath){throw '核对订阅或候选时需要 -CecilPath'}
[void][Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $CecilPath).FullName)
function Open-TraitModule([string]$file){
    [Mono.Cecil.ModuleDefinition]::ReadModule((Get-Item -LiteralPath $file).FullName)
}
function Get-TraitMethod($module,[string]$type,[string]$method){
    $matchesForType=@($module.GetType($type).Methods|Where-Object Name -eq $method)
    if($matchesForType.Count -ne 1){throw "缺少或重复 $type.$method"}
    $matchesForType[0]
}
if($LegacyDll){
    $legacy=Open-TraitModule $LegacyDll
    try{
        $view=$legacy.GetType('LegacyTraitCardHandler').Fields.Where({$_.Name -eq 'Card' -and $_.IsPublic})[0].FieldType
        $expected=@{Trait='MOD_Dynamic_Trait';Rect='UnityEngine.RectTransform';UnselectedText='UnityEngine.UI.Text';
            SelectedText='UnityEngine.UI.Text';SleepyCrazyText='UnityEngine.UI.Text'}
        foreach($pair in $expected.GetEnumerator()){
            $fields=$legacy.GetType($view.FullName).Fields
            if(!$fields.Where({$_.IsPublic -and $_.Name -eq $pair.Key -and $_.FieldType.FullName -eq $pair.Value}).Count){
                throw "特质卡字段不匹配 $($pair.Key)"
            }
        }
        $root=Get-TraitMethod $legacy LegacyTraitPageManager GetOrBuildState
        $show=Get-TraitMethod $legacy LegacyTraitPageManager ShowDetailForCard
        $allocate=Get-TraitMethod $legacy LegacyTraitPageManager OnAllocateTraitElement
        if(!($root.Body.Instructions.Operand -contains 'DepLegacyTraitRoot') -or
           !$show.Body.Instructions.Where({$_.Operand.FullName -match 'UISpecialityInfoElement::SetElement\(MOD_Dynamic_Trait,System.Boolean,UnityEngine.UI.ScrollRect,RoleLibraryData\)'}).Count -or
           !$allocate.Body.Instructions.Where({$_.OpCode.Name -eq 'stfld' -and $_.Operand.Name -eq 'Trait'}).Count){
            throw '请复核三栏版建卡、根节点和详情入口'
        }
        "PASS 三栏版订阅 DLL 卡片、三态标题、异步详情和回收入口 $((Get-FileHash -LiteralPath $LegacyDll).Hash)"
    }finally{$legacy.Dispose()}
}
if($Items){
    $dir="$Items/3854908953/Bus"
    $main=Open-TraitModule "$dir/BusCombat.dll.bytes"
    $rien=Open-TraitModule "$Items/3856165907/Bus/RienPartner.dll.bytes"
    try{
        $own=Get-TraitMethod $rien 'RienPartner.RienTraitHooks' Own
        $open=Get-TraitMethod $rien 'RienPartner.RienTraitReader' Open
        if(!$own.IsStatic -or !$open.IsStatic -or $own.FullName -notmatch 'System.Boolean .*::Own\(MOD_Dynamic_Trait\)' -or
           $open.FullName -notmatch 'System.Void .*::Open\(UICharacterTraitInfoPage,MOD_Dynamic_Trait\)'){throw '里恩阅读入口发生变化'}
        $post=Get-TraitMethod $main 'BusCombat.BetterTraitPage/BindList' Postfix
        $api=Get-TraitMethod $main 'BusCombat.BusApi' BindTraitCard
        if(!$api.IsPublic -or !$post.IsStatic -or $post.Parameters[0].ParameterType.Name -ne 'UICharacterTraitInfoPage' -or
           $main.AssemblyReferences.Where({$_.Name -match 'DepLegacyTraitPage|RienPartner'}).Count){throw '框架入口或可选依赖错误'}
        $bindings=Get-Content -LiteralPath "$dir/bind.tsv"
        foreach($binding in 'UICharacterTraitInfoPage\s+Open','UICharacterBaseTraitElement\s+FreshData','UICharacterTraitInfoElement\s+FreshData',
            'UISpecialityInfoElement\s+SetElement','UISpecialityInfoElement\s+Reset'){
            if(!($bindings -match $binding)){throw "候选缺少 $binding"}
        }
        'PASS 运行包无第三方硬依赖，列表、原版刷新、详情、里恩双栏入口均存在'
    }finally{$main.Dispose();$rien.Dispose()}
}
