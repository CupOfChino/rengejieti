using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static class ValennaRuntime
    {
#if DEP_CURRENT
        internal static async Task After(Task original, Action finish)
        {
            await original;
            finish();
        }

        // 伤害倍率等临时变更只包裹每次状态机执行，await 暂停时即恢复，避免影响其他行动。
        internal static MethodBase DamageStep()
        {
            var method = AccessTools.Method(typeof(BattleHelper), nameof(BattleHelper.CalculationDamage));
            return AccessTools.Method(method.GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
                nameof(IAsyncStateMachine.MoveNext));
        }

        // 正式版以角色键和技能来源键保存选招。多槽可重复使用同招，必须让每个动作持有自己的实例。
        private static readonly Func<BattleActiveBehaviorData, string, BattleSkillData, Task> EquipTemporary =
            AccessTools.MethodDelegate<Func<BattleActiveBehaviorData, string, BattleSkillData, Task>>(
                AccessTools.Method(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.EquipSkill),
                    new[] { typeof(string), typeof(BattleSkillData) }));

        internal static Task Equip(BattleActiveBehaviorData action, BattleSkillData skill) =>
            EquipTemporary(action, skill.SourceKey, skill);

        internal static void ReplaceTargets(BattleActiveBehaviorData action, List<BattleRole> targets)
        {
            action.TargetsKey.Clear();
            foreach (var target in targets)
                if (target != null) action.TargetsKey.Add(target.Key);
        }

        internal static void BindLibraryRole(RoleData data)
        {
            if (data.Role == null)
                data.SetCacheRole(new BattleRole { Key = data.Key, CreateData = data });
        }

        // 接待、教本、骰子沿用同一存档中的原有键。通过正式版模块的事件记录读写。
        internal sealed class Flags
        {
            private readonly ModuleInfoRecord _info;
            internal Flags(ModuleRecordData record) => _info = record.ModuleInfo;
            internal bool TryGetValue(string key, out string value) => _info.TryGetPlayerRoleContentStorage(key, out value);
            internal bool ContainsKey(string key) => TryGetValue(key, out _);
            internal string this[string key] { set => _info.SetPlayerRoleContentStorage(key, value); }
            internal void Add(string key, string value) => this[key] = value;
        }

        internal static string ModuleKey(ModuleRecordData record) => record?.ModuleInfo?.ModuleKey;
        internal static string CurrentModuleKey => Singleton<HallWorld>.HasInstance
            ? Singleton<HallWorld>.Instance.CurrentModuleKey : BattleHelper.CurModuleConfig?.ModuleKey;
#else
        internal static string ModuleKey(ModuleRecordData record) => record?.ModuleKey;
        internal static string CurrentModuleKey => BattleHelper.CurModule?.Key;
#endif
    }
}
