using System;
using System.Collections.Generic;

// 只由 verify.ps1 加载。正式构建只枚举 src。
namespace UnityEngine
{
    public static class Application { public static string persistentDataPath; }
    public static class Time { public static float realtimeSinceStartup; }
}
namespace ProjectX.Modding
{
    public interface IProjectXModWithContext { void OnLoad(ModContext ctx); void OnUnload(); }
    public class ModWorldEventArgs { }
    public static class ModLifecycleEvents
    {
        public static Action<ModWorldEventArgs> OnEnterWorld, OnLeaveWorld, OnEnterHall;
    }
    public class Loaded { public string Id; }
    public static class RuntimeModLoader { public static List<Loaded> LoadedMods = new(); }
    public class ModContext
    {
        public ModContext Host => this;
        public ModContext Network => this;
        public ModContext Logger => this;
        public bool IsConnected = true, IsServer = true, IsClient = true;
        public ulong LocalClientId;
        public readonly List<string> Log = new();
        public void Info(string s) => Log.Add(s);
        public void Warning(string s) => Log.Add(s);
        public Action Tick, Late;
        public void AddLateUpdateListener(Action tick) => Late += tick;
        public void RemoveLateUpdateListener(Action tick) => Late -= tick;
        public Action<ulong, byte[]> In;
        public Action<ulong, byte[]> Out;
        public void RegisterHandler(string c, Action<ulong, byte[]> handler) => In = handler;
        public void UnregisterHandler(string c) => In = null;
        public void AddUpdateListener(Action tick) => Tick += tick;
        public void RemoveUpdateListener(Action tick) => Tick -= tick;
        public bool SendToClient(ulong to, string c, byte[] b, bool reliable) { Out(to, b); return true; }
        public bool SendToServer(string c, byte[] b, bool reliable) => SendToClient(0, c, b, reliable);
    }
}
public partial class MultiplayerNetworkManager
{
    public static bool HasInstance = true;
    public static MultiplayerNetworkManager Instance = new();
    public string NetworkPlayerId = "alice";
    public MultiplayerNetworkManager NetworkManager => this;
    public MultiplayerNetworkManager ServerTime => this;
    public double Time => UnityEngine.Time.realtimeSinceStartup;
    public List<ulong> ConnectedClientsIds = new() { 0, 3, 7 };
    public Dictionary<string, long> Ids = new() { { "alice", 0 }, { "ben", 3 }, { "coco", 7 } };
    public long GetClientIdByPlayerId(string key) => Ids[key];
    public string GetPlayerIdByClientId(ulong id)
    {
        foreach (var entry in Ids) if ((ulong)entry.Value == id) return entry.Key;
        return null;
    }
}
public partial class GameBattleRecord
{
    public string RecordKey;
    public List<string> Players = new();
}
public static partial class CoreHelper
{
    public static bool IsInNetworkWorld;
    public static object World = new();
    public static Dictionary<string, GameBattleRecord> BattleRecords = new();
    public static Dictionary<string, Game.BattleFightContent> Fights = new();
    public static Game.BattleFightContent GetFightContent(string key) => Fights[key];
}
namespace Game
{
    public class Trait : SkillData.BattleSkillData { public bool IsInitGet; public ETraitState CurrentState; }
    public partial class BattleRole
    {
        public string Key, BattleRecordKey, RoleLibraryKey;
        public BattleRole Data => this;
        public bool IsRemoved, IsDeath, IsEscape;
        public int Speed, ConfigId;
        public Trait GetTraitData(int id) => Traits.Find(x => x.Id == id);
        public int GetRoleExtraAttrValue(ERoleExtraAttribute attr) => StatsForStatusTest && attr != ERoleExtraAttribute.Speed ? Net(attr) : Speed;
        public List<Trait> Traits = new() { new Trait { Id = 880901 }, new Trait { Id = 881001 } };
    }
    public partial class BattleFightContent
    {
        public bool IsSpecialBattleActive, IsFightOver, IsRestartBattleBreak, IsGiveUpBattleBreak;
        public int Round = 1;
        public bool EnterRoomFinish;
        public EFightPhase CurrentPhase;
        public BattleFightContent Room => this;
        public BattleFightContent RoomEntity => this;
        public UnityEngine.Camera Cam = new();
        public List<BattleRole> CurWaveEnemies = new();
        public List<BattleRole> AllEnemies => CurWaveEnemies;
        public string Key;
        public string Blocked;
        public List<BattleRole> Allies = new();
        public bool IsPersistentPlayerRole(BattleRole actor) => Allies.Contains(actor);
        public bool CanPlayerControlBattleRole(BattleRole actor, string owner) => (actor.Controller ?? actor.Key) == owner && owner != Blocked;
    }
}
