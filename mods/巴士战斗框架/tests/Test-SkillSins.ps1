#Requires -Version 7.2
# 单独用 pwsh 运行。编译真实登记与刷新方法，替身只记录边框和徽标，不加载 Unity。
$ErrorActionPreference='Stop'
$env:DOTNET_PROCESSOR_COUNT='1'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
function Get-SinSource([string]$file,[string]$first,[string]$end=''){
    $code=[IO.File]::ReadAllText("$PSScriptRoot/../src/$file.cs")
    $i=$code.IndexOf($first,[StringComparison]::Ordinal)
    if($i -lt 0){throw "缺少 $file $first"}
    if(!$end){return $code.Substring($i)}
    $j=$code.IndexOf($end,$i,[StringComparison]::Ordinal)
    if($j -le $i){throw "缺少 $file $end"}
    $code.Substring($i,$j-$i)
}
$parts=@(
@'
#define DEP_CURRENT
#define BUS_GAMEPLAY
#pragma warning disable 0649,0414,0169
using System;
using System.Linq;
using System.Collections.Generic;
using Game.SkillData;
using Color = Color32;
public readonly record struct Color32(byte r,byte g,byte b,byte a);
public class Sprite {}
public class Transform {
    public Color32? Border;
    public int Level, Badge;
    public Transform Find(string name)=>name=="Image_SkillIcon"?this:null;
    public T GetComponent<T>()=>default;
}
public class RectTransform:Transform {}
public class Image {
    public RectTransform transform=new();
    public Image gameObject=>this;
    public bool activeSelf;
}
public class LocalizationKeyData { public string InputText,TarKey; }
namespace Game.SkillData {
    public class BattleSkillData { public int Id; public bool IsItemSkill; public LocalizationKeyData NameKey=new(); }
}
public class BattleRole {
    public BattleRole Data=>this;
    public int ConfigId;
    public BattleActiveBehaviorData CurrentBehaviourData=new();
}
public class BattleActiveBehaviorData { public BattleSkillData BattleSkillData; }
class BattleHelper { public static BattleRole BattleHeroInfo=new(); }
class BattleSkillSelectElement { public BattleSkillData SkillData; public Image ImageSwitch_Bg=new(),Image_Arrow; public bool Masked; }
class HUDElement {
    public HUDElement Model=>this;
    public BattleRole Role=BattleHelper.BattleHeroInfo;
    public Image Anim_SkillShow=new(), Image_SkillIcon=new();
}
namespace BusCombat {
    static class BusPlugin { public static void LogError(string s)=>throw new Exception(s); }
    public sealed partial class BusProfile { public object DamageBonus, BeforeReduction; }
    public static partial class BusApi {
        internal static IEnumerable<BusProfile> Profiles=>All.Values.Select(r=>r.Profile);
        static void CopyRules(BusProfile a,BusProfile b){}
    }
    static class BusWarningArt {
        public static int Level(int id)=>BusApi.SkillLevel(id);
        public static void SetSlot(RectTransform slot,int level)=>slot.Badge=level;
    }
'@
    (Get-SinSource BusApi 'public sealed partial class BusProfile' 'public static string Buff(')
    '}}'
    (Get-SinSource SkillSins 'namespace BusCombat')
    (Get-SinSource SkillFrame 'namespace BusCombat' 'internal sealed class BusSkillFrame')
    'public class BusSkillFrame { Image gameObject; Color _accent; const string OverlayName="BusSkillFrame";'
    (Get-SinSource SkillFrame 'internal static bool TryColor' 'private static void Show(Transform')
    (Get-SinSource SkillFrame 'internal static void SetActionFrame' 'protected override void OnPopulateMesh')
    (Get-SinSource ActionWarning 'private static int WarningLevel' '#if DEP_CURRENT')
    (Get-SinSource ActionWarning 'private static void DrawSlot' '#if !DEP_CURRENT')
@'
    static void Show(Transform p,Color accent,int level,bool selected,bool masked){p.Border=accent;p.Level=level;}
    static void Hide(Transform p){p.Border=null;p.Level=0;}
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
    static Color32 Rgb(int n)=>new((byte)(n>>16),(byte)(n>>8),(byte)n,255);
    public static void Run(){
        var hero=BattleHelper.BattleHeroInfo;
        var menu=new BattleSkillSelectElement();
        var hud=new HUDElement();
        var slot=new RectTransform();
        var action=hero.CurrentBehaviourData;
        void Render(int id,Color32? border,int level){
            var skill=action.BattleSkillData=menu.SkillData=id==0?null:new BattleSkillData{Id=id};
            SetMenuFrame(menu);
            SetNative(hud,skill?.NameKey,skill!=null,true);
            DrawSlot(slot,hero,skill==null?null:action);
            var bg=menu.ImageSwitch_Bg.transform;
            Check(bg.Border==border && bg.Level==level,"菜单 "+id);
            Check(hud.Image_SkillIcon.transform.Border==border && hud.Anim_SkillShow.transform.Badge==level,"原生槽 "+id);
            Check(slot.Border==border && slot.Badge==level,"多槽 "+id);
        }
        var p=new BusProfile();
        int[] rgb={0xA16A3B,0xA0392B,0xBB521F,0xC9A424,0x849A30,0x40A1B5,0x305E87,0x6E4D7E};
        int[] bright={0xB38455,0xF32932,0xFF7919,0xFFC520,0x8ACF24,0x20BEDC,0x3975FA,0xAD4FDA};
        for(int i=0;i<8;i++){
            p.SkillSins[10+i]=(SkillSin)i;
            p.SkillColors[40+i]=Rgb(rgb[i]);
            p.SkillColors[50+i]=Rgb(bright[i]);
        }
        for(int i=0;i<=3;i++)p.Skills[20+i]=i;
        p.SkillColors[30]=new(244,42,51,95);
        p.SkillColors[31]=new(7,8,9,127);
        p.SkillSins[31]=SkillSin.Envy;
        p.Skills[31]=3;
        p.SkillSins[32]=SkillSin.Pride;
        p.SkillColors[33]=Rgb(0x888888);
        p.SkillFrameVisible=(actor,id)=>actor==hero && id!=32;
        using(var handle=BusApi.Register("test",p)){
            Check(!p.SkillColors.ContainsKey(10) && !p.SkillSins.ContainsKey(30),"意外回写输入");
            p.SkillColors.Clear();p.Skills.Clear();p.SkillSins.Clear();
            for(int i=0;i<8;i++){
                int id=10+i;
                Check(BusApi.TrySkillSin(id,out var sin) && sin==(SkillSin)i && BusApi.SinColor(sin)==Rgb(rgb[i]),"罪孽 "+id);
                Check(!BusApi.AttackSkill(id),"纯染色防御 "+id);
                Render(id,Rgb(rgb[i]),0);
                foreach(int source in new[]{40,50}){
                    Check(BusApi.TrySkillSin(source+i,out var matched) && matched==sin,"反查 "+(source+i));
                    Render(source+i,Rgb(source==40?rgb[i]:bright[i]),0);
                }
            }
            for(int i=0;i<=3;i++){
                Check(BusApi.AttackSkill(20+i) && BusApi.TrySkillSin(20+i,out var sin) && sin==SkillSin.Normal,"常规 "+i);
                Render(20+i,Rgb(rgb[0]),i);
            }
            Check(!BusApi.AttackSkill(30) && BusApi.TrySkillSin(30,out var inferred) && inferred==SkillSin.Wrath,"手填色推断");
            Render(30,new Color32(244,42,51,95),0);
            Check(BusApi.TrySkillSin(33,out var gray) && gray==SkillSin.Normal,"灰阶");
            Check(BusApi.TrySkillSin(31,out var declared) && declared==SkillSin.Envy,"显式罪孽优先");
            Render(31,new Color32(7,8,9,127),3);
            Render(32,null,0);
            Render(31,new Color32(7,8,9,127),3);
            Render(0,null,0);
            var conflict=new BusProfile();
            conflict.Skills[99]=1;conflict.Skills[10]=2;
            try{BusApi.Register("other",conflict);throw new Exception("重复登记未拦截");}catch(ArgumentException){}
            Check(!BusApi.TrySkillColor(99,out _) && !BusApi.TrySkillSin(99,out _),"失败后留下登记");
            foreach(var invalid in new BusProfile[]{
                new(){SkillColors={[0]=Rgb(0)}},new(){SkillSins={[-1]=SkillSin.Lust}},
                new(){Skills={[99]=4}},new(){SkillSins={[99]=(SkillSin)8},SkillColors={[99]=Rgb(0)}}
            }){
                try{BusApi.Register("invalid",invalid);throw new Exception("接受非法登记");}catch(ArgumentException){}
            }
        }
        foreach(int id in new[]{10,23,30,31})
            Check(!BusApi.TrySkillColor(id,out _) && !BusApi.TrySkillSin(id,out _) && !BusApi.AttackSkill(id),"注销 "+id);
        p.SkillFramesOnly=true;p.Skills[10]=2;p.SkillSins[10]=SkillSin.Gloom;
        using var display=BusApi.Register("test",p);
        Check(!BusApi.AttackSkill(10),"纯显示警告");
        Render(10,Rgb(rgb[5]),2);
        Render(99,null,0);
    }
}}
'@
)
Add-Type -TypeDefinition ($parts -join [Environment]::NewLine) -CompilerOptions '/parallel-'
[BusCombat.BusSkillFrame]::Run()
'PASS 技能罪孽、警告、登记与回收、菜单、原生及多行动槽'
