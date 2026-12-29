// 模拟原版的带来源数值、状态实例和异步回调。这里只记录原游戏调用，不代替补丁做规则判定。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;

namespace GamePlayEvent { public class Marker { } }
namespace Game.SkillData { public enum EDamageType { Ordinary, Magic, Explosion } }
public enum EBuffTriggerType { BeforeRoundStart, Damage, ActionStart, ActionEnd, RoundEnd, BattleEnd, Stable, RoundStart }
public enum EBuffOverlyingType { None, OverlyLayer }
public enum ESanState { Normal, Weak, Collapse }
public enum EExploreSkill { Occultism, Combat, LongRange, Motion }
public enum EHeroAttribute { POW }
public class Singleton<T> where T : new()
{
    public static T Instance = new();
    public static bool HasInstance = true;
}
public class LocalizationHandler { public string CurrentLanguageCode = "zh"; }
public class LocalizationBuffKeyData { public string InputText, TarKey, SheetKey; }
public partial class ResManager
{
    public ResManager Data => this;
    public ResManager BuffFactory => this;
    public ResManager CharacterBattleSkillData => this;
    public Dictionary<int,BuffTableData> Items = new();
    public BuffTableData GetConfig(int id) => Items.GetValueOrDefault(id);
}
public class DamageChangePercentTransferData
{
    public string RoleKey, SourceKey;
    public float ChangePercent;
    public List<EDamageType> DamageTypes;
}
public static partial class CoreHelper
{
    public static Task NetworkSyncMethod(BattleRole role, string name, string client, List<object> args, List<object> other)
    {
        if (args[0] is DamageChangePercentTransferData data) role.Rates.Add(data.SourceKey, data);
        else if (!role.Rates.Remove((string)args[1])) throw new InvalidOperationException();
        return Task.CompletedTask;
    }
}
namespace MOD
{
    public class BuffTableData
    {
        public int Id;
        public bool NeedDamage;
        public bool NeedDice = true;
        public int SkillType = 1;
        public List<TestTarget> TargetSelectDatas = new() { new TestTarget() };
        public List<TestEffect> EffectList = new();
        public EBattleActionType ActionType = EBattleActionType.Attack;
        public List<ChangeAttrData> Arrts = new();
        public List<BuffEventData> Events = new();
        public EBuffOverlyingType OverlayType;
        public int MaxLayer;
        public LocalizationBuffKeyData Des;
    }
    public class RoleParamVariableData<T> { public T Type; public string Value; }
    public class ChangeAttrData
    {
        public bool IsTrackSource;
        public RoleParamVariableData<ERoleExtraAttribute> RoleExAttr;
        public RoleParamVariableData<EHeroAttribute> RoleAttr;
        public RoleParamVariableData<EExploreSkill> RoleSkill;
    }
    public class BuffEventData
    {
        public EBuffTriggerType EBuffTrigger;
        public List<BaseBuffOption> Funcs = new();
    }
    public class BaseBuffOption
    {
        public enum EBuffOptionTargetType { AllAlly, AllAllyExceptSelfAndBackUp, BeHitRole, RandomNotDeadEnemy, AllEnemy, BuffTarget }
        public class BuffTargetAdditionalData { }
        public virtual Task OnAction(BuffData b, BattleRole target, object[] args) => Task.CompletedTask;
        public List<BattleRole> GetTargets(BuffData b, BattleRole target, EBuffOptionTargetType type, BuffTargetAdditionalData extra)
        {
            var f = CoreHelper.Fights[target.BattleRecordKey];
            return type switch
            {
                EBuffOptionTargetType.AllAlly => f.Allies,
                EBuffOptionTargetType.AllAllyExceptSelfAndBackUp => f.Allies.Where(t => t != target).ToList(),
                EBuffOptionTargetType.BeHitRole => new() { b.Hit },
                EBuffOptionTargetType.RandomNotDeadEnemy => f.CurWaveEnemies.Take(1).ToList(),
                EBuffOptionTargetType.AllEnemy => f.CurWaveEnemies,
                _ => new() { target }
            };
        }
    }
    public class Buff_BuffLayerOption : BaseBuffOption { }
    public class Buff_ImmuneDamageOption : BaseBuffOption { public ImmunDamageData Data; }
    public class ImmunDamageData { public bool IsOpen; public List<DamageReductionData> ReductionList; }
    public class DamageReductionData { public EDamageType Type; public int ReduceValue; }
    public class Buff_ChangeAddOrReducePercentOption : BaseBuffOption
    {
        public EBuffOptionTargetType TargetType;
        public enum EHitType { CauseDamage, BeDamaged }
        public EHitType ChangeType;
        public bool IsRemove, ChangeByValue;
        public float Percent;
        public List<EDamageType> DamageTypes;
    }
    public static class BattleRuntimeRuleDispatcher
    {
        public static Task<int> DealCalculatedDamage(BattleRole source, BattleRole target, int damage,
            EDamageType type, object skill, bool gun)
        {
            damage = TestStrikeDamage.Apply(source,target,damage,skill);
            target.Hits.Add((source,type,damage));
            return Task.FromResult(damage);
        }
    }
}
public class BuffData
{
    public Task TriggerBuff(BattleRole role,EBuffTriggerType phase,object[] args)=>Task.CompletedTask;
    BuffTableData _config;
    public BuffData(int id) { Id = id; _config = Singleton<ResManager>.Instance.GetConfig(id);
        CurLayer = id is 885135 or 885159 ? 30 : id is 885136 or 885160 ? 0 : id == 885137 ? 10 : 1; }
    public bool DisableBuff;
    public BuffTableData Config => _config;
    public int Id, CurLayer = 1;
    public string SourceKey = Guid.NewGuid().ToString("N");
    public BattleRole Hit;
    public Task ChangeLayer(BattleRole target, int delta, bool add, bool ignore) =>
        ModHooks.Fire("ChangeLayer", this, new object[] { target, delta }, () =>
        CurLayer = Math.Clamp(CurLayer + delta, 0, Id is 885135 or 885136 or 885159 or 885160 ? 30 :
            Id is 97264010 or 97264016 or 97264019 ? 99 : 10));
}
namespace Game
{
    public partial class BattleRole
    {
        public ESanState SanState;
        public bool IsAlly = true;
        public readonly Dictionary<int,BuffData> Buffs = new();
        public readonly HashSet<(int,string)> Skills = new();
        public readonly List<(BattleRole, EDamageType, int)> Hits = new();
        public readonly Dictionary<string,DamageChangePercentTransferData> Rates = new();
        public readonly Dictionary<ERoleExtraAttribute,int> Values = new();
        public int Net(ERoleExtraAttribute type) => Values.GetValueOrDefault(type);
        public Task ChangeAttr(bool on, ChangeAttrData d, string source, bool tip, bool sync)
        {
            Values[d.RoleExAttr.Type] = Net(d.RoleExAttr.Type) + int.Parse(d.RoleExAttr.Value);
            return Task.CompletedTask;
        }
        public Task AddBattleSkill(int id, bool monster, List<string> sources)
        {
            Skills.Add((id,sources.Single()));
            if (!BattleSkills.Exists(s => s.Id == id)) BattleSkills.Add(new BattleSkillData { Id = id, RoleKey = Key, SourceKey = Key + "." + id });
            return Task.CompletedTask;
        }
        public Task RemoveBattleSkill(int id, bool monster, string source)
        {
            Skills.Remove((id,source));
            if (!Skills.Any(s => s.Item1 == id)) BattleSkills.RemoveAll(s => s.Id == id);
            return Task.CompletedTask;
        }
        public BuffData GetBuff(int id) => Buffs.GetValueOrDefault(id);
        public static Func<BattleRole,int,Task> BeforeAdd;
        public async Task AddBuff(BattleRole source, int id)
        {
            if (BeforeAdd != null) await BeforeAdd(this, id);
            var buff = new BuffData(id);
            await ModHooks.Fire("AddBuff", buff, new object[] { this,source }, () => Buffs.Add(id,buff));
        }
        public Task RemoveBuff(int id, bool tip, string source)
        {
            var b = GetBuff(id);
            if (b == null || b.SourceKey != source) throw new InvalidOperationException();
            return ModHooks.Fire("RemoveBuff", b, new object[] { this }, () => Buffs.Remove(id));
        }
    }
}
