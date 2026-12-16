using System;
using System.Reflection;
using System.Threading.Tasks;
using BepInEx.Bootstrap;
using Game;
using Game.SkillData;
using HarmonyLib;

namespace BusCombat
{
    // 瓦伦希娜保留原实现。全部插件完成 Awake 后才尝试连接旧版卢西奥。
    internal static class LucioCompatibility
    {
        private static FieldInfo _action;
        private static Func<Task,BattleActiveBehaviorData,Task> _finish;
        internal static void Connect()
        {
            if (_action != null || !Chainloader.PluginInfos.TryGetValue("ttrpg.valenna-battle", out var plugin)
                || plugin.Instance == null) return;
            var guard = plugin.Instance.GetType().Assembly.GetType("ValennaBattle.LucioGuard");
            const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
            var find = guard?.GetMethod("FindGuard", flags);
            var finish = guard?.GetNestedType("FinishGuardedAction", BindingFlags.NonPublic)?.GetMethod("Finish", flags);
            if (find?.ReturnType != typeof(BattleRole) || find.GetParameters().Length != 2 || finish == null) return;
            var action = find.GetParameters()[0].ParameterType.GetField("Action", BindingFlags.Instance | BindingFlags.NonPublic);
            if (action?.FieldType != typeof(BattleActiveBehaviorData)) return;
            _finish = Delegate.CreateDelegate(typeof(Func<Task,BattleActiveBehaviorData,Task>), finish, false)
                as Func<Task,BattleActiveBehaviorData,Task>;
            if (_finish == null) return;
            _action = action;
            new Harmony(BusPlugin.Id).Patch(find, prefix:new HarmonyMethod(typeof(LucioCompatibility), nameof(Check)),
                postfix:new HarmonyMethod(typeof(LucioCompatibility), nameof(Selected)));
        }
        private static bool Check(object __0, ref BattleRole __result)
        {
            var action = (BattleActiveBehaviorData)_action.GetValue(__0);
            if (SupportDefense.CanCover(action)) return true;
            __result = null;
            return false;
        }
        private static void Selected(object __0, BattleRole __result)
        {
            if (__result != null)
                SupportDefense.RecordLegacy((BattleActiveBehaviorData)_action.GetValue(__0), __result);
        }
        // 只在上段确实选中了卢西奥时调用原有的归位和清理流程，不结束攻击者的行动。
        internal static Task FinishSegment(BattleActiveBehaviorData action) =>
            _finish?.Invoke(Task.CompletedTask, action) ?? Task.CompletedTask;
    }
}
