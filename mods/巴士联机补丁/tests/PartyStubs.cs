using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;

public partial class UIBattlePanel
{
    public class Transform
    {
        public Transform gameObject => this;
        public bool activeInHierarchy;
    }
    public Transform Trans_SkillSelect = new(), Trans_TargetSelectButtons = new();
    public int Refreshes;
    public Task UpdateSkillSelectShow() { Refreshes++; return Task.CompletedTask; }
}
public class PrefabSingleton<T> where T : new() { public static T Instance = new(); }
public class UIMsgHintPanel
{
    public Task ShowPopup(string message, bool needClick) => Task.CompletedTask;
}
namespace MOD
{
    public class Buff_TriggerBattleActionEffect
    {
        public bool UseLastRecord, IsAfferentTarget;
        public int TargetType;
    }
}
namespace BattleSkillEvent
{
    public class TriggerBattleActionEffect { public bool UseLastSkillRecord; public int TargetType; }
}
public class TestTarget { public int TargetType = 2; }
public class TestEffect { public List<int> EffectOption; }
public enum EBattleActionType { None, Attack, Skill, Magic, Throw, Escape }
public enum ETargetSelect { Enemy_Single, Enemy_All }
public enum EDiceResult { None, GreatFail, Fail, Success, GreatSuccess }
public static class TestLevels { public static int GetLevel(this EDiceResult die) => (int)die; }
public class PartnerRoleData : HeroRoleData { }
public class HeroRoleData : BattleRole { }
public class PartnerData { }
public class TestRef { public string Key; }
public class TestItem : MOD_Dynamic_Item { }
public static class BuffHelper
{
    public static bool HaveImmunizationBuff(BattleRole data, int id, bool show) => data.Immune;
}
namespace Game
{
    public class HeroSkillRecord
    {
        public EBattleActionType ActionType;
        public BattleSkillData BattleSkillData;
    }
    public partial class BattleRole
    {
        public HeroSkillRecord LastSkillRecord;
        public bool IsSummonRole, IsUnableAct, Immune, BlockedTarget;
        public BattleActiveBehaviorData CurrentBehaviourData;
        public string Controller, Custom_RoleModelName;
        public int Custom_ProfessionId;
        public TestRef Custom_ModelReference;
        public object ConfigData;
        public List<TestItem> Equips = new();
        public List<TestItem> Weapons = new();
        public List<BattleSkillData> BattleSkills = new();
        public bool CheckCanBeSelectedAsTarget(BattleRole actor) => !BlockedTarget && !IsDeath && !IsRemoved && !IsEscape;
        public int GetRoleExtraAttrMaxValue(ERoleExtraAttribute attr) => 10;
    }
}
namespace Game.SkillData
{
    public partial class BattleSkillData
    {
        public TestItem CurrentWeapon;
        public int Id;
        public string RoleKey, SourceKey;
        public BuffTableData Config => Singleton<ResManager>.Instance.GetConfig(Id);
        public void Reload(string key) { RoleKey = key; SourceKey = key + "." + Id; }
        public static Action<BattleRole> BeforeReady;
        public Task ReloadWeapon(BattleRole role) { BeforeReady?.Invoke(role); return Task.CompletedTask; }
    }
}
public class SkillInfoElementData
{
    public string RoleKey, SkillSourceKey;
    public List<BattleRole> Targets;
    public object ConditionTable;
    public BattleSkillData Skill => CoreHelper.Fights.Values.SelectMany(f => f.Allies).First(a => a.Key == RoleKey)
        .BattleSkills.Find(x => x.SourceKey == SkillSourceKey);
}
public class BattleSkillSelectElement
{
    public bool Masked;
    public string RoleKey;
    public BattleSkillData SkillData;
    public class Label { public string text = "技能"; }
    public Label Text_SkillName = new();
}
public partial class BattleActiveBehaviorData
{
    public string Key, BattleSkillDataSourceKey;
    public EBattleActionType ActionType;
    public ETargetSelect TargetSelectType;
    public DiceResultData RollDice = new();
    public List<string> TargetsKey = new();
    public BattleSkillData TemporarySkillData, MagicData;
    public BattleSkillData BattleSkillData { get => TemporarySkillData; set => TemporarySkillData = value; }
    public bool IsAttackAction => ActionType == EBattleActionType.Attack;
    BattleRole actor;
    public BattleRole Self
    {
        get => actor ?? CoreHelper.Fights.Values.SelectMany(f => f.Allies).FirstOrDefault(a => a.Key == Key);
        set { actor = value; Key = value.Key; }
    }
    public List<BattleRole> Targets => CoreHelper.Fights[Self.BattleRecordKey].CurWaveEnemies.Concat(CoreHelper.Fights[Self.BattleRecordKey].Allies)
        .Where(t => TargetsKey.Contains(t.Key)).ToList();
    public static List<BattleActiveBehaviorData> Runs = new();
    public Task Fire(EBattleSkillTrigger trigger) => ModHooks.Fire("TriggeOptionEffect", this, new object[] { trigger, null, null });
    public Task Check(EDiceResult result) => ModHooks.Fire("ActionEffectProcess", this,
        new object[] { result, Targets, false, false, null, false, null, false, null, false });
    public async Task Run()
    {
        Runs.Add(this);
        await Fire(EBattleSkillTrigger.ActionStart);
        await Check(EDiceResult.Success);
        await Fire(EBattleSkillTrigger.ActionEnd);
    }
}
