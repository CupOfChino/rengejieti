using BusCombat;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static class SkillStyles
    {
        // 本地 9-45 技能名条。仅攻击技能登记警告，盾与试战拳只登记外观。
        internal static void Register(BusProfile profile){
            for(int id=R.First;id<=R.Funeral;id++){
                int tier=R.Tier(id);
                profile.Skills[id]=tier==1?0:tier;
                profile.SkillSins[id]=SkillSin.Wrath;
            }
            foreach(var m in K.Moves){
                if(m.Hits)profile.Skills[m.Id]=0;
                profile.SkillSins[m.Id]=m.Id switch{
                    K.Fist or K.Whip=>SkillSin.Lust,
                    K.Feast or K.Sever or K.Banquet=>SkillSin.Gluttony,
                    K.Scourge=>SkillSin.Envy,
                    K.March=>SkillSin.Gloom,
                    K.Rustle=>SkillSin.Sloth,
                    K.Heart=>SkillSin.Pride,
                    _=>SkillSin.Normal
                };
            }
            profile.SkillSins[887481]=SkillSin.Lust;
        }
    }
}
