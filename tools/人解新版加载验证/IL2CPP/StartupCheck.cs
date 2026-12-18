// 独立启动测试。默认只读。仅凭各自的一次性标记确认官方资源下载或重试 Steam，不进档。
using BusCombat.Gameplay;
using Cysharp.Threading.Tasks;
using UnityEngine;
using Game;
using Trigger=ShareEvent.EGameEvent_BattlePerformanceTrigger;

namespace BusBattle.StartupCheck
{
    public sealed class Entry : IBattleModule,IGameDataModule,IPlayerLoopItem
    {
        static volatile string status="waiting";
        public static string Status()=>status;
        bool stopped,dataReady;
        int frames,stable;
        string cards;
        System.Threading.Tasks.Task<string> packages;
        async System.Threading.Tasks.Task<string> InspectPackages()
        {
            string text="";
            foreach(string key in new[]{"RIENBOSS","VALENNABOSS"})
            {
                var package=await Singleton<ModuleManager>.Instance.GetModulePackage(key);
                text+=" "+key+"="+(package!=null && package.ModuleKey==key)+"/"+(package?.Rooms?.Count??-1);
            }
            // 在原生资源工厂就绪后验证完整接待。只生成对白数据，不进入房间或修改存档。
            const System.Reflection.BindingFlags access=System.Reflection.BindingFlags.Static|
                System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic;
            var story=System.Type.GetType("ValennaBattle.ValennaPrologue, ValennaBattle",true);
            var plot=story.GetMethod("ProloguePlot",access);
            var rows=(System.Array)story.GetMethod("ReadPrologue",access).Invoke(null,null);
            int voices=0;
            foreach(var row in rows)
            {
                var dialog=plot.Invoke(null,new object[]{row});
                var context=dialog.GetType().GetField("VoiceContext",access).GetValue(dialog);
                string id=(string)context.GetType().GetField("Speaker",access).GetValue(context);
                if(id==(string)row.GetType().GetProperty("voice",access).GetValue(row))voices++;
            }
            text+=" S942B="+voices+"/"+rows.Length;
            var locked=System.Type.GetType("BusCombat.BusApi, BusCombat",true)
                .GetMethod("IsPartnerMythicalItemLocked",access);
            bool Fixed(int partner,int item)=>(bool)locked.Invoke(null,new object[]{partner,item});
            text+=" partnerLocks="+(Fixed(885101,885112)&&Fixed(885300,885315)&&
                !Fixed(885101,885315)&&!Fixed(885300,885112)&&!Fixed(885400,885410));
            foreach(string key in new[]{"valenna_thumbs_down","valenna_and_day_passes"})
            {
                var audio=new AudioResourceReference{ReferenceType=(EAudioReferenceType)1,Key=key};
                float duration=0;
                await audio.GetResLoad(delegate(AudioClip clip){if(clip!=null)duration=clip.length;});
                text+=" "+key+"="+(int)duration;
            }
            return text;
        }
        string InspectData()
        {
            var resources=Singleton<ResManager>.Instance.Data;
            var world=Singleton<HallWorld>.HasInstance?Singleton<HallWorld>.Instance:null;
            var list=world?.HallData?.HallModule?.StoryModules!=null?world.AllModules:null;
            int rien=0,val=0;
            if(list!=null)foreach(var item in list)
            {
                if(item?.Key=="RIENBOSS")rien++;
                if(item?.Key=="VALENNABOSS")val++;
            }
            return " partners="+(resources.PartnerFactory.Find(886101)!=null)+","+(resources.PartnerFactory.Find(885101)!=null)+
                " bosses="+(resources.CharaFactory.Find(886301)!=null)+","+(resources.CharaFactory.Find(885201)!=null)+
                " guide="+(resources.CharaFactory.Find(885400)!=null)+" guideModel="+(resources.RoleModelFactory.Find("vergilius_guide")!=null)+
                " modules="+(list?.Count??-1)+" roof="+rien+" valenna="+val+" "+GameEvents.GameplayStatus();
        }
        public void Start(BattleContacts contacts)
        {
            if(!Application.dataPath.Replace('\\','/').Contains("/本地Mod测试/temp/可直接删除/"))
                throw new System.InvalidOperationException("只允许隔离副本观察菜单");
            PlayerLoopHelper.AddAction(PlayerLoopTiming.Update,this);
        }
        public void OnGameData(MOD.GlobalData data) => dataReady=true;
        public void OnBattle(Trigger trigger,BattleFightContent fight,BattleRole role) {}
        public void Dispose()=>stopped=true;
        public bool MoveNext()
        {
            if(stopped) return false;
            if(++frames%15!=0) return true;
            try
            {
                bool input=MonoSingleton<InputSystemManager>.HasInstance;
                var login=PrefabSingleton<UILoginPanel>.HasInstance?PrefabSingleton<UILoginPanel>.Instance:null;
                bool visible=login!=null && login.IsOpen && login.gameObject.activeInHierarchy;
                var button=visible?login.Button_StartGame:null;
                var menuStart=visible?login.LimitedButton_StartGame:null;
                bool prompt=button!=null && button.gameObject.activeInHierarchy && button.IsInteractable();
                bool menu=menuStart!=null && menuStart.gameObject.activeInHierarchy && menuStart.IsInteractable();
                bool play=prompt || menu;
                bool loading=PrefabSingleton<UIRescourseLoadingPanel>.HasInstance && PrefabSingleton<UIRescourseLoadingPanel>.Instance.IsOpen;
                bool hall=PrefabSingleton<UINetMainPanel>.HasInstance && PrefabSingleton<UINetMainPanel>.Instance.IsOpen;
                var dialog=PrefabSingleton<UIMsgConfirmPanel>.HasInstance?PrefabSingleton<UIMsgConfirmPanel>.Instance:null;
                if(dialog!=null && dialog.IsOpen && dialog.gameObject.activeInHierarchy)
                {
                    string title=dialog.Text_Title?.text;
                    string body=dialog.Text_Content?.text;
                    status="blocked confirmation "+title+" "+body+" ["+dialog.Text_Yes?.text+"]["+dialog.Text_No?.text+"]";
                    if((body=="Steam读取异常" || body=="UserID读取异常") && dialog.Text_No?.text?.Replace(" ","").Replace("　","")=="继续尝试" &&
                        dialog.LimitedButton_N!=null && dialog.LimitedButton_N.gameObject.activeInHierarchy &&
                        dialog.LimitedButton_N.IsInteractable())
                    {
                        var retry=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath),"BepInEx",
                            body=="Steam读取异常"?"retry-steam.once":"retry-userid.once");
                        if(System.IO.File.Exists(retry))
                        {
                            System.IO.File.Move(retry,retry+".used");
                            Debug.Log("[BusTrial] Steam 读取异常，按一次继续尝试");
                            dialog.LimitedButton_N.onClick.Invoke();
                            return true;
                        }
                    }
                    if(title=="资源更新" && body!=null && body.StartsWith("检测到新的资源更新（约 ") &&
                        body.EndsWith(" MB），是否现在下载？") && dialog.LimitedButton_Y!=null &&
                        dialog.LimitedButton_Y.gameObject.activeInHierarchy && dialog.LimitedButton_Y.IsInteractable())
                    {
                        var marker=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath),"BepInEx","confirm-resource.once");
                        if(System.IO.File.Exists(marker) && System.IO.File.ReadAllText(marker).Trim()==body)
                        {
                            System.IO.File.Move(marker,marker+".used");
                            Debug.Log("[BusTrial] 确认一次官方资源更新 "+body);
                            status="confirmed "+body;
                            dialog.LimitedButton_Y.onClick.Invoke();
                        }
                    }
                    stable=0;
                    return true;
                }
                if(dataReady && !loading && (visible || hall) && cards==null)
                {
                    cards=InspectData();
                    packages=InspectPackages();
                }
                bool ready=input && dataReady && !loading && (play || hall) && packages!=null && packages.IsCompleted;
                stable=ready?stable+1:0;
                status=(stable>=4?"ready ":"wait ")+"input="+input+" data="+dataReady+" title="+visible+" start="+play+" load="+loading+" hall="+hall+
                    " prompt="+prompt+" menu="+menu+(stable>=4?InspectData():cards)+
                    (packages!=null && packages.IsCompleted?packages.GetAwaiter().GetResult():"");
                return stable<4;
            }
            catch(System.Exception ex) { status="error "+ex.GetType().Name+" "+ex.Message; return false; }
        }
    }
}
