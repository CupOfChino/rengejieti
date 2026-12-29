using System;
using UnityEngine;
using Game;

namespace UnityEngine { public class Camera { public bool isActiveAndEnabled = true; } }
public enum EFightPhase { None, LookStage, PreprepareStage, ActionStage, ResultStage }
public enum ETraitState { Sleep, Wake }
public enum ERoleExtraAttribute { Speed, CurrentHp, CurrentSan, CurrentMp, Dodge, AddDamage, Armor, Gold }
namespace MOD { public enum EBattleSkillTrigger { Other, ActionStart, ActionEnd, RoundStart, DiceSuccess } }

namespace ProjectX.Modding
{
    public delegate bool ModPrefixHandler(object self, object[] args, ref object result);
    public delegate void ModPostfixHandler(object self, object[] args, ref object result);
    public delegate Exception ModFinalizerHandler(object self, object[] args, Exception cause);
    public static class ModHooks
    {
        public static readonly System.Collections.Generic.Dictionary<string,ModPrefixHandler> Before = new();
        public static readonly System.Collections.Generic.Dictionary<string,ModPostfixHandler> After = new();
        public static readonly System.Collections.Generic.Dictionary<string,ModFinalizerHandler> Failure = new();
        static readonly System.Collections.Generic.Dictionary<string,string> Owners = new();
        public static ModPostfixHandler Bound => After.TryGetValue("TriggeOptionEffect", out var hook) ? hook : null;
        public static bool Register(string type, string method, ModPrefixHandler prefix, ModPostfixHandler postfix,
            string[] parameterTypeNames, string owner, ModFinalizerHandler finalizer = null)
        {
            if (type == "MOD.Item_RoleAttrOption" && method == "Run") method = "VodkaRun";
            if (Before.ContainsKey(method)) return false;
            Owners[method] = owner;
            Before.Add(method, prefix);
            After.Add(method, postfix);
            if (finalizer != null) Failure.Add(method, finalizer);
            return true;
        }
        public static void UnregisterOwner(string owner)
        {
            foreach (var entry in new System.Collections.Generic.Dictionary<string,string>(Owners))
                if (entry.Value == owner)
                {
                    Owners.Remove(entry.Key); Before.Remove(entry.Key); After.Remove(entry.Key); Failure.Remove(entry.Key);
                }
        }
        public static System.Threading.Tasks.Task Fire(string method, object self, object[] args, Action run = null)
        {
            object result = null;
            if (Before.TryGetValue(method, out var pre)) pre?.Invoke(self, args, ref result);
            run?.Invoke();
            result = System.Threading.Tasks.Task.CompletedTask;
            if (After.TryGetValue(method, out var post)) post?.Invoke(self, args, ref result);
            return (System.Threading.Tasks.Task)result;
        }
    }
}
namespace BusCoop
{
    // 仅替代 Unity 绘制与影音输出。使用正式的房主决策、异步文件比对和 LateUpdate。
    internal class Arrows
    {
        internal static int Frames;
        internal static string Local;
        public void Frame(BattleFightContent f, string local, Camera c) { Frames++; Local = local; }
        public void Clear() => Local = null;
    }
    internal class Playback
    {
        internal static int Started;
        internal static double Stamp;
        internal static MediaChoice Files;
        public Playback(Action<string> warn) { }
        public void Begin(Camera camera, MediaChoice files, double start, bool embedded)
        {
            Files = files;
            Stamp = start;
            Started++;
        }
        public void Tick(Camera camera, double clock) { }
        public void Stop() => Files = null;
    }
}
