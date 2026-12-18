// 随 BusCombat.Runtime 一起构建。在游戏的托管环境运行，战斗对象永远留在主线程。
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game;
using Trigger = ShareEvent.EGameEvent_BattlePerformanceTrigger;
using UnityEngine;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("BusBattle.EventChecks")]

namespace BusCombat.Gameplay
{
    // 同步观察游戏已经派发的事件。不能用它撤回已经结算的伤害。
    public interface IBattleModule : IDisposable
    {
        void Start(BattleContacts contacts);
        void OnBattle(Trigger trigger,BattleFightContent fight,BattleRole role);
    }

    // 启动完成不代表属性表已经加载。只有需要配置的模块才订阅。
    public interface IGameDataModule
    {
        void OnGameData(MOD.GlobalData data);
    }

    public static class LocalBattle
    {
        public static BattleFightContent FightContent {
            get {
                if(!Singleton<GameWorld>.HasInstance || CoreHelper.IsInNetworkWorld) return null;
                return CoreHelper.TryGetBattleRoleNotLog(CoreHelper.ControlledRoleKey,out var role)
                    ? role?.CurFightContent : null;
            }
        }
        public static bool IsInBattle => FightContent!=null;
        internal static Camera BattleCam => CoreHelper.GetBattleCam(CoreHelper.ControlledRoleKey);
        internal static bool GameOptionIsBreak => CoreHelper.GameOptionIsBreak;
        // 可选的多槽视图直接提交正在绘制的牌子，避免通过名称回查另一张已切换的行动。
        public static Action<RectTransform,BattleRole,BattleActiveBehaviorData> DrawSlot;
    }

    internal sealed class BattleRouter : IDisposable
    {
        readonly Func<BattleFightContent> current;
        readonly GameEventManager.BattleEventModifier listener;
        readonly List<IBattleModule> modules=new();
        readonly List<BattleContacts> contacts=new();
        readonly List<DataListener> dataListeners=new();
        sealed class DataListener
        {
            internal IGameDataModule Module;
            internal MOD.GlobalData Last;
        }
        GameEventManager attached;
        bool disposed;
        internal BattleRouter(Func<BattleFightContent> current)
        {
            this.current=current;
            listener=Receive;
        }
        internal void Bind(GameEventManager manager)
        {
            if(disposed || ReferenceEquals(manager,attached)) return;
            attached?.RemoveBattlePerformanceEventListener(listener);
            attached=null;
            foreach(var set in contacts) set.Reset();
            if(manager==null) return;
            manager.AddBattlePerformanceEventListener(listener);
            attached=manager;
        }
        internal void Add(IBattleModule module)
        {
            if(disposed) throw new ObjectDisposedException(nameof(BattleRouter));
            var set=new BattleContacts(current);
            try
            {
                module.Start(set);
                modules.Add(module);
                contacts.Add(set);
                if(module is IGameDataModule listener) dataListeners.Add(new DataListener{Module=listener});
            }
            catch { set.Close(); Release(module); throw; }
        }
        internal void RefreshContacts()
        {
            foreach(var set in contacts) set.Refresh();
            if(dataListeners.Count==0 || CoreHelper.IsInNetworkWorld) return;
            var data=Singleton<ResManager>.HasInstance ? Singleton<ResManager>.Instance.Data?.GlobalFactory?.Data : null;
            if(data?.RoleAttrs==null || data.RoleAttrs.Count==0) return;
            foreach(var listener in dataListeners)
            {
                if(ReferenceEquals(listener.Last,data)) continue;
                listener.Last=data;
                try { listener.Module.OnGameData(data); }
                catch(Exception ex) { Debug.LogException(ex); }
            }
        }
        static void Release(IBattleModule module)
        {
            try { module.Dispose(); } catch(Exception ex) { Debug.LogException(ex); }
        }
        Task Receive(Trigger id,string key,BattleRole role)
        {
            if(disposed || !PlayerLoopHelper.IsMainThread) return Task.CompletedTask;
            try
            {
                if(CoreHelper.IsInNetworkWorld) return Task.CompletedTask;
                var fight=current();
                // 400/401/402 不带键，403/405 只带角色，404 才明确带战斗键。
                // 无法确认本地战斗时跳过，绝不把上一场战斗补作当前目标。
                if(fight==null || string.IsNullOrEmpty(fight.Key) ||
                   (!string.IsNullOrEmpty(key) && key!=fight.Key) ||
                   (role!=null && role.BattleRecordKey!=fight.Key) ||
                   ((id==Trigger.GetHit || id==Trigger.GetDamage) && role==null)) return Task.CompletedTask;
                foreach(var module in modules)
                {
                    try { module.OnBattle(id,fight,role); }
                    catch(Exception ex) { Debug.LogException(ex); }
                }
            }
            catch(Exception ex) { Debug.LogException(ex); }
            return Task.CompletedTask;
        }
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            try { attached?.RemoveBattlePerformanceEventListener(listener); }
            finally
            {
                attached=null;
                foreach(var set in contacts) set.Close();
                contacts.Clear();
                dataListeners.Clear();
                for(int i=modules.Count-1;i>=0;i--) Release(modules[i]);
                modules.Clear();
            }
        }
    }

    // 一个游戏进程只启动一次。安装、登记和撤销均由 Unity 自己的主线程执行。
    public static class GameEvents
    {
        static readonly BattleRouter router=new(()=>LocalBattle.FightContent);
        static volatile string status="new";
        static volatile bool closing;
        static bool running;
        static bool cameraEnabled=true;
        public static string Status()=>status;
        public static string GameplayStatus()=>LocalPlugins.Report();
        static readonly Dictionary<string,(int hz,float[] data)> audio=new(StringComparer.Ordinal);
        public static void RegisterAudio(string key,string rate,float[] data)
        {
            if(running || closing || audio.Count>=128 || string.IsNullOrEmpty(key) ||
                !int.TryParse(rate,out int hz) || hz<8000 || hz>96000 ||
                data==null || data.Length==0 || data.Length>hz*60)return;
            audio[key]=(hz,data);
        }
        public static float[] LocalAudio(string key,out int hz)
        {
#if BUS_WORKSHOP
            return StoryBank.Read(key,out hz);
#else
            hz=0;
            if(key==null || !audio.TryGetValue(key,out var clip)) return null;
            hz=clip.hz;
            return clip.data;
#endif
        }
        public static void Install()=>Schedule(null);
        public static void Attach(Type type)=>Schedule(type??throw new ArgumentNullException(nameof(type)));

        static void Schedule(Type type)
        {
            if(closing || status=="pending") throw new InvalidOperationException("巴士主线程尚未空闲");
            var context=PlayerLoopHelper.UnitySynchronizationContext ??
                throw new InvalidOperationException("Unity 同步上下文尚未就绪");
            status="pending";
            context.Post(Activate,type);
        }
        static void Activate(object state)
        {
            if(closing) return;
            try
            {
                if(!PlayerLoopHelper.IsMainThread) throw new InvalidOperationException("战斗入口不在主线程");
                if(state==null)
                {
                    if(running) throw new InvalidOperationException("重复启动战斗入口");
                    Refresh();
                    LocalPlugins.Start();
                    PlayerLoopHelper.AddAction(PlayerLoopTiming.Update,new Frame(false));
                    PlayerLoopHelper.AddAction(PlayerLoopTiming.LastPreLateUpdate,new Frame(true));
                    running=true;
                }
                else
                {
                    var type=(Type)state;
                    if(!running || !typeof(IBattleModule).IsAssignableFrom(type))
                        throw new InvalidOperationException("缺少 IBattleModule");
                    router.Add((IBattleModule)Activator.CreateInstance(type));
                }
                status="ready";
            }
            catch(Exception ex) { status=ex.ToString(); }
        }
        static void Refresh()
        {
            router.Bind(Singleton<GameEventManager>.HasInstance && !CoreHelper.IsInNetworkWorld
                ? Singleton<GameEventManager>.Instance : null);
            router.RefreshContacts();
        }
        sealed class Frame : IPlayerLoopItem
        {
            readonly bool late;
            public Frame(bool late) { this.late=late; }
            public bool MoveNext()
            {
                if(closing) return false;
                if(!late)
                {
                    try { Refresh(); }
                    catch(Exception ex) { Debug.LogException(ex); Stop(); return false; }
                }
                try { LocalPlugins.Tick(late); }
                catch(Exception ex) { Debug.LogException(ex); Stop(); return false; }
                if(cameraEnabled)
                {
                    try
                    {
                        if(late) BattleInspection.LateUpdate();
                        else BattleInspection.Update();
                    }
                    catch(Exception ex)
                    {
                        cameraEnabled=false;
                        Debug.LogException(ex);
                        BattleInspection.Reset();
                    }
                }
                return true;
            }
        }
        public static void Stop()
        {
            if(closing) return;
            closing=true;
            if(PlayerLoopHelper.IsMainThread) Shutdown(null);
            else PlayerLoopHelper.UnitySynchronizationContext.Post(Shutdown,null);
        }
        static void Shutdown(object _)
        {
            try { router.Dispose(); LocalPlugins.Shutdown(); }
            finally { LocalBattle.DrawSlot=null; audio.Clear(); BattleInspection.Reset(); status="stopped"; }
        }
    }
}
