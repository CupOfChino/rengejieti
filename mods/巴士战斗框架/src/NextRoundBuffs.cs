using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    public static class NextRoundBuffs
    {
        // 各模组共用唯一队列。同一份待生效状态只排队、预览和结算一次。
        private sealed class Grant
        {
            internal int Round;
            internal BuffTableData Config;
            internal BattleRole Source;
            internal int Applications;
            internal bool ShowChangeTip;
            internal object[] Arguments;
        }

        private sealed class Preview : BuffData
        {
#if DEP_CURRENT
            internal string LayerText;
            internal BuffTableData PreviewConfig;
#else
            internal string LayerText;
#endif
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.Config), MethodType.Getter)]
        private static class ReadPreview
        {
            static bool Prefix(BuffData __instance, ref BuffTableData __result)
            {
                if (__instance is not Preview preview || preview.PreviewConfig == null) return true;
                __result = preview.PreviewConfig;
                return false;
            }
        }
#endif
        private static readonly ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, List<Grant>>> Pending =
            new ConditionalWeakTable<BattleFightContent, Dictionary<BattleRole, List<Grant>>>();
        private static readonly ConditionalWeakTable<HUDBuffElement, Image> Shades =
            new ConditionalWeakTable<HUDBuffElement, Image>();
        private static readonly LocalizationKeyData TimingText =
            StatusText.Key("buff.nextRound", "下回合开始时生效。");

        // applications 对应原生 AddBuff 的调用次数，每种状态仍按自己的叠层和替换规则结算。
        public static bool Queue(BattleRole source, BattleRole target, int buffId, int applications = 1,
            bool showChangeTip = true, object[] arguments = null)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (!BattleHelper.IsInBattle || fight == null || fight.IsFightOver || applications <= 0 || !IsPresent(target))
                return false;

            BuffTableData config = Singleton<ResManager>.Instance.BuffFactory.GetConfig(buffId);
            if (config == null) return false;
            var roles = Pending.GetOrCreateValue(fight);
            if (!roles.TryGetValue(target, out var grants)) roles.Add(target, grants = new List<Grant>());
            grants.Add(new Grant
            {
                Round = fight.Round + 1,
                Config = config,
                Source = source,
                Applications = applications,
                ShowChangeTip = showChangeTip,
                Arguments = arguments == null ? null : (object[])arguments.Clone()
            });
            if (config.IsShowUI) RefreshHud(target);
            return true;
        }

        private static bool IsPresent(BattleRole role) => BattleStatus.CanHit(role) && !role.IsRemoved;

        private static List<Grant> FindGrants(BattleFightContent fight, BattleRole role) =>
            fight != null && role != null && Pending.TryGetValue(fight, out var roles) &&
            roles.TryGetValue(role, out var grants) ? grants : null;

        public static void RefreshHud(BattleRole role)
        {
            if (role?.Model != null && role.Model.Hud != null) _ = role.Model.Hud.ShowRoleBuff(role);
        }

        private static async Task Activate(BattleFightContent fight, BattleRole role, List<Grant> grants)
        {
            var due = grants.FindAll(grant => grant.Round <= fight.Round);
            if (due.Count == 0) return;
            // 先摘除到期项。Buff 的附加事件可以另行排入下一轮。
            grants.RemoveAll(grant => grant.Round <= fight.Round);
            if (grants.Count == 0 && Pending.TryGetValue(fight, out var roles)) roles.Remove(role);
            foreach (Grant grant in due)
            {
                for (int i = 0; i < grant.Applications; i++)
                {
                    if (!ReferenceEquals(fight, BattleHelper.FightContent) || fight.IsFightOver ||
                        !Pending.TryGetValue(fight, out _) || !IsPresent(role)) return;
                    await role.AddBuff(grant.Source, grant.Config.Id, grant.ShowChangeTip, grant.Arguments);
                }
            }
            if (due.Exists(grant => grant.Config.IsShowUI)) RefreshHud(role);
        }

        private static async Task BeforeRoleRound(BattleRole role, EBuffTriggerType trigger, object[] arguments)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (trigger == EBuffTriggerType.BeforeRoundStart && FindGrants(fight, role) is List<Grant> grants)
                await Activate(fight, role, grants);
#if DEP_CURRENT
            await GameNetRoleTrigger.Buff(role, trigger, arguments);
#else
            await role.TriggerBuffs(trigger, arguments);
#endif
        }

        // 各插件 Awake 完成后再读旧版接待战写入的委托。只在本次实际加载的程序集里查找一次。
        private static Func<BattleRole, BuffData> _hudMark;

        internal static void ConnectHudMark()
        {
            _hudMark = null;
            if (!BepInEx.Bootstrap.Chainloader.PluginInfos.TryGetValue("codex.depersonal.custombattlebg", out var plugin)
                || plugin.Instance == null) return;
            var hooks = plugin.Instance.GetType().Assembly.GetType("CustomBattleBg.Status.StatusHooks");
            _hudMark = hooks?.GetField("HudMark", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                as Func<BattleRole, BuffData>;
        }

        internal static void DisconnectHudMark() => _hudMark = null;

        // 猎物由接待战管理，每次刷新查询当前战斗。不能写入真实状态表或参与免疫、驱散和回合结算。
        private static BuffData DisplayMark(BattleRole role)
        {
            if (_hudMark == null || !BattleHelper.IsInBattle || BattleHelper.FightContent == null ||
                BattleHelper.FightContent.IsFightOver || !IsPresent(role)) return null;
            var mark = _hudMark(role);
            return mark != null && !mark.DisableBuff && mark.Config?.IsShowUI == true ? mark : null;
        }

#if DEP_CURRENT
        // 官方也会直接用快照重绘状态栏。只替换本次调用参数，避免把标记写回快照或发给其他玩家。
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowRoleBuffSnapshot),
            new[] { typeof(BattleRole), typeof(List<BattleHudBuffDisplayData>) })]
        private static class SnapshotMark
        {
            private static void Prefix(BattleRole __0, ref List<BattleHudBuffDisplayData> __1)
            {
                var mark = DisplayMark(__0);
                if (mark == null || __1?.Exists(row => row != null && row.BuffId == mark.Id) == true) return;
                var visible = new List<BattleHudBuffDisplayData>((__1?.Count ?? 0) + 1)
                {
                    new BattleHudBuffDisplayData
                    {
                        BuffId = mark.Id, SourceKey = mark.SourceKey, TargetRoleKey = __0.Key,
                        CurLayer = mark.CurLayer, EffectRounds = mark.EffectRounds,
                        IsShowUI = true, EffectType = (int)mark.Config.BuffEffectType
                    }
                };
                if (__1 != null) visible.AddRange(__1);
                __1 = visible;
            }
        }
#endif

        private static List<BuffData> HudBuffs(RoleData data)
        {
            BattleRole role = data.Role;
            if (!IsPresent(role)) return data.BuffList;
            var pending = FindGrants(BattleHelper.FightContent, role);
            var mark = DisplayMark(role);
            if (pending == null && mark == null) return data.BuffList;
            var visible = data.BuffList == null ? new List<BuffData>() : new List<BuffData>(data.BuffList);
            if (mark != null && !visible.Exists(buff => buff?.Id == mark.Id)) visible.Insert(0, mark);
            if (pending == null) return visible;
            foreach (var group in pending.Where(grant => grant.Config.IsShowUI).GroupBy(grant => grant.Config.Id))
            {
                BuffTableData config = group.First().Config;
                long applications = group.Sum(grant => (long)grant.Applications);
                visible.Add(new Preview
                {
                    Id = config.Id,
#if DEP_CURRENT
                    PreviewConfig = new BuffTableData
#else
                    Config = new BuffTableData
#endif
                    {
                        Id = config.Id, Name = config.Name, IconPathReference = config.IconPathReference,
                        BuffEffectType = config.BuffEffectType, OverlayType = config.OverlayType,
                        IsShowUI = true, Duration = config.Duration,
                        Des = new LocalizationBuffKeyData
                        {
                            InputText = TimingText.GetValue() + "\n" + config.Des?.GetValue()
                        }
                    },
                    LayerText = FormatLayers(config, applications)
                });
            }
            return visible;
        }

        private static string FormatLayers(BuffTableData config, long applications)
        {
            if (config.OverlayType != EBuffOverlyingType.OverlyLayer && config.OverlayType != EBuffOverlyingType.Multiple)
                return null;
            bool fixedCount = int.TryParse(config.LayerCount?.Value, out int count);
            if (!fixedCount && (!config.OverrideInitLayer || applications > 1 || config.MaxLayer > 0)) return "?";

            int first = config.OverrideInitLayer ? config.InitLayer : count;
            long layers = config.OverlayType == EBuffOverlyingType.Multiple
                ? (long)first * applications : first + (applications - 1) * count;
            if (config.MaxLayer > 0 && config.OverlayType == EBuffOverlyingType.OverlyLayer)
                layers = Math.Min(layers, config.MaxLayer);
            return Math.Max(0, layers).ToString();
        }

        private static Image MakeShade(HUDBuffElement element)
        {
            var obj = new GameObject("BusNextRoundShade", typeof(RectTransform), typeof(Image));
            var shade = obj.GetComponent<Image>();
            RectTransform rect = shade.rectTransform;
            rect.SetParent(element.Image_BuffIcon.rectTransform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            shade.raycastTarget = false;
            shade.color = new Color(0.12f, 0.12f, 0.12f, 0.72f);
            return shade;
        }

        private static MethodInfo AsyncBody(Type type, string method) => AccessTools.Method(
            AccessTools.Method(type, method).GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,
            nameof(IAsyncStateMachine.MoveNext));

        [HarmonyPatch]
        private static class RoundStart
        {
            private static MethodBase TargetMethod() => AsyncBody(typeof(BattleFightContent), nameof(BattleFightContent.EnterPhase));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
#if DEP_CURRENT
            instructions.MethodReplacer(AccessTools.Method(typeof(GameNetRoleTrigger), nameof(GameNetRoleTrigger.Buff),
                new[] {typeof(BattleRole), typeof(EBuffTriggerType), typeof(object[])}),
#else
                instructions.MethodReplacer(AccessTools.Method(typeof(BattleRole), nameof(BattleRole.TriggerBuffs)),
#endif
                    AccessTools.Method(typeof(NextRoundBuffs), nameof(BeforeRoleRound)));
        }

        [HarmonyPatch]
        private static class ShowPending
        {
            private static MethodBase TargetMethod() => AsyncBody(typeof(HUDElement), nameof(HUDElement.ShowRoleBuff));

            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                FieldInfo buffList = AccessTools.Field(typeof(RoleData), nameof(RoleData.BuffList));
                MethodInfo hudBuffs = AccessTools.Method(typeof(NextRoundBuffs), nameof(HudBuffs));
                foreach (CodeInstruction instruction in instructions)
                {
                    // 仅在 HUD 合入战斗标记和待生效项。
                    if (instruction.LoadsField(buffList))
                    {
                        instruction.opcode = OpCodes.Call;
                        instruction.operand = hudBuffs;
                    }
                    yield return instruction;
                }
            }
        }

        [HarmonyPatch(typeof(UIBattlePanel), nameof(UIBattlePanel.UpdateRoleBuffShow))]
        private static class ShowWithEmptyBuffList
        {
            private static bool Prefix(BattleRole __0)
            {
                if ((__0?.Data?.BuffList?.Count ?? 0) != 0 ||
                    (FindGrants(BattleHelper.FightContent, __0) == null && DisplayMark(__0) == null))
                    return true;
                RefreshHud(__0);
                return false;
            }
        }

        [HarmonyPatch(typeof(HUDBuffElement), nameof(HUDBuffElement.UpdateBuffLayerShow), new Type[0])]
        private static class ShadePending
        {
            private static void Postfix(HUDBuffElement __instance)
            {
                if (__instance.Buff is Preview preview)
                {
                    if (preview.LayerText != null) __instance.Text_Round.text = preview.LayerText;
                    Image icon = __instance.Image_BuffIcon;
                    Image shade = Shades.GetValue(__instance, MakeShade);
                    shade.sprite = icon.sprite;
                    shade.type = icon.type;
                    shade.preserveAspect = icon.preserveAspect;
                    shade.gameObject.SetActive(icon.sprite != null);
                }
                else ClearShade(__instance);
            }
        }

        [HarmonyPatch(typeof(HUDBuffElement), nameof(HUDBuffElement.Reset))]
        private static class ResetShade
        {
            private static void Postfix(HUDBuffElement __instance) => ClearShade(__instance);
        }

        private static void ClearShade(HUDBuffElement __instance)
        {
            if (Shades.TryGetValue(__instance, out Image shade) && shade != null) shade.gameObject.SetActive(false);
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs))]
        private static class ClearRole
        {
            private static void Prefix(BattleRole __instance, EBuffTriggerType __0)
            {
                if ((__0 == EBuffTriggerType.Death || __0 == EBuffTriggerType.BattleEnd) &&
                    BattleHelper.FightContent is BattleFightContent fight && Pending.TryGetValue(fight, out var roles) &&
                    roles.Remove(__instance)) RefreshHud(__instance);
            }
        }

        [HarmonyPatch]
        private static class ClearFight
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UnInstall));
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart));
            }

            private static void Prefix(BattleFightContent __instance) => Pending.Remove(__instance);
        }
    }
}
