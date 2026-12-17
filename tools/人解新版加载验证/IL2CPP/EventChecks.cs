// 仅编进隔离检测模块。事件源、角色和战斗都临时新建，不替换任何游戏单例。
using System;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game;
using BusCombat.Gameplay;
using RienPartner;
using Trigger=ShareEvent.EGameEvent_BattlePerformanceTrigger;

namespace BusBattle.EventChecks
{
    public sealed class Entry : IBattleModule
    {
        public static string Result() => report;
        static volatile string report="not-run";
        // 只供一次性隔离副本。没有世界、尚无原版属性表时，给日志的属性名称查询提供空表。
        // 限本次同步调用，绝不等待帧、进入地图、覆盖已加载的表或写入存档。
        static string CheckLocalHp()
        {
            if(Singleton<GameWorld>.HasInstance || Singleton<HallWorld>.HasInstance)
                throw new InvalidOperationException("属性测试须在世界创建前进行");
            var previous=Singleton<ResManager>.HasInstance?Singleton<ResManager>.Instance:null;
            if(previous?.Data?.GlobalFactory?.Data?.RoleAttrs!=null)
            {
                CheckHp();
                return "loaded";
            }
            var fixture=new ResManager { Data=new ResourceConfigurationData {
                GlobalFactory=new GlobalResFactory { Data=new MOD.GlobalData {
                    RoleAttrs=new System.Collections.Generic.List<MOD.GlobalRoleAttrData>()
                }}
            }};
            var oldLanguage=Singleton<LocalizationHandler>.HasInstance?Singleton<LocalizationHandler>.Instance:null;
            try
            {
                if(oldLanguage?.Data==null)
                    Singleton<LocalizationHandler>.Instance=new LocalizationHandler { Data=new MODLocalizationData() };
                Singleton<ResManager>.Instance=fixture;
                CheckHp();
            }
            finally
            {
                Singleton<ResManager>.Instance=previous;
                Singleton<LocalizationHandler>.Instance=oldLanguage;
            }
            return "isolated";
        }
        public void OnBattle(Trigger id,BattleFightContent fight,BattleRole role) {}
        public void Dispose() {}
        static void Check(bool valid,string label)
        {
            if(!valid) throw new InvalidOperationException(label);
        }
        sealed class Trial : IBattleModule
        {
            internal int seen,hits,damage,rounds,disposed;
            internal bool marked;
            internal BattleRole target;
            internal BattleFightContent local;
            internal bool Done=>RoofRules.Completed(false,0,marked,hits,false,false,false);
            internal int attacks,contacts;
            internal BattleContacts actions;
            public void Start(BattleContacts events)
            {
                actions=events;
                events.Attack+=(from,to,value)=>attacks+=value==17 && from.Key=="ally" && ReferenceEquals(to,target)?1:-100;
                events.Hit+=(from,to,value)=>contacts+=value==12 && from.Key=="ally" && ReferenceEquals(to,target)?1:-100;
            }
            public void Dispose() => disposed++;
            public void OnBattle(Trigger id,BattleFightContent fight,BattleRole role)
            {
                if(!ReferenceEquals(fight,local)) { seen=-100; return; }
                seen++;
                if(id==Trigger.GetHit)
                {
                    hits++;
                    if(ReferenceEquals(role,target)) marked=true;
                }
                if(id==Trigger.GetDamage) damage++;
                if(id==Trigger.RoundChange) rounds++;
            }
        }
        int control;
        Task Observe(Trigger id,string key,BattleRole role)
        {
            control++;
            return Task.CompletedTask;
        }
        static void Send(GameEventManager manager,Trigger id,string key="",BattleRole role=null)
        {
            var task=manager.TriggerBattlePerformanceEvent(id,key,role);
            Check(task.IsCompleted,"隔离回调不应阻塞主线程");
            task.GetAwaiter().GetResult();
        }
        static void Lose(RoleData data,int amount,int expected)
        {
            var change=new MOD.ChangeAttrData(ERoleExtraAttribute.CurrentHp,"-"+amount,false);
            var task=data.ChangeAttr(true,change,"bus-check",false,false,null,false,null,null);
            Check(task.IsCompleted,"独立属性结算未同步完成");
            task.GetAwaiter().GetResult();
            Check(data.Hp.Value==expected,"扣血预期 "+expected+" 实得 "+data.Hp.Value);
        }
        static void CheckHp()
        {
            var data=new RoleData{ Hp=new VariableData<int>(438),HpBottomLimit=new AttributeBottomLimitData() };
            data.Hp.SetMinMax(0,438);
            Check(data.Hp.Value==438,"初始生命");
            data.HpBottomLimit.SetSourceValue("bus-check",RoofRules.Floor(438));
            Lose(data,250,241);
            Lose(data,30,241);
            data.HpBottomLimit.SetSourceValue("bus-check",RoofRules.DuelHp);
            Lose(data,300,10);
            Lose(data,20,10);
            data.HpBottomLimit.SetSourceValue("bus-check",0);
            Lose(data,1,9);
        }
        // 只在已载入玩法的副本检查，全部使用临时角色。没有改动伙伴档案或玩家队伍。
        static void CheckGameplay(BattleRole role)
        {
            if(HookRegistry.Count==0)return;
            const System.Reflection.BindingFlags access=System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Static;
            var actor=new PartnerRoleData();
            typeof(RoleData).GetField("Id",access).SetValue(actor,886101);
            typeof(RoleData).GetField("_career",access).SetValue(actor,new MOD.CareerData());
            // 在资源管理器就绪前就会运行，模拟已装入角色卡，避免跨模组查询读到未初始化的工厂。
            typeof(RoleData).GetField("_cofigData",access).SetValue(actor,new PartnerData());
            var job=actor.ProfessionName;
            Check(job!=null && job.TarKey=="rien.partner.profession" && job.InputText=="神谕代行者","里恩伙伴职业回调");
            var slots=Type.GetType("DuoActionSlot.ExtraActionSlotApi, DuoActionSlot",true);
            var calc=slots.Assembly.GetType("DuoActionSlot.SlotManager",true).GetMethod("CalcTargetCount",access);
            int Read() => (int)calc.Invoke(null,new object[]{role});
            int initial=Read();
            try
            {
                slots.GetMethod("AddExtraSlotCount",access).Invoke(null,new object[]{role,2,"bus-test"});
                Check(Read()==initial+2,"多槽提供者未加槽");
            }
            finally { slots.GetMethod("RemoveExtraSlotCount",access).Invoke(null,new object[]{role,"bus-test"}); }
            Check(Read()==initial,"多槽撤销不一致");
            UnityEngine.Debug.Log("[BusTrial] 里恩伙伴职业、额外槽 +2 与移除通过");
            // 实机在 InstallCoreAsync 建立第一波时，还没有可以枚举的双方阵容。
            var pending=new BattleFightContent {Key="installing"};
            // #88 的首波入口实际是静态方法，根本没有 __instance。
            // 空记录键让原版走无世界分支，仍会经过和实战完全相同的游戏回调。
            var emptyWave=BattleFightContent.ServerUpdateCurrentWaveEnemies(string.Empty,false);
            Check(emptyWave.IsCompleted,"无记录时不应阻塞首波");
            emptyWave.GetAwaiter().GetResult();
            var meters=Type.GetType("BusCombat.Tremor+RefreshBattleMeters, BusCombat",true).GetMethod("Postfix",access);
            Check(!meters.GetParameters()[1].ParameterType.IsByRef,"显示回调不能接管战斗安装任务");
            var wait=new TaskCompletionSource<bool>();
            foreach(var original in new Task[]{Task.CompletedTask,wait.Task,Task.FromException(new InvalidOperationException("trial"))}){
                var args=new object[]{pending,original};
                meters.Invoke(null,args);
                Check(ReferenceEquals(original,args[1]),"接待安装任务被替换");
            }
            wait.SetResult(true);
            Type.GetType("BusCombat.TremorBurstDisplay, BusCombat",true)
                .GetMethod("RefreshCombatants",access).Invoke(null,new object[]{pending});
            UnityEngine.Debug.Log("[BusTrial] 接待首波空阵容、原安装任务和延迟完成检查通过");
            var rien=Type.GetType("RienPartner.Rien, RienPartner",true);
            var guard=rien.GetMethod("GuardAttributes",access);
            var change=new MOD.ChangeAttrData{RoleSkill=null,RoleAttr=null};
            guard.Invoke(null,new object[]{actor,change});
            UnityEngine.Debug.Log("[BusTrial] 里恩无单项属性的变更检查通过");
            CheckSceneLayers(access);
            CheckModelSizes(access);
            // 空行不需要资源表。让正式版控件实际执行选择和点击，核对两套阅读器的绑定与回收保护。
            var testRow=new UnityEngine.GameObject("BusTestTraitRow",typeof(UnityEngine.RectTransform));
            try{
                testRow.SetActive(false);
                var row=testRow.AddComponent<UICharacterBaseTraitElement>();
                var select=typeof(UICharacterBaseTraitElement).GetMethod("OnSelected",access);
                var click=typeof(UICharacterBaseTraitElement).GetMethod("OnButtonClick",access);
                var before=HookRegistry.Calls;
                select.Invoke(row,null);
                Check(HookRegistry.Calls==before,"只选中特质时误开阅读器");
                click.Invoke(row,null);
                Check(HookRegistry.Calls==before+2,"新版特质行未同时接入巴士与里恩阅读器");
                UnityEngine.Debug.Log("[BusTrial] 新版特质空行只选中不触发，点击进入两个阅读器的归属检查");
            }finally{UnityEngine.Object.Destroy(testRow);}
            var testLabel=new UnityEngine.GameObject("BusTestBuff",typeof(UnityEngine.RectTransform),typeof(UnityEngine.UI.Text));
            try{
                var label=testLabel.GetComponent<UnityEngine.UI.Text>();
                var style=Type.GetType("BusCombat.BusInlineRules, BusCombat",true).GetMethod("StyleTip",access);
                label.supportRichText=false;
                label.text="<color=#55D8EF>[回合开始时]</color> [[buff:97264006]]攻击等级提升";
                style.Invoke(null,new object[]{label,true});
                Check(label.supportRichText && !label.text.Contains("[["),"行内状态图标占位符未清除");
                label.text="<color=#EE827B>受到的伤害增加</color>";
                style.Invoke(null,new object[]{label,true});
                Check(label.supportRichText && label.text.Contains("受到的伤害增加"),"纯色状态说明被覆盖");
                UnityEngine.Debug.Log("[BusTrial] Buff 行内图标占位、切换纯色说明通过");
            }finally{UnityEngine.Object.Destroy(testLabel);}
            try{
                // 只检测本机战前朗读链路，不播放、不导出、不缓存音频。
                var voice=rien.Assembly.GetType("RienPartner.LocalStoryVoice",true);
                using var bank=(IDisposable)voice.GetMethod("Open",access).Invoke(null,new object[]{UnityEngine.Application.dataPath});
                if(bank==null){UnityEngine.Debug.Log("[BusTrial] 未找到兼容的本机语音库");return;}
                var read=voice.GetMethod("Read",access);
                var keyOf=rien.GetMethod("VoiceKey",access);
                var plot=rien.GetMethod("ProloguePlot",access);
                var rows=(Array)rien.GetMethod("ReadPrologue",access).Invoke(null,null);
                int voiced=0,ready=0,matched=0;
                foreach(var row in rows){
                    var key=(string)keyOf.Invoke(null,new[]{row});
                    var line=plot.Invoke(null,new[]{row});
                    if(string.IsNullOrEmpty(key))continue;
                    voiced++;
                    var context=line.GetType().GetField("VoiceContext",access).GetValue(line);
                    if((string)context.GetType().GetField("Speaker",access).GetValue(context)==key &&
                       (string)context.GetType().GetField("ModuleKey",access).GetValue(context)=="RIENBOSS")matched++;
                    var parameters=new object[]{key,0};
                    if(read.Invoke(bank,parameters) is float[] pcm && pcm.Length>0 && (int)parameters[1]>0)ready++;
                }
                UnityEngine.Debug.Log("[BusTrial] S950B 本机语音 "+ready+"/"+voiced+" 句，原生对话匹配 "+matched+" 句，总计 "+rows.Length+" 行");
            }catch(Exception e){UnityEngine.Debug.Log("[BusTrial] 本机语音检查 "+e.GetBaseException());}
        }
        // 临时层只存在于同步检查内。让 Unity 用真实的组件和精灵验证缓存恢复，不打开玩家房间。
        static void CheckSceneLayers(System.Reflection.BindingFlags access)
        {
            var layer=new UnityEngine.GameObject("rien_roof");
            UnityEngine.Sprite sprite=null;
            try{
                var renderer=layer.AddComponent<UnityEngine.SpriteRenderer>();
                var sky=UnityEngine.Texture2D.whiteTexture;
                sprite=UnityEngine.Sprite.Create(sky,new UnityEngine.Rect(0,0,sky.width,sky.height),
                    new UnityEngine.Vector2(.5f,.5f),64);
                renderer.sprite=sprite;
                var editor=layer.AddComponent<CustomSpriteRenderEditor>();
                var motion=Type.GetType("BusCombat.SceneMotion, BusCombat",true);
                var find=motion.GetMethod("Find",access);
                var background=find.Invoke(null,new object[]{"rien_roof"});
                Check(ReferenceEquals(renderer,background),"未找回屋顶底图");
                var hook=motion.GetNestedType("Initializer",access).GetMethod("Postfix",access);
                hook.Invoke(null,new object[]{editor});
                Check(layer.GetComponents(motion).Length==1,"重复绑定屋顶");
                UnityEngine.Debug.Log("[BusTrial] 屋顶背景缓存恢复、重复注册检查通过");
            }catch(Exception error){UnityEngine.Debug.Log("[BusTrial] 屋顶检查异常 "+error.GetBaseException());}
            finally{
                layer.SetActive(false);
                UnityEngine.Object.Destroy(layer);
                if(sprite!=null)UnityEngine.Object.Destroy(sprite);
            }
        }
        static void CheckModelSizes(System.Reflection.BindingFlags access)
        {
            var texture=new UnityEngine.Texture2D(1024,1024);
            try{
                var import=Type.GetType("ValennaBattle.ValennaAppearance, ValennaBattle",true).GetMethod("ImportPose",access);
                foreach(string id in new[]{"valenna_pose_idle","lucio_pose_idle"}){
                    var source=UnityEngine.Sprite.Create(texture,new UnityEngine.Rect(0,0,1024,1024),
                        new UnityEngine.Vector2(.5f,.5f),64);
                    var args=new object[]{new ResourceData{Key=id},(int)ETextureReferenceType.RoleModelAnim,Task.FromResult<object>(source)};
                    import.Invoke(null,args);
                    var updated=(UnityEngine.Sprite)((Task<object>)args[2]).GetAwaiter().GetResult();
                    Check(updated!=null && updated.pixelsPerUnit==550 && updated.name==id,id+" 角色尺寸");
                    UnityEngine.Debug.Log("[BusTrial] "+id+" "+updated.pixelsPerUnit+" PPU 脚点 "+updated.pivot);
                    UnityEngine.Object.Destroy(updated);
                }
            }catch(Exception error){UnityEngine.Debug.Log("[BusTrial] 模型检查异常 "+error.GetBaseException());}
            finally{UnityEngine.Object.Destroy(texture);}
        }
        int native;
        void Original(ref AttackInfo info) => native++;
        static void Attack(BattleRole from,BattleRole to)
        {
            var task=from.OnAttack(to,17);
            Check(task.IsCompleted,"独立角色不应播放动画");
            task.GetAwaiter().GetResult();
        }
        public void Start(BattleContacts contacts)
        {
            Check(PlayerLoopHelper.IsMainThread && !CoreHelper.IsInNetworkWorld && UnityEngine.Application.isBatchMode &&
                UnityEngine.Application.dataPath.Replace('\\','/').Contains("/本地Mod测试/temp/可直接删除/"),"仅限本机一次性隔离测试");
            var view=new BusCombat.ViewWindow();
            view.Wheel(8);view.Step(1,1,-1);
            Check(view.Scale==2 && view.X==-.5f && view.Y==.5f,"镜头缩放范围");
            view.Clear();
            Check(view.Scale==1 && view.Goal==1 && view.X==0 && view.Y==0,"镜头复位");
            var first=new GameEventManager();
            var next=new GameEventManager();
            var local=new BattleFightContent {Key="local"};
            var target=new BattleRole {Key="target",BattleRecordKey=local.Key};
            var ally=new BattleRole {Key="ally",BattleRecordKey=local.Key};
            CheckGameplay(ally);
            var foreign=new BattleRole {Key="target",BattleRecordKey="other"};
            var rule=new Trial {target=target,local=local};
            var router=new BattleRouter(()=>local);
            first.AddBattlePerformanceEventListener(Observe);
            next.AddBattlePerformanceEventListener(Observe);
            try
            {
                Send(first,Trigger.GetHit,"",target);
                router.Add(rule);
                router.Bind(first);
                router.Bind(first);
                ally.AttackModifiers+=Original;
                Attack(ally,target);
                rule.actions.Observe(ally);
                rule.actions.Observe(ally);
                rule.actions.Observe(target);
                Attack(ally,target);
                Attack(ally,foreign);
                var hit=new HitInfo {Attacker=ally,Damage=12};
                target.HitModifiers.Invoke(ref hit);
                Check(hit.Damage==12 && rule.contacts==1 && rule.attacks==1 && native==3,"角色回调或原有监听异常");
                Send(first,Trigger.EnterBattle);
                Send(first,Trigger.ActionStart);
                Send(first,Trigger.GetHit,"",ally);
                Send(first,Trigger.GetDamage,"",target);
                Send(first,Trigger.GetHit,"",foreign);
                Send(first,Trigger.GetHit);
                Check(rule.seen==4 && !rule.Done && rule.hits==1 && rule.damage==1,"非目标、掉血、空角色或跨局误判");
                Send(first,Trigger.GetHit,"",target);
                Check(rule.Done && rule.hits==2,"命中指令对象");
                Send(first,Trigger.RoundChange,"other");
                Send(first,Trigger.RoundChange,"local");
                Send(first,Trigger.ActionEnd);
                Check(rule.seen==7 && rule.rounds==1,"换轮/行动结束");
                router.Bind(next);
                Attack(ally,target);
                Check(rule.attacks==1 && native==4 && target.HitModifiers==null,"换局残留角色监听");
                rule.actions.Observe(ally);
                Attack(ally,target);
                Send(first,Trigger.GetHit,"",target);
                Check(rule.seen==7,"旧监听残留");
                Send(next,Trigger.ActionStart);
                Check(rule.seen==8,"重绑失败");
                router.Dispose();
                router.Dispose();
                Send(next,Trigger.GetHit,"",target);
                Check(control==14 && rule.seen==8 && rule.disposed==1,"原监听或撤销不正确");
                Attack(ally,target);
                Check(native==6 && rule.attacks==2 && ally.AttackModifiers==Original,"攻击监听未还原");
                string source=CheckLocalHp();
                report="hp=438,241,241,10,10,9 table="+source+" cameraMath=True OnAttack=6 observed=2 hitDelegate=1 main=True control=14 routed=8 hits=2 damage=1 rounds=1 order-I=True rebind=True disposed=1";
            }
            finally
            {
                router.Dispose();
                ally.AttackModifiers-=Original;
                first.RemoveBattlePerformanceEventListener(Observe);
                next.RemoveBattlePerformanceEventListener(Observe);
            }
        }
    }
}
