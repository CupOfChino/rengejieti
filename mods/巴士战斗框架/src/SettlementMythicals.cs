#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace BusCombat
{
    [HarmonyPatch]
    internal static class SettlementItemTags
    {
        internal const string NoSettlement = "Bus.NoMythicalSettlement";

        internal static bool Excluded(MOD.ItemData config) => config?.TagList?.Contains(NoSettlement) == true;

        // 去重前跳过，避免装备先占用同编号战利品的名额。只影响本局生成的神话结算清单。
        internal static bool TryCollect(HashSet<int> seen, MOD.ItemData config) =>
            !Excluded(config) && seen.Add(config.MythicalId);

        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.Method(typeof(GameRecordManager),
            "GenerateClearData", new[] { typeof(string) }).GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
            "MoveNext");

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var myth = AccessTools.Field(typeof(MOD.ItemData), nameof(MOD.ItemData.MythicalId));
            var add = AccessTools.Method(typeof(HashSet<int>), nameof(HashSet<int>.Add), new[] { typeof(int) });
            var list = AccessTools.Field(typeof(GameRecord.ModuleClearData), nameof(GameRecord.ModuleClearData.MythicalItemList));
            int match = -1;
            for (int i = 0; i + 4 < code.Count; ++i)
            {
                if (!code[i].LoadsField(myth) || !code[i + 1].Calls(add) ||
                    (code[i + 2].opcode != OpCodes.Brfalse && code[i + 2].opcode != OpCodes.Brfalse_S) ||
                    !code[i + 4].LoadsField(list)) continue;
                if (match >= 0 || code[i + 1].labels.Count != 0 || code[i + 1].blocks.Count != 0)
                    throw new InvalidOperationException("结算神话去重入口不唯一或有额外分支");
                match = i;
            }
            if (match < 0) throw new InvalidOperationException("生成结算清单时未找到神话物品去重入口");
            // 保留原版神话属性、NPC 锁定、队伍来源和 Item.Id 写入逻辑。栈上已有 seen 与 config。
            code[match] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SettlementItemTags), nameof(TryCollect)))
                .MoveLabelsFrom(code[match]).MoveBlocksFrom(code[match]);
            code.RemoveAt(match + 1);
            return code;
        }
    }

    [HarmonyPatch]
    internal static class SettlementMythicals
    {
        // GenerateClearData 已按 MythicalId 合并。只从本次结算快照识别投影，不把大厅所有权当成来源。
        internal static List<int> Visible(List<int> original, List<MOD_Dynamic_Item> items, out int hiddenNew)
        {
            hiddenNew = 0;
            if (original == null || original.Count == 0 || items == null || items.Count == 0) return original;
            try
            {
                var hidden = new Dictionary<int, (int Myth, bool CountNew)>();
                var earned = new Dictionary<int, int>();
                foreach (var item in items)
                {
                    if (item == null || item.IsLockedOnNpc) continue;
                    var config = item.Config;
                    if (config?.ItemAttrValue?.Contains(EItemAttr.Mythical) != true) continue;
                    // 队伍快照仍保留所有装备，禁计物品也不能顶替同编号投影成为实物。
                    if (SettlementItemTags.Excluded(config)) hidden[item.Id] = (config.MythicalId, false);
                    else if (item.IsMythicalProjection()) hidden[item.Id] = (config.MythicalId, true);
                    else if (!earned.ContainsKey(config.MythicalId)) earned.Add(config.MythicalId, item.Id);
                }
                if (hidden.Count == 0) return original;

                var visible = new List<int>(original.Count);
                foreach (int id in original)
                {
                    if (!hidden.TryGetValue(id, out var entry)) visible.Add(id);
                    // 同一神话条目同时有投影和实物时，展示实物，即使原版先记录了投影。
                    else if (earned.TryGetValue(entry.Myth, out int actual)) visible.Add(actual);
                    // 原版在创建图标时累计首次解锁数。被隐藏的条目也要沿用原判定。
                    else if (entry.CountNew && !Singleton<HallWorld>.Instance.CheckMythicalItem(entry.Myth)) hiddenNew++;
                }
                return visible;
            }
            catch (Exception ex)
            {
                hiddenNew = 0;
                UnityEngine.Debug.LogWarning("[BusCombat] 神话物品快照读取失败，保留原结算展示 " + ex);
                return original;
            }
        }

        static MethodBase TargetMethod() => AccessTools.Method(AccessTools.Method(typeof(UIModuleClearPanel),
            "RenderDetailedInformation").GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType, "MoveNext");

        static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator,
            MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var state = __originalMethod.DeclaringType;
            bool Stores(int i, string name, Type type) => code[i].opcode == OpCodes.Stfld &&
                code[i].operand is FieldInfo f && f.DeclaringType == state && f.FieldType == type &&
                f.Name.StartsWith("<" + name + ">", StringComparison.Ordinal);

            // 只改渲染局部变量，结局与发奖继续读原始 clearData.MythicalItemList。
            int list = -1, count = -1;
            for (int i = 1; i < code.Count; i++)
            {
                var prev = code[i - 1];
                if (Stores(i, "mythicalList", typeof(List<int>)) && prev.opcode == OpCodes.Ldfld &&
                    prev.operand is FieldInfo src && src.DeclaringType == typeof(GameRecord.ModuleClearData) &&
                    src.Name == nameof(GameRecord.ModuleClearData.MythicalItemList))
                {
                    if (list >= 0) throw new InvalidOperationException("结算神话清单入口重复");
                    list = i;
                }
                if (Stores(i, "mythicalCount", typeof(int)) && prev.opcode == OpCodes.Ldc_I4_0)
                {
                    if (count >= 0) throw new InvalidOperationException("结算神话计数入口重复");
                    count = i - 1;
                }
            }
            var panel = AccessTools.Field(state, "<>4__this");
            var snapshot = AccessTools.Field(typeof(UIModuleClearPanel), "_settlementSnapshot");
            var team = snapshot == null ? null : AccessTools.Field(snapshot.FieldType, "TeamItems");
            if (list < 0 || count <= list || panel?.FieldType != typeof(UIModuleClearPanel) ||
                team?.FieldType != typeof(List<MOD_Dynamic_Item>))
                throw new InvalidOperationException("结算神话物品渲染或队伍快照结构变更");

            var hidden = generator.DeclareLocal(typeof(int));
            code[count] = new CodeInstruction(OpCodes.Ldloc, hidden).MoveLabelsFrom(code[count]).MoveBlocksFrom(code[count]);
            code.InsertRange(list, new[] {
                new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[list]).MoveBlocksFrom(code[list]),
                new CodeInstruction(OpCodes.Ldfld, panel),
                new CodeInstruction(OpCodes.Ldfld, snapshot),
                new CodeInstruction(OpCodes.Ldfld, team),
                new CodeInstruction(OpCodes.Ldloca, hidden),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(SettlementMythicals), nameof(Visible)))
            });
            return code;
        }
    }
}
#endif
