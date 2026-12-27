#Requires -Version 7.2
# 独立 pwsh 运行。使用真实行内图标和断行代码，模拟旧版 UGUI 的字槽顶点及资源加载顺序。
param([string]$Source, [switch]$Catalog, [string]$Items, [string]$Game)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.FullName
if(!$Source){$Source="$root/src/InlineRules.cs"}
$code=[IO.File]::ReadAllText((Get-Item -LiteralPath $Source).FullName)
$rules=$code.Substring($code.IndexOf('internal sealed class BusInlineRules',[StringComparison]::Ordinal))
$wrap=[IO.File]::ReadAllText("$root/src/RuleWrapping.cs")
$valenna=if($Items){"$Items/3845388588"}else{"$root/../boss战 瓦伦希娜"}
$words=Get-Content -LiteralPath "$valenna/resource/localization.json" -Raw | ConvertFrom-Json -AsHashtable
$skill=$words['valenna.lucio.BattleSkill.885302.Description']
$elephant=$words['valenna.BattleSkill.885128.Description'].zh
if(!$elephant){throw '缺少解象正文'}
$buff=$words['valenna.lucio.Buff.885334.Description']
if(!$skill.zh -or !$skill.en -or !$buff.zh){throw '缺少纵斩或逐渐完备的教材正文'}
$mock=@'
#define DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using BusCombat;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine {
    public struct Vector2 {
        public float x,y;
        public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero=>default;
        public static Vector2 Min(Vector2 a,Vector2 b)=>new(Math.Min(a.x,b.x),Math.Min(a.y,b.y));
        public static Vector2 Max(Vector2 a,Vector2 b)=>new(Math.Max(a.x,b.x),Math.Max(a.y,b.y));
        public static Vector2 operator+(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);
        public static Vector2 operator*(Vector2 a,float n)=>new(a.x*n,a.y*n);
        public static Vector2 operator/(Vector2 a,float n)=>a*(1/n);
    }
    public static class Mathf {
        public static int RoundToInt(float x)=>(int)Math.Round(x);
        public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Min(float a,float b)=>Math.Min(a,b);
        public static int Abs(int a)=>Math.Abs(a);
    }
    public struct Color32 {
        public byte r,g,b,a;
        public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;}
        public static implicit operator Color(Color32 c)=>new Color{value=c};
    }
    public struct Color {
        public Color32 value;
        public static Color32 operator*(Color a,Color b)=>a.value;
    }
    public class Sprite { public string name; }
    public class Font { public bool HasCharacter(char c)=>true; }
    public enum TextAnchor { MiddleCenter,UpperLeft }
    public enum VerticalWrapMode { Truncate,Overflow }
    public enum HorizontalWrapMode { Wrap, Overflow }
    public struct TextGenerationSettings {
        public Font font;
        public bool resizeTextForBestFit;
        public int fontSize,resizeTextMaxSize;
        public VerticalWrapMode verticalOverflow;
        public HorizontalWrapMode horizontalOverflow;
        public Vector2 size;
    }
    public struct UIVertex {public Color32 color; public Vector2 position;}
    public class TextGenerator {
        public static bool MissingVertices;
        public int lineCount=1;
        public List<UIVertex> verts=new();
        public float GetPreferredWidth(string text,TextGenerationSettings s)=>text.Length;
        public bool Populate(string text,TextGenerationSettings s){
            verts.Clear();
            lineCount=text.Length>100?2:1;
            if(MissingVertices)return true;
            foreach(Match match in Regex.Matches(text,"<color=#49EC8E01>M</color>")){
                for(int i=0;i<4;i++)verts.Add(new UIVertex{
                    color=new Color32(73,236,142,1),position=new Vector2(match.Index+i*6,s.size.y+i*6)});
            }
            return true;
        }
    }
    public class RectTransform {
        public RectTransform rect=>this;
        public Vector2 pivot,size=new(320,260),anchorMin,anchorMax,anchoredPosition,sizeDelta;
        public GameObject node;
        public List<GameObject> children=new();
        public void SetParent(RectTransform parent,bool keep){parent.children.Add(node);}
    }
    public class GameObject {
        public RectTransform transform=new();
        readonly Dictionary<Type,Component> components=new();
        public GameObject(string name,params Type[] types){
            transform.node=this;
            foreach(var t in types)if(t==typeof(Image))AddComponent<Image>();
        }
        public T AddComponent<T>() where T:Component,new(){
            var obj=new T{gameObject=this};components.Add(typeof(T),obj);return obj;
        }
        public T GetComponent<T>() where T:Component=>components.TryGetValue(typeof(T),out var c)?(T)c:null;
    }
    public class Component {
        public GameObject gameObject;
        public RectTransform transform=>gameObject.transform;
        public RectTransform rectTransform=>transform;
        public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>();
        bool active=true;
        public bool enabled {
            get=>active;
            set{if(active==value)return;active=value;Invoke(value?"OnEnable":"OnDisable");}
        }
        public bool isActiveAndEnabled=>active;
        public void Invoke(string name)=>GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(this,null);
    }
    public class MonoBehaviour:Component {}
}
namespace UnityEngine.UI {
    public interface ILayoutElement {}
    public static class LayoutRebuilder { public static void MarkLayoutForRebuild(RectTransform r){} }
    public class Image:Component {public bool preserveAspect,raycastTarget;public Sprite sprite;}
    public class Text:Component {
        public string text;
        public bool supportRichText;
        public Font font=new();
        public TextAnchor alignment;
        public VerticalWrapMode verticalOverflow;
        public Color color;
        public float pixelsPerUnit=>1;
        public int fontSize=>20;
        public TextGenerator cachedTextGeneratorForLayout=new();
        public TextGenerationSettings GetGenerationSettings(Vector2 size)=>new(){font=font,size=size,verticalOverflow=verticalOverflow};
    }
}
namespace BusCombat {
    static class BusPlugin {public static void LogError(string error)=>throw new Exception(error);}
    static class BusWarningArt {public static Sprite GetSprite(string key)=>new(){name=key};}
    static class StatusText {public static bool IsEnglish;}
    static class Singleton<T> where T:new(){public static bool HasInstance=>true;public static T Instance=new();}
    class ResManager {
        public static TaskCompletionSource<Sprite> Pending;
        public static int Loads;
        public ResManager BuffFactory=>this;
        public ResManager Find(int id)=>new(){Id=id};
        public ResManager IconPathReference=>this;
        int Id;
        public async Task GetResLoad(Action<Sprite> receive){
            Loads++;
            receive(Pending==null?new Sprite{name=Id.ToString()}:await Pending.Task);
        }
    }
'@

$checks=@'
public static class CheckInline {
    const string Skill="104,97264001,stage_I,97264001,stage_II,104,stage_III,97264003";
    const string Buff="97264001,104";
    const string Source="\n\n<b></b><color=#6EC1FF><i>[limbus] 拇指父辈、子辈接待战（瓦伦希娜与卢西奥）1.0</i></color>";
    const string Other="\r\n<b></b><color=#b63a5e><i>[limbus] Source 2.0</i></color>";
    static int count;
    static void Expect(bool ok,string message){
        if(!ok)throw new Exception(message);
        count++;
    }
    static Image[] Images(Text label)=>label.transform.children.Select(c=>c.GetComponent<Image>()).Where(i=>i.enabled).ToArray();
    static void Check(Text label,string test,string expected,string footer){
        var images=Images(label);
        string actual=string.Join(",",images.Select(i=>i.sprite?.name));
        Expect(actual==expected,$"{test} 期望 [{expected}] 实际 [{actual}]");
        Expect(images.All(i=>i.sprite!=null && i.rectTransform.sizeDelta.x>0 && !i.raycastTarget),test+" 图像尺寸或射线拦截异常");
        Expect(label.text.EndsWith(footer,StringComparison.Ordinal) &&
            label.text.Split("<b></b>").Length==(footer==""?1:2),test+" 来源尾注丢失、重复或被改写");
        Expect(!label.text.Contains("[[") && label.text.Split("<color=#49EC8E01>M</color>").Length==images.Length+1,test+" 标记或字槽残留");
    }
    const string RienSource="\n\n<b></b><color=#6EC1FF><i>[limbus] 食指父辈·里恩（演出、伙伴与接待战）1.0</i></color>";
    public static void CheckRow(string mod,string row,string value,string expected){
        var label=new GameObject("Tooltip").AddComponent<Text>();
        var footer=mod=="里恩"?RienSource:Source;
        StatusText.IsEnglish=row.EndsWith(".en",StringComparison.Ordinal);
        label.text=value;
        BusInlineRules.StyleTip(label,true);
        Check(label,row+" 初始",expected,"");
        var rules=label.GetComponent<BusInlineRules>();
        label.text+=footer;
        BusInlineRules.StyleTip(label,true);
        rules.Invoke("LateUpdate");
        Check(label,row+" 追加来源",expected,footer);
        rules.enabled=false;
        Expect(label.text==value+footer && Images(label).Length==0,row+" 禁用未还原");
        BusInlineRules.StyleTip(label,true);
        Check(label,row+" 先写来源",expected,footer);
    }
    static void CheckSlot(string skill) {
        var label=new GameObject("Text_NameContent").AddComponent<Text>();
        label.text=skill;
        BusInlineRules.StyleTip(label,false);
        var rules=label.GetComponent<BusInlineRules>();
        // 解象的三枚加成图标在整招说明里只出现一次。独立核对段号及各段内的效果顺序。
        const string expected="97264010,97264003,97264010,104,97264001,"+
            "stage_I,885137,104,97264001,104,stage_II,885137,104,97264001,104,"+
            "stage_III,885137,104,97264001,97264002,stage_IV,97264003,97264003";
        Check(label,"解象原始图标",expected,"");
        var images=Images(label);
        string body=label.text, wrapped=body.Replace("震颤引爆","震颤引\n爆");
        Expect(body!=wrapped,"缺少原版标点换行复现位置");
        float oldX=images[2].rectTransform.anchoredPosition.x;
        string ids=Source+"\n<color=#9A9486><i>ID: 885128</i></color>";
        foreach(var footer in new[]{"",Source,ids,ids.Replace("瓦伦希娜","瓦伦\n希娜"),Source,""}){
            label.text=wrapped+footer;
            rules.Invoke("LateUpdate");
            rules.Invoke("LateUpdate");
            Check(label,"解象滚动框与来源切换",expected,footer);
            Expect(label.text==wrapped+footer && rules.enabled && images.SequenceEqual(Images(label)),"原版换行被写回或图标重建");
        }
        Expect(images[2].rectTransform.anchoredPosition.x>oldX,"未跟随原版新顶点");
        label.rectTransform.pivot=new Vector2(0.5f,1f);
        label.rectTransform.size=new Vector2(300,1400);
        label.text=body.Replace("加速弹","加速\n弹")+ids;
        rules.Invoke("OnRectTransformDimensionsChange");
        rules.Invoke("LateUpdate");
        Check(label,"解象改变宽度重新换行",expected,ids);
        Expect(label.text.Contains("加速\n弹") && images[2].rectTransform.anchorMax.y==1f,"正文换行或轴心不匹配");
        rules.enabled=false;
        Expect(label.text==skill+ids && Images(label).Length==0,"关闭时还原未断行原文");
        BusInlineRules.StyleTip(label,false);
        Check(label,"F3 开启时重开",expected,ids);
        label.text=wrapped.Replace("1d4","2d4")+ids;
        rules.Invoke("LateUpdate");
        Expect(!rules.enabled && Images(label).Length==0,"换技能误用旧图");
        label.text=skill;
        BusInlineRules.StyleTip(label,false);
        label.text=body.Replace("\n","")+Source;
        rules.Invoke("LateUpdate");
        Expect(!rules.enabled && Images(label).Length==0,"忽略了原文段落删除");
        label.text=skill;
        BusInlineRules.StyleTip(label,false);
        label.text=wrapped+Source+"\n<color=#9A9486><i>正文补充</i></color>";
        rules.Invoke("LateUpdate");
        Expect(!rules.enabled,"普通第二行被当作 ID");

        var pending=ResManager.Pending=new TaskCompletionSource<Sprite>();
        label.text="震颤引爆。[[buff:781]]测试";
        BusInlineRules.StyleTip(label,true);
        label.text=label.text.Replace("震颤引爆","震颤引\n爆")+ids;
        rules.Invoke("LateUpdate");
        pending.SetResult(new Sprite{name="781"});
        rules.Invoke("LateUpdate");
        Check(label,"原版断行期间载图完成","781",ids);
        ResManager.Pending=null;
    }
    public static int Run(string skill,string buff,string english,string order,string elephant){
        CheckSlot(elephant);
        CheckRow("里恩","屋顶指令 886350",order,"886153,886154");
        var label=new GameObject("Tooltip").AddComponent<Text>();
        label.text=skill;
        BusInlineRules.StyleTip(label,false);
        var rules=label.GetComponent<BusInlineRules>();
        void Tick(){if(rules.enabled)rules.Invoke("LateUpdate");}
        Check(label,"纵斩无来源",Skill,"");
        var first=Images(label)[0];
        float top=first.rectTransform.anchoredPosition.y;
        var skillBody=label.text;
        int loads=ResManager.Loads;
        label.text+=Source;
        Tick();
        Check(label,"纵斩后追加来源",Skill,Source);
        label.rectTransform.size=new Vector2(300,600);
        label.rectTransform.pivot=new Vector2(0.5f,1);
        rules.Invoke("OnRectTransformDimensionsChange");
        Tick();
        Expect(first.rectTransform.anchoredPosition.y!=top && first.rectTransform.anchorMin.y==1,"视口尺寸变化未重排");
        label.text=skillBody+Other;
        Tick();
        Check(label,"纵斩更新来源",Skill,Other);
        label.text=skillBody;
        Tick();
        Check(label,"纵斩移除来源",Skill,"");
        Expect(ResManager.Loads==loads && ReferenceEquals(first,Images(label)[0]),"仅改变尾注时重复加载或创建图片");
        var single=Source.Substring(1);
        label.text=skill+single;
        BusInlineRules.StyleTip(label,false);
        Check(label,"同一技能重写原文与单换行来源",Skill,single);
        Expect(label.text==skillBody+single,"单换行来源影响正文");

        label.text=buff+Source;
        BusInlineRules.StyleTip(label,true);
        Check(label,"教材先写来源",Buff,Source);
        string buffBody=label.text.Substring(0,label.text.Length-Source.Length);
        label.text=buffBody+Other;
        BusInlineRules.StyleTip(label,true);
        Tick();
        Check(label,"教材更新后重新进入排版",Buff,Other);
        label.text=buffBody;
        Tick();
        label.text+=Source;
        Tick();
        Check(label,"教材后追加来源",Buff,Source);
        label.text=buffBody+Other;
        rules.enabled=false;
        Expect(label.text==buff+Other && Images(label).Length==0,"关闭时未按最新来源还原");
        BusInlineRules.StyleTip(label,true);
        Check(label,"教材重新打开",Buff,Other);
        label.text="<color=#ffff00>普通状态</color>"+Source;
        BusInlineRules.StyleTip(label,true);
        Tick();
        Check(label,"复用为纯文字状态","",Source);
        Expect(label.supportRichText && !rules.enabled && label.text.StartsWith("<color=#ffff00>"),"纯文字状态受旧排版干扰");

        StatusText.IsEnglish=true;
        label.text=english+Other;
        BusInlineRules.StyleTip(label,false);
        Check(label,"英文纵斩",Skill,Other);
        float width=rules.preferredWidth;
        label.text=label.text.Substring(0,label.text.Length-Other.Length);
        Tick();
        Expect(rules.preferredWidth>0 && width-rules.preferredWidth==Other.Length,"自然宽度未跟随来源");
        Check(label,"英文移除来源",Skill,"");
        StatusText.IsEnglish=false;

        var delay=ResManager.Pending=new TaskCompletionSource<Sprite>();
        label.text="[[buff:777]]慢加载";
        BusInlineRules.StyleTip(label,true);
        label.text+=Source;
        Tick();
        Check(label,"等待载图","",Source);
        label.text=label.text.Replace(Source,Other);
        delay.SetResult(new Sprite{name="777"});
        Tick();
        Check(label,"载图回调前更新来源","777",Other);
        delay=ResManager.Pending=new TaskCompletionSource<Sprite>();
        label.text="[[buff:778]]慢加载"+Other;
        BusInlineRules.StyleTip(label,true);
        label.text=skill+Source;
        BusInlineRules.StyleTip(label,false);
        delay.SetResult(new Sprite{name="778"});
        Tick();
        Check(label,"旧请求晚到",Skill,Source);
        delay=ResManager.Pending=new TaskCompletionSource<Sprite>();
        label.text="[[buff:779]]关闭前"+Source;
        BusInlineRules.StyleTip(label,true);
        rules.enabled=false;
        delay.SetResult(new Sprite{name="779"});
        Expect(label.text=="[[buff:779]]关闭前"+Source && Images(label).Length==0,"关闭后旧请求回写");
        ResManager.Pending=null;

        label.text=skill+Source;
        BusInlineRules.StyleTip(label,false);
        label.text=skillBody+"\n<color=#6EC1FF><i>正文补充</i></color>";
        Tick();
        Expect(!rules.enabled && Images(label).Length==0 && label.text.EndsWith("正文补充</i></color>"),"误认普通彩色文本为来源");
        TextGenerator.MissingVertices=true;
        label.text=buff+Source;
        BusInlineRules.StyleTip(label,true);
        Check(label,"无字槽顶点时保留文字和来源","",Source);
        Expect(label.text.Contains("震颤") && label.text.Contains("燃烧"),"降级时缺正文");
        TextGenerator.MissingVertices=false;
        return count;
    }
}
'@
$wrap=$wrap.Substring($wrap.IndexOf('namespace BusCombat',[StringComparison]::Ordinal))
Add-Type -TypeDefinition (@($mock,$rules,$wrap,$checks) -join [Environment]::NewLine)
$rien=if($Items){"$Items/3856165907"}else{"$root/../里恩"}
$order=(Get-Content -LiteralPath "$rien/resource/屋顶/战斗文本.json" -Raw|ConvertFrom-Json -AsHashtable)['roof.886350.desc'][0]
$count=[CheckInline]::Run([string]$skill.zh,[string]$buff.zh,[string]$skill.en,[string]$order,[string]$elephant)
"行内图标离线检查通过 $count 项，解象 23 枚，指令【终端】I 2 枚，纵斩 8 枚，逐渐完备的教材 2 枚"
if($Catalog -or $Items){
    $params=@('-3.11','-B','-X','utf8',"$PSScriptRoot/check_inline_catalog.py",'--emit')
    if($Items){$params+=@('--items',$Items)}
    if($Game){$params+=@('--game',$Game)}
    $json=& py @params
    if($LASTEXITCODE){throw '角色图标或双语引用校验失败'}
    $cases=ConvertFrom-Json -InputObject $json -NoEnumerate
    if(!$cases.Count){throw '未找到行内图标用例'}
    foreach($case in $cases){[CheckInline]::CheckRow($case[0],$case[1],$case[2],$case[3])}
    "公共状态与角色文案共 $($cases.Count) 段文字的初显、追加来源和关闭重开离线检查通过"
}
