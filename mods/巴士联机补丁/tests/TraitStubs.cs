using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using GamePlayEvent;
using ProjectX.Modding;

public enum EDiceValueType { None, Skill, Attr, ExtraAttr, Custom, Unite }
public enum EBattleDefenceType { None, DodgeOnly, DodgeAndStrickBack, Custom }
public enum EDamageSourceType { None, BattleSkill, Pursuit, StrickBack, Buff, Item, DamageAttrInteraction, Other }
public enum ERoleTag { BeCharmed }
public sealed class TestImmuneSkills
{
    public readonly List<int> Skills=new();
}
public static class TestStrikeDamage
{
    public static System.Action<BattleRole,int> Observe;
    public static int Apply(BattleRole source,BattleRole target,int damage,object skill)
    {
        if (!ModHooks.Before.TryGetValue("OnHit",out var hook) || hook==null) return damage;
        object result=null;
        var data=new DamageAdditionalData{SourceType=EDamageSourceType.BattleSkill};
        object[] args={source,damage,null,data,null};
        hook(target,args,ref result);
        damage=(int)args[1];
        if (skill!=null) Observe?.Invoke(target,damage);
        if (!ModHooks.Before.TryGetValue("SetDamage",out var finish) || finish==null) return damage;
        var detail=new RoleHitData{Attacker=source,AddData=data,Damage=damage};
        object[] final={(uint)damage,false,false,detail,null};
        finish(target,final,ref result);
        return (int)(uint)final[0];
    }
}
public class DamageAdditionalData
{
    public EDamageSourceType SourceType;
    public bool IsCritical;
    public bool IsWeaponDamage;
    public MOD_Dynamic_Item Weapon;
}
public class DiceResultData
{
    public string Key;
    public EDiceValueType CheckType;
    public EExploreSkill OriginSkill;
    public EHeroAttribute OriginAttr;
    public EDiceResult Result, FixedResult;
    public int CheckId, CheckValue,TmpRewardDice,TmpPunishDice;
    public bool IsNoRoll,IsSkillCompareDice;
    public bool IsSuccess=> Result is EDiceResult.Success or EDiceResult.GreatSuccess;
    public BattleRole Role=> CoreHelper.Fights.Values.SelectMany(f=>f.Allies.Concat(f.CurWaveEnemies)).FirstOrDefault(x=>x.Key==Key);
}
public class BattleDefenceData
{
    public EBattleDefenceType DefenceType;
    public DiceResultData RollDice;
}
public static partial class CoreHelper
{
    public static EDiceResult TestShot=EDiceResult.Success;
    public static int GetDiceCheckValue(BattleRole a,EExploreSkill skill)=>60;
    public static Task UpdateDiceResultData(List<DiceResultData> dice)
    {
        foreach(var d in dice)d.Result=TestShot;
        return Task.CompletedTask;
    }
}
namespace Game
{
    public partial class BattleRole
    {
        public bool IsHuman, Charmed;
        public int PositionInBattle;
        public TestImmuneSkills ImmuneSkillsData;
        public bool HaveRoleTag(ERoleTag tag)=>tag==ERoleTag.BeCharmed && Charmed;
        public BattleDefenceData CurrentDefenceData;
        public int GetArmorValue()=>Net(ERoleExtraAttribute.Armor);
        public int GetAttributeValue(EHeroAttribute attr)=>50;
    }
}
