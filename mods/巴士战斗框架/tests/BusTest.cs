using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using BepInEx;
using Game;
using MOD;
using GamePlayEvent;
using UnityEngine;
using HarmonyLib;
using BusCombat;

// 仅供开发时后台测试。构建脚本把它编译到 temp。
[BepInPlugin("ttrpg.test.bus1212","Bus combat local smoke","0.0.1")]
[BepInDependency(BusPlugin.Id)]
[BepInDependency("ttrpg.rien.partner", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("ttrpg.valenna-battle", BepInDependency.DependencyFlags.SoftDependency)]
public class BusTest : BaseUnityPlugin
{
    string dir;
    void Note(string s)=>File.AppendAllText(Path.Combine(dir,"结果.log"),s+"\n");
    void Assert(bool pass,string msg){if(!pass)throw new Exception(msg);}
    void Awake(){
        if(!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-statusCheck1212"))return;
        dir=Environment.GetEnvironmentVariable("RIEN_CHECK_DIR");
        if(String.IsNullOrEmpty(dir) || !Directory.Exists(dir))return;
        try{
            Note("测试开始，游戏插件已完成初始化");
            Assert(Sinking.Loss(0)==0 && Sinking.Loss(1)==1 && Sinking.Loss(10)==3 && Sinking.Loss(11)==4 && Sinking.Loss(15)==5,"沉沦阈值");
            Note("骰段测试 "+RuleChecks.Run());
            Assert(SkillRules.CanFollowThrough(EDiceResult.Fail,true,true) && !SkillRules.CanFollowThrough(EDiceResult.Fail,false,true) &&
                !SkillRules.CanFollowThrough(EDiceResult.Fail,true,true,true), "对抗与闪避");
            Assert(SkillRules.CanSupplement(true,true,false,false,true) && !SkillRules.CanSupplement(true,true,true,false,true) &&
                !SkillRules.CanSupplement(true,true,false,true,true), "补充闪避");
            Note("同场模组 "+string.Join(" ",BepInEx.Bootstrap.Chainloader.PluginInfos.Keys.Where(id=>id=="ttrpg.valenna-battle"||id=="ttrpg.rien.partner"||id=="codex.depersonal.custombattlebg")));
            var path=Path.Combine(Environment.GetEnvironmentVariable("BUS_ROOT"),"Project_Depersonal","Assets","Resources","Config");
            var map=GameHelper.ESLoad<ResourceReferenceConfigure>("ResourceReferenceConfigure",Path.Combine(path,"InternalConfigure.txt")).ResourceMap[1007];
            int png=0;
            foreach(int i in Enumerable.Range(BattleStatus.TremorId,BattleStatus.LastId-BattleStatus.TremorId+1)){
                string rel="Game/Buff/"+i+".txt";
                var data=GameHelper.ESLoad<BaseSheetData>("Data",Path.Combine(path,rel)) as BuffTableData;
                Assert(data?.Id==i,"重复或丢失 "+i);
                if (i == BattleStatus.SteadfastId)
                    Assert(data.Name.InputText == "坚守" && data.MaxLayer == 1 &&
                        data.IconPathReference.Key == "bus97264_protection", "坚守表或守护图标引用异常");
                Note(i+" "+data.Name.InputText+" "+data.IconPathReference.Key);

                var icon=map.Single(t=>t.Key==data.IconPathReference.Key);
                Assert(icon.Key.StartsWith("bus97264_"),"图标重复 "+i);
                var tex=new Texture2D(2,2);
                Assert(ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(path,"..","..",icon.Path+icon.Ext))),"PNG "+i);
                UnityEngine.Object.Destroy(tex);png++;
            }
            Note("Unity 加载 "+png+" 个注册图标");
            var asm=typeof(BattleStatus).Assembly;
            Type T(string s)=>asm.GetType("BusCombat."+s,true);
            int Run(string n,string m,params object[] args)=>(int)T(n).GetMethod(m,BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,args);
            int tested=0;
            for(int layers=1;layers<51;layers++){
                int cost=layers<5?0:Math.Min(3,layers/3);
                Assert(Run("Tremor","BurstExtraCost",layers)==cost,"额外消耗");
                foreach(int will in new[]{0,1,20,70,100}){
                    int gain=(layers+1)/2;
                    if(cost>0)gain=(gain*5+3)/4;
                    Assert(Run("Tremor","BurstStaggerGain",layers,will,cost>0)==(will==0?0:Math.Min(gain,Math.Max(1,will/3))),"混乱值");
                    tested++;
                }
                foreach(int burn in new[]{0,1,4,40}){
                    Assert(Run("Tremor","ScorchBurstDamage",layers,burn,cost>0)==(layers+burn)*(cost>0?5:4)/8,"灼热");
                    tested++;
                }
                foreach(bool high in new[]{false,true}){
                    Assert(Run("Poise","Boost",layers,high)==(layers*(high?14:12)+5)/10,"暴击");
                    tested++;
                }
            }
            Note("数值通过 "+tested);
            var reg = new BusProfile();
            reg.Skills[42]=3; reg.Traits[42]=2;
            reg.LockPartnerMythicalItem(7, 81);
            reg.LockPartnerMythicalItem(7, 82);
            var deck = new Deck().Add(1,4).Add(2,3).Add(3,2);
            reg.Hands[7]=deck;
            using (BusApi.Register("test", reg))
            {
                reg.Skills.Clear();
                reg.LockPartnerMythicalItem(7, 83);
                Assert(BusApi.IsPartnerMythicalItemLocked(7, 81) && BusApi.IsPartnerMythicalItemLocked(7, 82)
                    && !BusApi.IsPartnerMythicalItemLocked(8, 81) && !BusApi.IsPartnerMythicalItemLocked(7, 83),
                    "伙伴固定投影按角色和物品配对，并在注册时复制");
                Assert(BusApi.SkillLevel(42)==3 && BusApi.TraitLevel(42)==2,"配置快照");
                var bad=new BusProfile();
                bad.Skills[96]=2; bad.Traits[42]=3;
                bool refused=false;
                try{BusApi.Register("dup",bad);}catch(ArgumentException){refused=true;}
                Assert(refused && BusApi.SkillLevel(96)==0, "原子拒绝重复 ID");
            }
            Assert(BusApi.SkillLevel(42)==0 && BusApi.TraitLevel(42)==0,"注销");
            Assert(!BusApi.IsPartnerMythicalItemLocked(7, 81),"注销伙伴固定投影");
            var hand=new HandState(deck,123);
            var cards=new List<int>();
            for(int i=1;i<=3;i++){
                hand.BeginRound(i);
                for(int j=0;j<3;j++){
                    cards.Add(hand.SkillId(j));
                    Assert(hand.Spend(j) && !hand.Spend(j),"耗牌");
                    hand.BeginRound(i);
                    Assert(hand.IsSpent(j),"同回合重开菜单");
                }
            }
            Assert(cards.Count(i=>i==1)==4 && cards.Count(i=>i==2)==3 && cards.Count(i=>i==3)==2,"抽牌比例");
            deck.Pick=(round,index,pool)=>0;
            hand=new HandState(deck);
            hand.BeginRound(1);
            hand.Spend(0);hand.BeginRound(2);hand.Spend(0);hand.BeginRound(3);
            Assert(hand.SkillId(0)==2 && hand.SkillId(1)==1 && hand.SkillId(2)==1,"保留手牌和自定义抽取");
            Note("注册、冲突回滚、卸载、手牌通过");
            var patches=Harmony.GetAllPatchedMethods().SelectMany(m=>{var p=Harmony.GetPatchInfo(m);return p.Prefixes.Concat(p.Postfixes).Concat(p.Transpilers).Concat(p.Finalizers);})
               .Where(p=>p.PatchMethod?.DeclaringType?.Namespace=="BusCombat").ToList();
            var groups=patches.GroupBy(p=>p.PatchMethod.DeclaringType.FullName).ToList();
            var expected=asm.GetTypes().Where(t=>t.Namespace=="BusCombat"&&t.IsDefined(typeof(HarmonyPatch),false)).ToList();
            bool shared = AccessTools.Field(typeof(NextRoundBuffs),"Shared").GetValue(null) != null;
            foreach(Type t in expected) Assert(t.Name.Contains("Extra") || (shared && t.DeclaringType == typeof(NextRoundBuffs))
                || groups.Any(g=>g.Key==t.FullName),"未挂补丁 "+t);
            Note(shared ? "下回合共用前置队列" : "下回合使用框架自身队列");
            Assert(patches.All(p=>p.owner==BusPlugin.Id),"重复挂载");
            Note("补丁组 "+groups.Count+" 挂载点 "+patches.Count);
            foreach(var name in new[]{"TremorBurstIcon","ScorchBurstIcon","SinkingIcon","RuptureIcon","StaggerBadge","StaggerNib"})
                Assert((Sprite)T("BurstArt").GetProperty(name,BindingFlags.Static|BindingFlags.NonPublic).GetValue(null)!=null,name);
            foreach(string key in new[]{"danger_2","danger_3","warning_2","warning_3","stage_I","stage_II","stage_III","stage_IV","stage_V"})
                Assert((Sprite)T("BurstArt").GetMethod("Get",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{key})!=null,key);
            var host=new GameObject("TestLabel", typeof(RectTransform),typeof(UnityEngine.UI.Text));
            try{
                var label=host.GetComponent<UnityEngine.UI.Text>();
                label.font=Font.CreateDynamicFontFromOSFont("Arial",16);
                label.text="[[stage:II]] Test"; BusApi.Decorate(label);
                Assert(!label.text.Contains("[[") && label.text.Contains("Test"),"内嵌标记");
                label.text="Other";
                host.SendMessage("LateUpdate");
                Assert(label.text=="Other","文字复用");
            }finally{UnityEngine.Object.Destroy(host);}
            var clip=CombatClip.Read(File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("BUS_ROOT"),"examples","cross.vfx.json")));
            Assert(clip.layers.Length==9 && clip.hits.Length==1 && clip.steps.Length==7,"轨道读入");
            Assert(clip.Sample(.36f).reach>1 && clip.Sample(.7f).face==-1 &&
                Math.Abs(clip.Sample(.79f).reach)<.001f,"穿身和瞬移");
            var go=new GameObject("ActorTest",typeof(SpriteRenderer));
            try
            {
                var body=go.GetComponent<SpriteRenderer>();
                Type renderer=T("ClipRenderer");
                using(var test=(IDisposable)Activator.CreateInstance(renderer,BindingFlags.Instance|BindingFlags.NonPublic,null,
                    new object[]{clip,new Playback(),body,body},null))
                {
                    var paint=renderer.GetMethod("Paint",BindingFlags.Instance|BindingFlags.NonPublic);
                    var draws=(SpriteRenderer[])renderer.GetField("_layers",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(test);
                    foreach(int side in new[]{-1,1})
                    {
                        int lit=0;
                        for(int i=0;i<=36;i++)
                        {
                            float t=i/30f;
                            Vector3 forward=Vector3.right*side;
                            var pose=clip.Sample(t);
                            paint.Invoke(test,new object[]{t,forward*(pose.reach*320+pose.x)+Vector3.up*pose.y,forward*320,
                                forward*160,forward,Vector3.up,184f});
                            if(i==10) Assert(!draws[2].enabled,"第10帧提前亮起");
                            if(i==11)
                            {
                                lit=draws.Count(x=>x.enabled && x.sprite!=null);
                                Assert(Math.Abs(draws[2].transform.position.x-320*side)<.01f,"目标锚点 "+draws[2].transform.position+" "+clip.layers[2].start+" "+t);
                                Assert(draws[1].sortingOrder>body.sortingOrder && draws[0].sortingOrder<body.sortingOrder,"前后层");
                            }
                        }
                        Assert(lit>=3 && draws.All(x=>!x.enabled),"命中层和残留检查");
                    }
                }
            } finally { UnityEngine.Object.Destroy(go); }
            Note("浏览器工程在 Unity 双向采样 74 帧通过");
            var other=asm.GetReferencedAssemblies().Where(a=>a.Name.Contains("Valenna")||a.Name.Contains("CustomBattle")||a.Name.Contains("Rien")).ToArray();
            Assert(other.Length==0,"框架存在角色或背景依赖");
            Note("框架引用清单 "+string.Join(",",asm.GetReferencedAssemblies().Select(a=>a.Name)));
            BusMechanics.Run(Note);
            Note("PASS");
        }catch(Exception ex){Note("异常 "+ex);}
        finally{Application.Quit();}
    }
}
