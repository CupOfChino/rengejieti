using CustomBattleBg.Status;
using System;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed class LostClashHit
    {
        // Round once per target across the whole skill, not once per strike.
        private int _rounding = 9;
        private bool _burstUsed;

        internal int Reduce(int damage)
        {
            long scaled = (long)damage + _rounding;
            _rounding = (int)(scaled % 10);
            return (int)(scaled / 10);
        }

        internal int LimitBursts(BattleRole target)
        {
            if (_burstUsed || Tremor.CountLayers(target) <= 0) return 0;
            _burstUsed = true;
            return 1;
        }
    }

    internal sealed class StrikeResolution
    {
        // 切斩刀的层数加成已在分段掷骰后处理，原生武器回调只需处理其它攻击。
        internal sealed class SegmentHit : DamageAdditionalData, IBurstHit
        {
            public Tremor.BurstFeedback Feedback { get; set; }
            internal int AttackBonusPerMille;
            internal LostClashHit LostClash;
        }

        private static readonly int[][] Dice = {
            new[] { 4, 4 }, new[] { 3, 4 }, new[] { 3, 4 }, new[] { 6, 6, 6 },
            new[] { 4, 4, 6 }, new[] { 4, 4, 6, 6 }, new[] { 0, 0, 0, 0, 0 }
        };

        private readonly BattleRole _actor;
        private BattleRole _target;
        private readonly BattleSkillData _skill;
        internal EDiceResult Result { get; set; }
        internal bool Miss { get; set; }
        internal bool HitResolved { get; private set; }
        private int _segment;
        internal bool HasFocus { get; private set; }
        internal LostClashHit LostClash { get; set; }
        private int _executionBonusPerMille;

        internal StrikeResolution(BattleRole actor, BattleRole target, BattleSkillData skill, EDiceResult result)
        {
            _actor = actor;
            _target = target;
            _skill = skill;
            Result = result;
        }

        internal async Task Begin()
        {
            if (_skill.Id == StrikeProfiles.ExecutionId)
            {
                long layers = Layers(_target, StrikeProfiles.BurnId) + (long)Tremor.CountLayers(_target);
                _executionBonusPerMille = (int)Math.Min(10, layers) * 100;
                if (_target.HaveArmor() && _target.GetArmorValue() > 0) _executionBonusPerMille *= 2;
            }
            int breath = _skill.Id switch { 885126 => 4, 885127 => 2, 885128 or 885129 => 3, _ => 0 };
            if (breath > 0) await Add(_actor, StrikeProfiles.BreathId, ValennaHeart.SkillLayers(_actor, breath));
            if (_skill.Id is not (StrikeProfiles.ExecutionId or 885126)) return;
            int san = _actor.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan);
            if (san < 2 || _actor.Data.GetRoleSanState() is ESanState.Weak or ESanState.Collapse) return;
            await _actor.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentSan, "-2"));
            await Add(_actor, StrikeProfiles.FocusId, 1);
            HasFocus = Layers(_actor, StrikeProfiles.FocusId) > 0;
        }

        internal async Task Finish()
        {
            if (!HasFocus) return;
            HasFocus = false;
            if (_actor.GetBuff(StrikeProfiles.FocusId) != null)
                await _actor.RemoveBuff(StrikeProfiles.FocusId, showChangeTip: false);
        }

        internal void SetTarget(BattleRole target) => _target = target;

        // 用实际伤害段序号判断，跳过转身等无伤动作。单次与多次引爆共用结算反馈。
        internal bool CanBurst => _skill.Id is 885125 or 885126 or 885127 or 885128 or 885129;
        internal bool NextHitBursts => BurstCount(_segment, false) > 0;

        private int BurstCount(int segment, bool critical) => (_skill.Id, segment) switch {
            (885125, 1) or (885127, 2) => 1,
            (885126, 2) => 2,
            (885128, 3) => critical ? 4 : 2,
            (885129, 4) => critical ? 5 : 3,
            _ => 0
        };

        internal Tremor.BurstFeedback CreateBurstFeedback() =>
            Miss ? null : new Tremor.BurstFeedback(_actor, new[] { _target }, synchronizeDamage: true);

        internal async Task Hit(Tremor.BurstFeedback feedback = null)
        {
            int segment = _segment++;
            if (Miss)
            {
#if DEP_CURRENT
                if (segment == 0) ValennaPrescience.ShowStrikeMiss(_target);
#endif
                await Fire(segment);
                return;
            }
            try { await ResolveHit(segment, feedback); }
            finally { feedback?.FinishTarget(_target); }
        }

        private async Task<(bool consumed, bool fired)> Fire(int segment)
        {
            int ammo = _skill.Id switch {
                885124 or 885127 when segment < 2 => 1,
                885128 when segment < 3 => 1,
                885129 when segment == 4 => Math.Min(5, Layers(_actor, StrikeProfiles.AccelBulletId)),
                _ => 0
            };
            bool consumed = ammo > 0 && Layers(_actor, StrikeProfiles.AccelBulletId) >= ammo;
            return (consumed, consumed && await ValennaKit.SpendShot(_actor, ammo));
        }

        private async Task ResolveHit(int segment, Tremor.BurstFeedback feedback)
        {
            int index = _skill.Id == 885121 ? 0 : _skill.Id - 885123;
            int sides = Dice[index][segment];
            bool execution = _skill.Id == StrikeProfiles.ExecutionId;
            if (execution) sides = Layers(_actor, StrikeProfiles.EyeChargeId) / 10 * 2;

            var (consumed, fired) = await Fire(segment);
            int amount = sides > 0 ? UnityEngine.Random.Range(1, sides + 1) : 0;
            if (execution) amount++;
            if (Layers(_actor, StrikeProfiles.BreathId) >= 6) amount++;
            int conditions = Layers(_target, StrikeProfiles.BurnId) + Tremor.CountLayers(_target);
            if (_skill.Id == 885127) amount += Math.Min(1, conditions / 6);
            if (_skill.Id == 885126 || _skill.Id == 885128 || execution) amount += Math.Min(2, conditions / 6);
            if (HasFocus && ((execution && segment == 4) || (_skill.Id == 885126 && segment == 2)))
            {
                amount += 2;
                await Finish();
            }
            if (execution && _target.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) * 2L <=
                _target.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp)) amount *= 2;
            if (fired) amount = (11 * amount + 5) / 10;
            amount = ValennaKit.BoostBlade(_actor, _target, amount);

            DamageData damage = _skill.Config.CustomDamage?.Clone();
            if (damage == null) return;
            // 武器身份供原生词缀和命中效果识别。每段基础骰与角色 DB 交给原版合并结算。
            damage.Value = amount.ToString();
            damage.DB_Bonus = StrikeProfiles.AttackDbMultiplier;
            var weapon = _skill.CurrentWeapon ?? _actor.Data.Weapons?.Find(item =>
                item?.Config?.Weapon?.AttackType == EAttackType.Melee);
            var additional = new SegmentHit
            {
                Feedback = feedback,
                AttackBonusPerMille = _executionBonusPerMille,
                LostClash = LostClash,
                SourceType = EDamageSourceType.BattleSkill,
                Weapon = weapon,
                IsWeaponDamage = weapon != null,
                DiceResult = Result,
                EnableChangeDamageValue = true
            };
            var source = new DamageSourceRecord
            {
                Source = _actor,
                SourceType = DamageSourceRecord.EDamageSourceType.BattleSkill,
                BattleSkill = _skill
            };
            var log = new BattleSkillEffectLogData
            {
                LogType = EBattleLogType.BattleSkill,
                EffectType = EBattleLogEffectType.Damage
            };
            if (_skill.Id != StrikeProfiles.ExecutionId) await LucioGuard.PrepareHit(_actor, _target);
#if DEP_CURRENT
            int points = await BattleHelper.CalculationDamage(damage, _actor, _target, additional);
#else
            int points = BattleHelper.CalculationDamage(damage, _actor, _target, additional);
#endif
            await _target.OnHit(_actor, Mathf.Max(points, 0), damage, additional, source, log);
            HitResolved = true;
            if (!StrikeSequence.CanHit(_target)) return;
            if (fired) await ValennaKit.ApplyShotHit(_actor, _target);
            await ApplyEffects(segment, consumed, additional.IsCritical || Result == EDiceResult.GreatSuccess, feedback);
        }

        private async Task ApplyEffects(int segment, bool consumed, bool critical, Tremor.BurstFeedback feedback)
        {
            int burn = (_skill.Id, segment) switch {
                (885121 or 885126, 0) or (885128, 0 or 1) or (885129, _) => 1,
                _ => 0
            };
            if (consumed && _skill.Id is 885124 or 885127 or 885128) burn++;
            int tremor = (_skill.Id, segment) switch {
                (885121, 1) when critical => 1,
                (885124 or 885127, 0 or 1) or (885126, 0) or (885129, _) => 1,
                (885125, 0) or (885126, 1) or (885128, 0 or 1) => 2,
                _ => 0
            };
            if (burn > 0)
                await Add(_target, StrikeProfiles.BurnId, LucioBattle.SkillStatusLayers(_actor, StrikeProfiles.BurnId, burn));
            if (tremor > 0)
            {
#if DEP_CURRENT
                await CustomBattleBg.Status.BattleStatus.Grant(_actor, _target, StrikeProfiles.TremorId,
                    ValennaHeart.SkillLayers(_actor, tremor, isTremor: true), true, null);
#else
                BuffData status = Singleton<ResManager>.Instance.BuffFactory.GetData(StrikeProfiles.TremorId);
                if (status?.Config != null)
                {
                    status.CurLayer = ValennaHeart.SkillLayers(_actor, tremor, isTremor: true);
                    await _target.AddBuff(_actor, status);
                }
#endif
            }
            if ((_skill.Id, segment) is (885125, 1) or (885126, 2) or (885128, 2) or (885129, 3) &&
                Tremor.CountLayers(_target) > 0)
                await Tremor.ConvertOnContact(_actor, _target, feedback?.SynchronizeDamage == true);

            int bursts = BurstCount(segment, critical);
            if (bursts > 0 && LostClash != null) bursts = LostClash.LimitBursts(_target);
            if (bursts > 0)
                await Tremor.BurstBatch(_actor, _target, bursts, feedback: feedback,
                    empowered: _skill.Id == StrikeProfiles.ExecutionId && ValennaHunt.IsMarkedBy(_actor, _target));

            if (_skill.Id == 885121 && segment == 1)
                await TriggerBurn();
        }

        private Task Add(BattleRole role, int id, int count) =>
            BattleStatus.Grant(_actor, role, id, count, true, null);

        private static int Layers(BattleRole role, int id)
        {
            BuffData buff = role.GetBuff(id);
            return buff == null || buff.DisableBuff ? 0 : Math.Max(0, buff.CurLayer);
        }

        private async Task TriggerBurn()
        {
            BuffData burn = _target.GetBuff(StrikeProfiles.BurnId);
            if (burn == null || Layers(_target, StrikeProfiles.BurnId) == 0) return;
            await burn.TriggerBuff(_target, EBuffTriggerType.RoundStart);
        }
    }
}
