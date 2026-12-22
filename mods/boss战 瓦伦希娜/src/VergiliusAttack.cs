#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using B = BusCombat.BattleStatus;
using R = ValennaBattle.VergiliusRules;

namespace ValennaBattle
{
    // 原生负责每个目标各自的对抗和命中。整招只记录一次使用成本，命中结果分段交给同一条分镜。
    internal sealed class VergiliusAttack
    {
        private static readonly ConditionalWeakTable<BattleActiveBehaviorData,VergiliusAttack> Active = new();
        private sealed class SwordUse { internal int Round=-1; internal int Recovery; }
        private static readonly ConditionalWeakTable<BattleRole,SwordUse> SwordUses = new();
        private readonly Dictionary<BattleRole,int> _power = new();
        private readonly Dictionary<BattleRole,EDiceResult> _results = new();
        private readonly BattleFightContent _fight;
        private readonly BattleSkillData _skill;
        private readonly BattleRole _owner;
        private readonly int _shin;
        private bool _offense, _played, _spoken;
        private readonly bool _counter;
        private int _carry=1;
        private readonly HashSet<BattleRole> _attempted = new();
        private sealed class Segment : DamageAdditionalData
        {
            internal int Shin;
            internal bool Landed;
        }

        private static int Stacks(BattleRole role) => B.Layers(role,B.BurnId)+B.Layers(role,B.BleedId);
        private static bool Armed(BattleRole role) => role?.Data?.Weapons?.Exists(w=>ValennaKit.IsItem(w,R.Sword))==true;
        private VergiliusAttack(BattleActiveBehaviorData a)
            : this(a.Self,a.BattleSkillData,a.Targets??new List<BattleRole>(),false) { }

        private VergiliusAttack(BattleRole actor,BattleSkillData skill,IEnumerable<BattleRole> targets,bool counter)
        {
            _fight=BattleHelper.FightContent;
            _owner=actor;
            _skill=skill;
            _counter=counter;
            foreach(var target in targets.Where(t=>t!=null && t.IsAlly!=_owner.IsAlly))
                _power[target]=R.Power(_skill.Id,B.Layers(target,B.BurnId),B.Layers(target,B.BleedId));
            if(_owner.Data.GetRoleSanState() is not (ESanState.Weak or ESanState.Collapse))
                _shin=R.Shin(_skill.Id);
        }

        [HarmonyPatch(typeof(RoleData),nameof(RoleData.GetDiceBorderAddValue))]
        private static class RedGazeRanks
        {
            private static void Postfix(RoleData __instance,EDiceResult __0,EExploreSkill __2,ref int __result)
            {
                if(__2==EExploreSkill.Combat && __0 is EDiceResult.DiffSuc or EDiceResult.GreatSuccess &&
                    __instance.ConfigId==R.Guide && __instance.Role?.GetTraitData(885413)!=null)
                    __result+=10;
            }
        }

        // 原版已判定本次闪避允许回击。只借用切割的配置，不改两槽的指向、行动状态或轮次。
        internal static async Task DodgeCounter(BattleRole guide,BattleRole attacker)
        {
            var skill=guide.Data.BattleSkills?.Find(s=>s?.Id==885402)
                ?? new BattleSkillData{RoleKey=guide.Key,Id=885402};
            if(skill.Config==null)skill.Reload(guide.Key);
            if(skill.Config==null){ValennaPlugin.Instance.Warn("闪避反击缺少灼热切割 885402");return;}
            var strike=new VergiliusAttack(guide,skill,new[]{attacker},true);
            if(!strike.Alive() || !LucioBattle.IsPresent(attacker))return;
            await guide.TriggerBuffs(EBuffTriggerType.StrickBackStart);
            try
            {
                if(!strike.Alive() || !LucioBattle.IsPresent(attacker))return;
                strike._attempted.Add(attacker);
                strike._results[attacker]=EDiceResult.Success;
                ValennaPlugin.Instance.Report("维吉里乌斯闪避反击 灼热切割 伤害减半");
                await strike.Start(Task.CompletedTask);
                await strike.Finish(Task.CompletedTask);
            }
            finally
            {
                if(strike.Alive())await guide.TriggerBuffs(EBuffTriggerType.StrickBackFinish);
            }
        }

        // 同一招内的半点余量交替进退，三段物伤和末段追加火伤合计只取整一次。
        private int Points(int value) => _counter ? R.CounterPoints(value,ref _carry) : Math.Max(0,value);

        internal static int Dice(DiceResultData dice,List<DiceResultData> rolls,bool clash,bool dodge)
        {
            var role=dice.Role;
            if(role==null || !BattleHelper.IsInBattle) return 0;
            if(dodge)
            {
                var attacker=rolls?.FirstOrDefault(r=>r?.Role!=null && r.Role.IsAlly!=role.IsAlly)?.Role;
                if(attacker?.CurrentBehaviourData is { IsRunning:true } attack && attack.Targets.Contains(role) &&
                    attack.IsAttackAction && attack.MagicData==null && Armed(attacker)) return -R.DodgePenalty(Stacks(role));
            }
            if(!clash || dice.CheckId!=(int)EExploreSkill.Combat ||
                role.CurrentBehaviourData is not { IsRunning:true } a || !ReferenceEquals(a.RollDice,dice) ||
                !Active.TryGetValue(a,out var use)) return 0;
            var opponent=rolls?.FirstOrDefault(r=>r?.Role!=null && use._power.ContainsKey(r.Role))?.Role ??
                a.Targets.FirstOrDefault(t=>use._power.ContainsKey(t));
            return opponent==null ? 0 : 10*Math.Min(2+R.Shin(use._skill.Id),Stacks(opponent))+5*use._shin;
        }

        internal static int Bonus(BattleRole actor,DamageAdditionalData data)
        {
            if(!ValennaBossBattle.IsGuide(actor))return 0;
            return (B.Layers(actor,R.Heart)>0 ? 50 : 0)+(data is Segment segment ? segment.Shin*15 : 0);
        }

        private async Task Start(Task prior)
        {
            await prior;
            if (!Alive()) return;
            if(_shin>0)
                await _owner.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentSan,(-_shin).ToString()),playAnim:false);
            // 血泪不触发受击或反击。屏障用尽后，溢出的部分最多扣至 1 HP。
            var shield=_owner.GetBuff(R.Screen);
            int available=shield!=null && !shield.DisableBuff ? Math.Max(0,shield.CurLayer) : 0;
            int loss=R.TearCost(_owner.Data.Hp.Value,_owner.Data.Hp.MaxValue,available);
            int cost=loss;
            int absorbed=Math.Min(available,loss);
            if(absorbed>0)
            {
                shield.CurLayer-=absorbed;
                ValennaBossBattle.RefreshSupportHud(_owner);
                loss-=absorbed;
            }
            if(loss>0) await _owner.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,(-loss).ToString()),playAnim:false,showChangeTip:false);
            // 按实际消耗合并跳一次数字，纯屏障支付也能看到，不调用受击或反击。
            if(cost>0 && _owner.Model!=null)
                _owner.Model.Hud?.ShowHudNum(cost,_owner.Model.transform,isHit:true);
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData),"TriggerHandOptionEffect")]
        private static class Use
        {
            private static void Postfix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,ref Task __result)
            {
                var a=__instance;
                __result=BeforeEnemyRoll(__result,a,__0);
                if(__0==EBattleSkillTrigger.ActionStart)
                {
                    Active.Remove(a);
                    if(ValennaBossBattle.IsGuide(a.Self) && R.IsMove(a.BattleSkillData?.Id??0))
                    {
                        var use=new VergiliusAttack(a);
                        Active.Add(a,use);
                        __result=use.Start(__result);
                    }
                }
                else if(__0==EBattleSkillTrigger.BeforeDiceCheck && !Active.TryGetValue(a,out _) &&
                        ValennaBossBattle.IsGuide(a.Self) && R.IsMove(a.BattleSkillData?.Id??0))
                    __result=Active.GetValue(a,x=>new VergiliusAttack(x)).Start(__result);
                else if(__0==EBattleSkillTrigger.ActionEnd && Active.TryGetValue(a,out var attack))
                {
                    Active.Remove(a);
                    __result=attack.Finish(__result);
                }
            }
        }

        internal static void Evaded(BattleActiveBehaviorData action)
        {
            if (Active.TryGetValue(action, out var use)) use.Speak("guideEvaded");
        }

        private void Speak(string key)
        {
            if (!_spoken) _spoken = ValennaEventAudio.GuideLine(key, _owner);
        }

        // 对抗和单方攻击都经过实际效果结算。按目标收齐，单体当场起手，群攻只播一遍。
        internal static Task Resolve(BattleActiveBehaviorData a, EDiceResult result, List<BattleRole> targets, HashSet<BattleRole> dodged)
        {
            Task prior=Task.CompletedTask;
            if(!Active.TryGetValue(a,out var use))
            {
                use=Active.GetValue(a,x=>new VergiliusAttack(x));
                prior=use.Start(prior);
            }
            if(use._played)return prior;
            foreach(var t in targets)
            {
                if(!LucioBattle.IsPresent(t) || t.IsAlly==use._owner.IsAlly)continue;
                use._attempted.Add(t);
                if(dodged.Contains(t) && ValennaBossEncounter.IsBoss(t)) use.Speak("guideEvaded");
                if(!use._power.ContainsKey(t))
                    use._power[t]=R.Power(use._skill.Id,B.Layers(t,B.BurnId),B.Layers(t,B.BleedId));
                if(R.Lands(result.GetLevel()>=EDiceResult.Success.GetLevel(),dodged.Contains(t)))
                    use._results[t]=result;
                else use._results.Remove(t);
            }
            if(use._attempted.Count==0 || (R.Capacity(use._skill.Id)>1 &&
                use._power.Keys.Any(t=>LucioBattle.IsPresent(t) && !use._attempted.Contains(t))))return prior;
            return use.Finish(prior);
        }

        private bool Alive() => _fight==BattleHelper.FightContent && StrikeSequence.CanContinueBattle(_fight) &&
            LucioBattle.IsPresent(_owner) && !BattleHelper.GameOptionIsBreak;

        private async Task Finish(Task prior)
        {
            if(_played){await prior;return;}
            _played=true;
            await prior;
            if(!Alive())return;
            var targets=(_attempted.Count==0 ? _power.Keys.AsEnumerable() : _attempted).Where(LucioBattle.IsPresent).ToArray();
            if(targets.Length==0)return;
            await VergiliusFilm.Play(_owner,targets,_skill.Id,_shin,Alive,_results.ContainsKey,Hit);
        }

        private async Task Hit(int segment)
        {
            if(!Alive())return;
            foreach(var t in _results.Keys.ToArray())
            {
                if(!Alive() || !LucioBattle.IsPresent(t))continue;
                await LucioGuard.PrepareHit(_owner,t);
                if(!Alive() || !LucioBattle.IsPresent(t))continue;
                var damage=_skill.Config.CustomDamage.Clone();
                damage.Value=(BattleHelper.RandomRange(1,7)+_power[t]+_shin).ToString();
                damage.DB_Bonus=StrikeProfiles.AttackDbMultiplier;
                var weapon=_owner.Data.Weapons?.Find(w=>ValennaKit.IsItem(w,R.Sword));
                var extra=new Segment{Shin=_shin,Weapon=weapon,DiceResult=_results[t],IsWeaponDamage=weapon!=null,
                    EnableChangeDamageValue=true,SourceType=EDamageSourceType.BattleSkill};
                var source=new DamageSourceRecord{Source=_owner,BattleSkill=_skill,SourceType=DamageSourceRecord.EDamageSourceType.BattleSkill};
                var log=new BattleSkillEffectLogData{LogType=EBattleLogType.BattleSkill,EffectType=EBattleLogEffectType.Damage};
                int points=await BattleHelper.CalculationDamage(damage,_owner,t,extra);
                int hp=t.Data.Hp.Value;
                await t.OnHit(_owner,Points(points),damage,extra,source,log);
                if(!extra.Landed || !Alive()) continue;
                if(ValennaBossEncounter.IsBoss(t)) Speak("guideLanded");
                await Recover(_owner,hp-t.Data.Hp.Value);
                if(!LucioBattle.IsPresent(t))continue;
                if(segment==0 || (segment==1 && _skill.Id is not (885403 or 885404)))
                    await B.Grant(_owner,t,B.BurnId);
                if(segment==1)
                {
                    if(_skill.Id is 885403 or 885404) await B.Grant(_owner,t,B.VulnerableId);
                    if(_skill.Id==885404 && !_offense)
                        _offense=ValennaNextRoundBuffs.Queue(_owner,_owner,B.AttackLevelId,3);
                    if(_skill.Id==885405) ValennaNextRoundBuffs.Queue(_owner,t,B.DefenceLevelDownId,3);
                }
                if(segment>=2 && t.GetBuff(B.BurnId) is BuffData burn && B.Layers(t,B.BurnId)>0)
                {
                    var fire=new DamageData{DamageType=EDamageType.Explosion,Value=burn.CurLayer.ToString()};
                    var add=new DamageAdditionalData{SourceType=EDamageSourceType.BattleSkill,EnableChangeDamageValue=true};
                    int fireDamage=Points(await BattleHelper.CalculationDamage(fire,_owner,t,add));
                    var hit=new RoleHitData(fire,add,Math.Max(0,fireDamage),0,false){Attacker=_owner,Target=t};
                    int before=t.Data.Hp.Value;
                    await t.SetDamage((uint)Math.Max(0,fireDamage),playAnim:false,hitData:hit);
                    await Recover(_owner,before-t.Data.Hp.Value);
                    if(ReferenceEquals(burn,t.GetBuff(B.BurnId)))await burn.ChangeLayer(t,-1);
                }
                if(weapon!=null && LucioBattle.IsPresent(t))await Blade(_owner,t);
            }
        }

        internal static void Contact(RoleHitData hit)
        {
            if(hit?.AddData is Segment segment)segment.Landed=true;
        }

        private static async Task Recover(BattleRole actor,int damage)
        {
            if(damage<=0 || !LucioBattle.IsPresent(actor))return;
            var state=SwordUses.GetValue(actor,_=>new SwordUse());
            state.Recovery+=damage;
            int restore=state.Recovery/10;
            state.Recovery%=10;
            if(restore>0 && actor.Data.Hp.Value<actor.Data.Hp.MaxValue)
                await actor.Data.ChangeAttr(true,new ChangeAttrData(ERoleExtraAttribute.CurrentHp,restore.ToString()),playAnim:false);
        }

        private static async Task Blade(BattleRole actor,BattleRole target)
        {
            int round=BattleHelper.FightContent.Round;
            var use=SwordUses.GetValue(actor,_=>new SwordUse());
            bool first=use.Round!=round;
            use.Round=round;
            await B.GrantLayers(actor,target,R.Heat,first?2:1,true,null);
            if(first && B.Layers(target,B.BurnId)>0 && target.GetBuff(B.BurnId) is BuffData burn)
                await burn.TriggerBuff(target,EBuffTriggerType.RoundStart);
        }

        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.OnHit))]
        private static class BasicSword
        {
            private static void Postfix(BattleRole __instance,BattleRole __0,DamageAdditionalData __3,ref Task __result,bool __runOriginal)
            {
                if(__runOriginal && __3 is not Segment && __3?.IsWeaponDamage==true && ValennaKit.IsItem(__3.Weapon,R.Sword)
                    && __0!=null && __instance.IsAlly!=__0.IsAlly) __result=Apply(__result,__0,__instance);
            }
            private static async Task Apply(Task prior,BattleRole source,BattleRole target)
            {
                await prior;
                if(LucioBattle.IsPresent(target) && LucioBattle.IsPresent(source)) await Blade(source,target);
            }
        }

        private static readonly ConditionalWeakTable<BattleActiveBehaviorData,R.GazeUse> GazeActions = new();
        internal static void EndGaze(BattleActiveBehaviorData action) => GazeActions.Remove(action);

        // 等待虚弱实际入表才放行技能的使用事件。已完成的同招任务直接放行，不再调度。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[]{typeof(EBattleSkillTrigger),typeof(ParamTransmitionData),typeof(DiceResultData)})]
        private static class GazeStart
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(BattleActiveBehaviorData __instance,EBattleSkillTrigger __0,
                ParamTransmitionData __1,DiceResultData __2,ref Task __result)
            {
                var ready=BeforeEnemyRoll(Task.CompletedTask,__instance,__0);
                if(ready.Status==TaskStatus.RanToCompletion)return true;
                __result=Resume(ready,__instance,__0,__1,__2,BattleHelper.FightContent);
                return false;
            }

            private static async Task Resume(Task ready,BattleActiveBehaviorData action,EBattleSkillTrigger trigger,
                ParamTransmitionData data,DiceResultData dice,BattleFightContent fight)
            {
                await ready;
                if(!ReferenceEquals(fight,BattleHelper.FightContent) || BattleHelper.GameOptionIsBreak ||
                    !LucioBattle.IsPresent(action.Self))return;
                await action.TriggeOptionEffect(trigger,data,dice);
            }
        }

        // 正式版通过三参入口开始行动，掷骰和个别脚本招式直接进入五参入口。
        // 只在实际行动中判断。里恩会在同一 action 上反复换目标、掷骰和重投。
        private static Task BeforeEnemyRoll(Task prior,BattleActiveBehaviorData action,EBattleSkillTrigger trigger)
        {
            if(trigger==EBattleSkillTrigger.ActionEnd) { EndGaze(action); return prior; }
            if(trigger is not (EBattleSkillTrigger.ActionStart or EBattleSkillTrigger.Attack or EBattleSkillTrigger.BeforeDiceCheck)
                || !BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                action.Self is not { IsAlly:false } actor) return prior;
            bool rolling=trigger==EBattleSkillTrigger.BeforeDiceCheck;
            if(rolling && !action.IsRunning)return prior;
            var targets=rolling && action.CurDiceCheckTargets?.Count>0 ? action.CurDiceCheckTargets : action.Targets;
            var guide=targets?.Find(ValennaBossBattle.IsGuide);
            if(guide==null || !LucioBattle.IsPresent(guide) || !LucioBattle.IsPresent(actor)) return prior;
            if(!rolling && !ValennaPrescience.IsHostileAction(action) &&
                action.TargetSelectType is not (ETargetSelect.Enemy_Single or ETargetSelect.Enemy_All or ETargetSelect.Enemy_Random))
                return prior;
            var counter=Reprisal.Value;
            var use=GazeActions.GetValue(action,_=>counter?.Actor==actor && counter.Target==guide ? counter.Use : new R.GazeUse());
            return AwaitGaze(prior,use,actor,guide);
        }

        // 只记录原生反击的真实双方。被黑手套或其它规则取消的反击不会进入 StrickBackStart。
        private sealed class CounterScope
        {
            internal BattleRole Actor,Target;
            internal readonly R.GazeUse Use=new();
        }
        private static readonly System.Threading.AsyncLocal<CounterScope> Reprisal=new();
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.StrickBackProcess))]
        private static class CounterTarget
        {
            [HarmonyPriority(Priority.First+1)]
            private static void Prefix(BattleRole __0,BattleRole __1,out CounterScope __state)
            {
                __state=Reprisal.Value;
                Reprisal.Value=__0?.IsAlly==false && ValennaBossBattle.IsGuide(__1)
                    ? new CounterScope{Actor=__0,Target=__1} : null;
            }
            private static void Finalizer(CounterScope __state) => Reprisal.Value=__state;
        }

        internal static Task BeforeCounter(Task prior,BattleRole actor)
        {
            var counter=Reprisal.Value;
            return counter?.Actor==actor ? AwaitGaze(prior,counter.Use,actor,counter.Target) : prior;
        }

        private static async Task AwaitGaze(Task previous,R.GazeUse use,BattleRole actor,BattleRole target)
        {
            await previous;
            await use.Once(()=>ApplyWeak(actor,target));
        }

        // 脚本反击可能由原生反击改写。共用其发放任务，独立发动的解兔和测量各算一次。
        internal static Task CounterGaze(BattleRole attacker,BattleRole target)
        {
            var counter=Reprisal.Value;
            return counter?.Actor==attacker && counter.Target==target
                ? counter.Use.Once(()=>ApplyWeak(attacker,target)) : ApplyWeak(attacker,target);
        }

        private static async Task ApplyWeak(BattleRole attacker,BattleRole target)
        {
            if(BattleHelper.IsInBattle && !BattleHelper.GameOptionIsBreak && ValennaBossBattle.IsGuide(target) &&
                target.GetTraitData(885413)!=null && LucioBattle.IsPresent(target) && LucioBattle.IsPresent(attacker) &&
                attacker.IsAlly!=target.IsAlly) await B.Grant(target,attacker,B.WeakId);
        }
    }
}
#endif
