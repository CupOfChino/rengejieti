#Requires -Version 7.2
param([string]$Sample,[string]$Stage)
$ErrorActionPreference='Stop'
$mod=Split-Path $PSScriptRoot
if(!$Stage){$Stage=$mod}
$bus=Join-Path (Split-Path $mod) '巴士战斗框架'
$code=@'
using System;
using System.Globalization;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BusCombat;
using UnityEngine;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;
// 离线仅补足 Unity 色值和登记容器，颜色解析、快照和查询使用框架的 SkillSins.cs 原文。
namespace UnityEngine {
    public readonly struct Color32{
        public readonly byte r,g,b,a;
        public Color32(byte r,byte g,byte b,byte a){this.r=r;this.g=g;this.b=b;this.a=a;}
    }
}
namespace BusCombat {
    public sealed partial class BusProfile{
        public readonly Dictionary<int,int> Skills=new();
        public readonly Dictionary<int,Color32> SkillColors=new();
    }
    public static partial class BusApi{
        static readonly Dictionary<int,BusProfile> SkillOwners=new();
        public static int SkillLevel(int id)=>SkillOwners.TryGetValue(id,out var p)&&p.Skills.TryGetValue(id,out var level)?level:0;
        public static void Snapshot(BusProfile source){
            var copy=new BusProfile();
            foreach(var item in source.Skills)copy.Skills.Add(item.Key,item.Value);
            foreach(int id in source.Skills.Keys.Union(source.SkillSins.Keys).Union(source.SkillColors.Keys)){
                CopySkillStyle(source,copy,id);SkillOwners.Add(id,copy);
            }
        }
    }
}
'@
foreach($source in "$bus/src/CoinClash.cs","$bus/src/SkillSins.cs","$mod/src/Rules.cs","$mod/src/EmperorRules.cs","$mod/src/SkillStyles.cs","$mod/src/ForecastCard.cs","$mod/src/ForecastPanel.cs","$mod/src/ForecastPages.cs","$mod/src/ForecastTerms.cs"){
    $raw=Get-Content -LiteralPath $source -Raw -Encoding utf8
    $code+=[Environment]::NewLine+$raw.Substring($raw.IndexOf('namespace '))
}
$code+=@'
namespace Vergil945 {
    public static class ForecastCases {
        static int checks;
        static Dictionary<int,ForecastPages> books=new();
        static readonly Dictionary<int,(string name,string detail)> states=new();
        static readonly Dictionary<int,ForecastTerms> terms=new();
        public static void State(int id,string name,string detail)=>states[id]=(name,detail);
        public static void Link(int id,int[] links){
            var book=books[id];
            var expected=book.Pages.SelectMany(p=>p).SelectMany(l=>l.Icons).Select(i=>i.id).Distinct().ToArray();
            Check(expected.OrderBy(i=>i).SequenceEqual(links.OrderBy(i=>i)),"实际技能状态关联 "+id);
            var seen=new HashSet<int>();
            var t=terms[id]=new ForecastTerms(id,book,links,i=>{
                Check(seen.Add(i),"状态只查一次 "+i);
                return states[i];
            });
            Check(seen.SetEquals(expected),"状态解释齐全 "+id);
            var parts=Enumerable.Range(0,t.Count).SelectMany(i=>t.Render(1,i)).ToArray();
            foreach(int key in expected)Check(parts.Any(p=>p.Font==22&&p.Value==states[key].name),"状态词标题 "+id+"/"+key);
            for(int n=0;n<t.Count;n++){
                var panel=t.Render(1,n);
                var positions=panel.Where(p=>p.Font>0&&p.Y<400).Select(p=>p.Y).Distinct().OrderBy(y=>y).ToArray();
                Check(positions.Zip(positions.Skip(1),(a,b)=>b-a>=25).All(ok=>ok),"标题与正文不叠行 "+id);
                Check(panel.Where(p=>p.Font==22).Count()==panel.Count(p=>p.Y==428),"当前关键词和下划线一致 "+id);
            }
            Check(parts.All(p=>p.X-p.W/2>=615&&p.X+p.W/2<=917&&p.Y+p.H/2<=430),"状态栏固定区域 "+id);
            Check(parts.All(p=>p.Value==null||!p.Value.Contains("[[")&&!p.Value.Contains("<color")&&!p.Value.Contains("\u2063")),"无残余控制标记 "+id);
            if(id>=R.First&&id<=887403)Check(parts.All(p=>p.Value!="望"),"无望的小招不显示望");
        }
        static object[] Details(int id,int side){
            var t=terms.TryGetValue(id,out var linked)?linked:new ForecastTerms(id,null,null,_=>default);
            return Enumerable.Range(0,t.Count).Select(i=>(object)t.Render(side,i)).ToArray();
        }
        public static void Read(int id,string s){
            var b=books[id]=new ForecastPages(id,s);
            var original=b.Source.Replace("\n","");
            Check(string.Concat(b.Pages.SelectMany(page=>page).Select(line=>line.Text))==original,"正文无缺字 "+id);
            Check(b.Pages.All(page=>page.Count<=ForecastPages.Limit&&page.Count>0),"固定高度 "+id);
            Check(!original.Contains("[[")&&!original.Contains("<color"),"格式标记 "+id);
            if(K.Get(id)!=null)Check(b.Pages.Any(page=>page.Any(line=>line.Mark)),"重点原句 "+id);
            var labels=Regex.Matches(s,@"\[\[buff:(\d+)\]\]<color=#[\da-fA-F]+>([^<]+)</color>");
            int count=0;
            foreach(var page in Enumerable.Range(0,b.Pages.Count)){
                var parts=b.Render(1,page);
                Check(b.Pages[page].All(l=>l.Width<=282),"行宽 "+id);
                Check(string.Concat(parts.Where(p=>p.Kind==ForecastPanel.Body).Select(p=>p.Value))==
                    string.Concat(b.Pages[page].Select(l=>l.Text)),"实际渲染无缺字 "+id);
                for(int i=0;i<parts.Length;i++){
                    var icon=parts[i];
                    if(icon.Kind!=ForecastPanel.Buff)continue;
                    var text=parts[i+1];var label=labels[count++];
                    Check(icon.Value==label.Groups[1].Value&&text.Value==label.Groups[2].Value&&
                        text.Kind==ForecastPanel.Body&&icon.Y==text.Y&&text.X-text.W/2>=icon.X+icon.W/2&&
                        text.X-text.W/2<=icon.X+icon.W/2+4&&icon.Rgb==0xffffff,"状态图标与名称同行 "+id);
                }
            }
            Check(count==labels.Count,"图标数 "+id);
            if(K.Get(id)!=null)Check(count>0,"皇帝技能必须带状态图标 "+id);
        }
        static object[] Sheets(int id,int side){
            if(!books.TryGetValue(id,out var b))return new object[0];
            return Enumerable.Range(0,b.Pages.Count).Select(i=>(object)b.Render(side,i)).ToArray();
        }
        static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);checks++;}
        static ClashPower Guide(int id,string name)=>new ClashPower(name,R.BasePower(id),
            R.FacePower(id,R.Mang(id),0),R.Segments(id),90,R.Ego(id)?ClashCoin.Red:ClashCoin.Normal);
        static ClashPower Foe(int id){
            var m=K.Get(id);
            return new ClashPower(m.Name,m.Power,m.Face,m.Count,50,(ClashCoin)(int)m.Coin,antiRed:m.AntiRed);
        }
        static object Row(ForecastCard c,int ally,int enemy,int bonus,int foeBonus){
            var parts=ForecastPanel.Make(c,ally,enemy,bonus,foeBonus,"").Parts;
            Check(parts.FindAll(p=>p.Kind==ForecastPanel.Left).Count==1&&parts.FindAll(p=>p.Kind==ForecastPanel.Right).Count==1,"悬停只出现一组");
            Check(parts.Exists(p=>p.Value==c.Verdict)&&parts.Exists(p=>p.Value==c.Label),"胜率与当前角色");
            Check(parts.Count(p=>p.Kind==ForecastPanel.Block&&p.H==299)==2,"两侧正文框等高");
            Check(!parts.Exists(p=>p.Kind==ForecastPanel.Text&&(Math.Abs(p.X)+p.W/2>960||p.Y>520)),"预览留在顶部");
            Check(parts.FindAll(p=>p.Kind>=4&&p.Kind<=6).Count==c.Ally.Count+c.Enemy.Count,"硬币逐枚排列");
            Check(parts.FindAll(p=>p.Kind==11).Count==2,"双方攻击容量各有单独图标");
            Check(!parts.Exists(p=>(p.Kind>=4&&p.Kind<=6||p.Kind==11)&&p.Rgb!=0xffffff),"四枚原图不染色");
            return new{Ally=ally,Enemy=enemy,Parts=parts,Left=Sheets(ally,-1),Right=Sheets(enemy,1),
                LeftTerms=Details(ally,-1),RightTerms=Details(enemy,1),Seconds=ForecastPages.Seconds};
        }
        public static object[] Run(){
            var fallback=new ForecastTerms(K.March,books[K.March],null,i=>states[i]);
            Check(fallback.Count==1&&fallback.Render(1,0).Any(p=>p.Value==states[K.Swarm].name),"缺少关联时仍可从原文识别，重复状态合并");
            var broken=new ForecastTerms(K.March,books[K.March],new[]{K.Swarm},_=>default);
            Check(broken.Count==1&&broken.Render(1,0).Any(p=>p.Value=="攻击害虫【蜚蠊】"),"缺表保留简述");
            var phases=new ForecastTerms(0,null,new[]{R.Blind},i=>states[i]);
            Check(phases.Count>1&&phases.Render(1,0).Any(p=>p.Value=="103")&&phases.Render(1,phases.Count).Any(p=>p.Value==states[R.Blind].name),"长状态单独分页，内联流血不再递归展开");
            const string guide="当前  ·  维吉里乌斯", player="试接  ·  调查员";
            var slash=Guide(R.Slash,"望血斩");
            var ordinary=new ClashPower("近战攻击",10,10,1,80);
            var cut=Foe(K.Sever);
            var a=new ForecastCard(guide,slash,cut);
            var b=new ForecastCard(player,ordinary,cut);
            var c=new ForecastCard(guide,Guide(R.Drown,"溺死于血中"),Foe(K.March));
            var d=new ForecastCard(player,ordinary,Foe(K.March));
            var heart=Foe(K.Heart);
            var funeral=Guide(R.Funeral,"为死去的血魔举办的葬礼");
            var penalty=K.Penalty(25,K.Half);
            var e=new ForecastCard(guide,funeral,heart.Adjusted(-penalty.Clash-penalty.Power));
            Check(a.Percent=="0%"&&a.Verdict=="绝对劣势","三红遇截除");
            Check(b.Chance>a.Chance&&b.Ally.Adjusted(2).Low(cut)==12,"普通币与 DB");
            Check(c.Verdict=="绝对优势"&&d.Verdict=="绝对劣势","对同一招的胜率差异");
            Check(e.Chance>ClashForecast.WinChance(funeral,heart),"皇帝低理智");
            Check(ForecastCard.Range(cut,slash)=="72–88"&&ForecastCard.Range(cut,ordinary)=="12–28","反红区间");
            Check(ForecastPanel.Make(a,R.Slash,K.Sever,0,0,"").Parts.Exists(p=>p.Value?.EndsWith("+60")==true)
                &&ForecastPanel.Make(b,0,K.Sever,0,0,"").Parts.Exists(p=>p.Value?.EndsWith("+0")==true),"红币与普通币");
            Check(books[K.Heart].Pages[0][0].Text=="[不可改变拼点目标]"&&books[K.Heart].Pages[0][0].Mark
                &&!books[K.Heart].Source.Contains("护盾")&&!books[K.Heart].Source.Contains("葬礼"),"心脏首行只突出锁定规则");
            Check(books[K.Guard].Source.Contains("减半"),"未拼盾仍提示减伤");
            Check(books[887481].Source.Contains("试战"),"试战独立说明");
            Check(books[R.Funeral].Pages.Count>1&&books[R.Funeral].Source.Contains("Ⅴ"),"葬礼分段");
            Check(books[K.Sever].Render(1,0).Any(p=>p.H==2&&p.Rgb==0xff5148),"原文重点下划线");
            Check(books[K.Sever].Pages[0].Any(l=>l.Text.Contains("基础威力+20")),"重点数值不分行");
            Check(books[K.March].Pages[0].Any(l=>l.Text.Contains("伤害+10%")),"百分比不分行");
            Check(books[K.March].Pages[0].Any(l=>l.Text.Contains("另施加2层攻击害虫【蜚蠊】")),"行军状态同行");
            Check(books[-1].Pages[0][1].Text=="攻击害虫。","行尾状态整体移到下一行");
            Check(new ForecastCard(player,ordinary.Adjusted(0,1),cut).Chance<b.Chance,"麻痹失去币值");
            var styles=new BusProfile();SkillStyles.Register(styles);
            Check(styles.SkillColors.Count==0&&styles.SkillSins.Count==20,"只登记罪孽");
            Check(!styles.Skills.ContainsKey(K.Guard)&&styles.Skills.Count==18,"盾不登记为攻击");
            styles.SkillColors[123]=new Color32(182,76,30,255);
            BusApi.Snapshot(styles);
            Check(ForecastPanel.Accent(123)==0xb64c1e&&BusApi.TrySkillSin(123,out var manual)&&manual==SkillSin.Lust,"手填色与罪孽");
            Check(ForecastPanel.Accent(0)==0xb38455&&!BusApi.TrySkillSin(0,out _),"未登记的默认外观");
            var headings=ForecastPanel.Make(e,R.Funeral,K.Heart,0,0,"").Parts;
            Check(headings.Count(p=>p.Warning>0)==1&&headings.Any(p=>p.HeadingId==R.Funeral&&p.Warning==3),"同为红币的葬礼和心脏警告独立");
            Check(BusApi.TrySkillSin(887481,out var trial)&&trial==SkillSin.Lust,"试战拳");
            SkillSin[] sins={SkillSin.Lust,SkillSin.Lust,SkillSin.Gluttony,SkillSin.Envy,SkillSin.Gloom,SkillSin.Sloth,SkillSin.Gluttony,SkillSin.Gluttony,SkillSin.Pride,SkillSin.Normal};
            int Color(SkillSin sin){var color=BusApi.SinColor(sin);return color.r<<16|color.g<<8|color.b;}
            foreach(var m in K.Moves){
                Check(books[m.Id].Source.Length>0,"十招使用原说明");
                Check(BusApi.TrySkillSin(m.Id,out var sin)&&sin==sins[m.Id-K.Fist]&&ForecastPanel.Accent(m.Id)==Color(sin),"皇帝罪孽颜色");
                for(int id=R.First;id<=R.Funeral;id++){
                    Check(ForecastPanel.Accent(id)==Color(SkillSin.Wrath)&&styles.Skills[id]==(R.Tier(id)==1?0:R.Tier(id)),"维导九招暴怒与原有警告");
                    Row(new ForecastCard(guide,Guide(id,"测"),Foe(m.Id)),id,m.Id,0,0);
                }
            }
            var guard=ForecastPanel.Make(null,0,K.Guard,-1,-1,"定向防御",Foe(K.Guard)).Parts;
            Check(guard.All(p=>p.Warning==0),"常规盾无警告");
            Check(!guard.Exists(p=>p.Kind==ForecastPanel.Left||p.Kind==3||p.Value?.StartsWith("拼赢 ")==true),"空盾单侧，无碰撞和胜率");
            foreach(int id in new[]{K.Feast,K.Sever,K.Banquet}){
                var foe=Foe(id);
                Check(foe.Low(slash)==foe.Low(ordinary)+3*foe.AntiRed,"三种绿币独立加成");
            }
            int[] bands={0,0,1,2,2,2,3,4,4};int i=0;
            foreach(double n in new[]{0,.1,.11,.4,.5,.6,.89,.9,1})Check(ForecastCard.Rank(n)==bands[i++],"档位边界");
            Console.WriteLine("胜率卡片通过 "+checks+" 项。截除 "+a.Percent+" / "+b.Percent+"，行军 "+c.Percent+" / "+d.Percent+"，低理智心脏 "+e.Percent);
            int Bonus(int id)=>50+R.Percent(id,R.SelfBlood(id),0,1,R.Mang(id));
            return new[]{Row(a,R.Slash,K.Sever,Bonus(R.Slash),0),Row(b,0,K.Sever,-1,0),
                Row(c,R.Drown,K.March,Bonus(R.Drown),0),Row(e,R.Funeral,K.Heart,Bonus(R.Funeral),0)};
        }
    }
}
'@
Add-Type -TypeDefinition $code
$words=Get-Content -Raw -Encoding utf8 -LiteralPath "$Stage/resource/skills/words.json"|ConvertFrom-Json -AsHashtable
# 103、104 的原版词条仅客户端可查，离线取简述。其余名称和说明直接读对应状态表。
[Vergil945.ForecastCases]::State(103,"流血","触发时按层数造成流血伤害，随后减少1层。")
[Vergil945.ForecastCases]::State(104,"燃烧","燃烧上限为5层。")
foreach($folder in $Stage,$bus){
    foreach($file in Get-ChildItem -LiteralPath "$folder/Project_Depersonal/Assets/Resources/Config/Game/Buff" -Filter '*.txt'){
        $buff=(Get-Content -Raw -Encoding utf8 -LiteralPath $file.FullName|ConvertFrom-Json).Data.value
        [Vergil945.ForecastCases]::State($buff.Id,$buff.Name.InputText,$buff.Des.InputText)
    }
}
[Vergil945.ForecastCases]::Read(-1,("甲"*14+"[[buff:887436]]<color=#F49250>攻击害虫</color>。"))
foreach($id in (887401..887409)+(887451..887460)+@(887419,887481)){
    # 独立试战技能不由 skills.cjs 生成。
    $source=if($id -eq 887481){$mod}else{$Stage}
    $skill=(Get-Content -Raw -Encoding utf8 -LiteralPath "$source/Project_Depersonal/Assets/Resources/Config/Game/BattleSkill/$id.txt"|ConvertFrom-Json).Data.value
    if($skill.Description.TarKey){
        $pair=$words[$skill.Description.TarKey]
        if($pair[0] -cne $skill.Description.InputText){throw "中文原文不一致 $id"}
        [Vergil945.ForecastCases]::Read($id,$pair[1])
        [Vergil945.ForecastCases]::Link($id,[int[]]$skill.BuffsLink)
    }
    [Vergil945.ForecastCases]::Read($id,$skill.Description.InputText)
    [Vergil945.ForecastCases]::Link($id,[int[]]$skill.BuffsLink)
}
$rows=[Vergil945.ForecastCases]::Run()
if($Sample){
    ConvertTo-Json -InputObject $rows -Depth 10|Set-Content -LiteralPath $Sample -Encoding utf8NoBOM
}
