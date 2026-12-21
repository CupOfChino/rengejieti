using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        internal sealed class Segment : DamageAdditionalData {
            public int Percent, Flat;
            public bool Scythe;
            public int BaseDamage, BonusUnits;
        }
        // 交给框架的同一次 SetDamage 处理倍率、飘字和扣层。空标记永不挂到角色身上，
        // Poise.Consume 仅在原呼吸法实例仍在时扣层，零层也能按普通暴击结算。
        [HarmonyPatch(typeof(Poise),"TryCritical")]
        static class ScytheCritical {
            static readonly BuffData WithoutBreath=new();
            static bool Prefix(BattleRole __0,DamageAdditionalData __1,int __3,ref BuffData __result){
                if(__1 is not Segment{Scythe:true,IsCritical:false}||__3<=0||!BattleHelper.IsInBattle)return true;
                var breath=__0.GetBuff(B.BreathId);
                __result=breath is {DisableBuff:false,CurLayer:>0}?breath:WithoutBreath;
                return false;
            }
        }
        static readonly ConditionalWeakTable<object,Dictionary<(BattleRole,DamageData),int>> Computed=new();
        static bool Spent(BattleRole x, DamageData d,DamageAdditionalData e){
            object key=(object)e??d;
            if(key==null||!Computed.TryGetValue(key,out var v)||!v.TryGetValue((x,d),out int n))return false;
            if(n==1)v.Remove((x,d));else v[(x,d)]=n-1;return true;
        }
        static bool IndexRole(RoleData data){
#if DEP_CURRENT
            // 新职业仅作建卡标记，其余模组的同名职业仍按原规则处理。
            if(data?.Custom_ProfessionId==InvestigatorCareer)return IsRienInvestigator(data);
#endif
            var tags=data?.ConfigData?.CustomTags;
            if(tags!=null&&(tags.Contains("食指")||tags.Exists(Rules.IndexProfession)))return true;
            var name=data?.ProfessionName;
            return name!=null&&(Rules.IndexProfession(name.InputText)||
                !string.IsNullOrEmpty(name.TarKey)&&Rules.IndexProfession(name.GetValueByChinese()));
        }
        static bool Index(BattleRole x)=>Mine(x)||Has(x,Father)||IndexRole(x?.Data);
        // 保留原生的正向和反向标签条件。只在查询时识别职业，避免修改共用角色模板。
        [HarmonyPatch(typeof(RoleCustomTagCheck),nameof(RoleCustomTagCheck.IsReach))]
        static class IndexTag {
            static bool Prefix(RoleCustomTagCheck __instance,MOD_Entity_BaseUnit __0,ref bool __result){
                if(__instance.CheckTag!="食指")return true;
                var target=__instance.Target.GetTargetRole(__0);
                var data=target==null?null:target.GetRoleData();
                __result=data!=null&&IndexRole(data)==__instance.IsExit;
                return false;
            }
        }
        static int Stock(BattleRole x,BattleRole y)=>Layers(x,B.BreathId)+Layers(y,Sinking);
        static int Incoming(int n,BattleRole a,BattleRole b,bool attack){
            if(n<=0||b?.Data==null)return n;
            if(IsRoofBoss(b))return Rules.Scale(n,Unmasked(b)?250:500);
            if(attack&&a!=null&&a.IsAlly!=b.IsAlly){
                if(Wears(b,Staff))n=Rules.Scale(n,1000-50*Math.Min(10,Stock(b,a)));
                if(Wears(b,Shield)&&Layers(a,Mark)>0)n=Rules.Scale(n,750);
            }
            // 换面时即使状态短暂共存，也只应用一次当前形态的减伤。
            int mask=Layers(b,Wound)>0?600:Layers(b,Concealed)>0?750:1000;
            return Rules.Scale(n,mask);
        }
        static int Raw(int n,BattleRole a,BattleRole b,DamageData d,DamageAdditionalData e){
            if(!BattleHelper.IsInBattle)return n;
            if(e is Segment part)n+=part.Flat;
            if(a!=null&&b!=null&&a.IsAlly!=b.IsAlly){
                if(Layers(a,Mark)>0&&Index(b))n-=Rng.Range(1,3);
            }
            return Math.Max(0,n);
        }
        // 只提供角色、装备与本段技能的值。框架统一处理攻击强化、等级差、易损和取整。
        static bool Attack(DamageAdditionalData e)=>e is Segment||e?.IsWeaponDamage==true||
            e?.SourceType is EDamageSourceType.BattleSkill or EDamageSourceType.Pursuit or EDamageSourceType.StrickBack;
        static (int Flat,int Permille) PersonalBonus(DamageStep step){
            var a=step.Source;var b=step.Target;
            if(a?.Data==null||b?.Data==null||a.IsAlly==b.IsAlly)return default;
            int bonus=Attack(step.Extra)&&Wears(a,Staff)?Rules.StaffBonus(Stock(a,b)):0;
            if(IsRoofBoss(b)&&a==StateFor(b)?.Mistaken){
                if(HasBlade(a))bonus+=1000;
                if(Attack(step.Extra)&&Layers(a,Linked)>0)bonus+=250+50*(StateFor(b)?.Roof?.LinkBonus??0);
            }
            if(IsRoofBoss(b)&&Unmasked(b)&&Attack(step.Extra)){
                var skill=a.CurrentBehaviourData?.BattleSkillData?.Config;
                var links=skill?.BuffsLink;
                string body=skill?.Description?.InputText??"";
                bool bleed=links?.Contains(B.BleedId)==true||body.Contains("流血")||
                    body.IndexOf("Bleed",StringComparison.OrdinalIgnoreCase)>=0;
                bool burn=links?.Contains(B.BurnId)==true||body.Contains("燃烧")||body.Contains("烧伤")||
                    body.IndexOf("Burn",StringComparison.OrdinalIgnoreCase)>=0;
                bonus+=bleed&&burn?150:bleed||burn?100:0;
            }
            bool mark=Layers(b,Mark)>0,heart=Layers(a,Heart)>0;
            int guard=Layers(a,Blessing);
            if(IsRoofBoss(a)){
                bool open=Unmasked(a);
                bonus+=RoofRules.Bonus(open,guard,mark)+(mark?100:0);
                if(step.Extra?.IsCritical==true&&IsAddicted(a))bonus+=250;
                if(heart)bonus+=10*Math.Min(30,Math.Max(0,(San(a)-San(b))/2));
                bonus-=open?250:150; // 伤口按形态只扣一次，不随层数叠加。
                bonus-=100*Layers(a,DamageDown);
            }else if((mark||guard>0||heart)&&Index(a))
                bonus+=Rules.IndexBonus(mark,guard,heart?San(a)-San(b):0);
            if(step.Extra is Segment part)bonus+=10*part.Percent;
            return (0,bonus);
        }
        static int Reduce(DamageStep step,int n){
            var a=step.Source;var b=step.Target;var e=step.Extra;var d=step.Data;
            if(e is Segment part){
                part.BaseDamage=step.BaseDamage;
                part.BonusUnits=step.BonusPermille;
            }
            if(a?.Data!=null&&a.IsAlly!=b.IsAlly&&Wears(a,Limit))n=Rules.Scale(n,100);
            n=Incoming(n,a,b,Attack(e));
            if(Wears(b,Staff)||Wears(b,Mask)||Wears(b,Shield)||Layers(b,Wound)+Layers(b,Concealed)>0){
                var values=Computed.GetOrCreateValue((object)e??d);
                values.TryGetValue((b,d),out int times);values[(b,d)]=times+1;
            }
            return n;
        }
        // 原版致命一击绕过 CalculateReducDamage，沿用单独的角色修正。
        static int Lethal(int n,BattleRole a,BattleRole b,DamageData d,DamageAdditionalData e){
            if(!BattleHelper.IsInBattle||b?.Data==null)return n;
            var step=new DamageStep(a,b,d,e);
            return Reduce(step,DamageStep.Calculate(n,0,PersonalBonus(step).Permille));
        }

#if DEP_CURRENT
        [HarmonyPatch]
        static class DiceHook{
            static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.Method(typeof(BattleHelper),
                nameof(BattleHelper.CalculationDamage)).GetCustomAttribute<AsyncStateMachineAttribute>().StateMachineType,"MoveNext");
#else
        [HarmonyPatch(typeof(BattleHelper),nameof(BattleHelper.CalculationDamage))]
        static class DiceHook{
#endif
            [HarmonyPriority(Priority.Last)]
#if DEP_CURRENT
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> source,MethodBase __originalMethod){
#else
            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> source){
#endif
                var c=source.ToList();
                int roll=c.FindIndex(i=>i.operand is MethodInfo m&&m.Name==nameof(BattleHelper.GetDiceResult));
                int raw=c.FindIndex(Math.Max(0,roll+1),i=>i.Calls(AccessTools.Method(typeof(Mathf),nameof(Mathf.Abs),new[]{typeof(int)})));
                int hp=c.FindIndex(i=>i.Calls(AccessTools.Method(typeof(RoleData),nameof(RoleData.GetRoleExtraAttrMaxValue))));
                if(roll<0||raw<0||hp<0||!c[hp+1].LoadsConstant(1)||c[hp+2].opcode!=OpCodes.Add)
                    throw new InvalidOperationException("里恩伤害骰入口与当前版本不匹配");
                for(int i=0;i<c.Count;i++){
                    yield return c[i];
                    if(i!=raw&&i!=hp+2)continue;
#if DEP_CURRENT
                    foreach(string field in new[]{"source","target","damageData","addData"}){
                        yield return new CodeInstruction(OpCodes.Ldarg_0);
                        yield return new CodeInstruction(OpCodes.Ldfld,AccessTools.Field(__originalMethod.DeclaringType,field));
                    }
#else
                    yield return new CodeInstruction(OpCodes.Ldarg_1);
                    yield return new CodeInstruction(OpCodes.Ldarg_2);
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Ldarg_3);
#endif
                    yield return new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(Rien),i==raw?nameof(Raw):nameof(Lethal)));
                }
            }
        }
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.Speed),MethodType.Getter)]
        static class Speed{
            static void Postfix(RoleData __instance,ref int __result){
                var x=__instance.Role;
                if(IsRoofBoss(x)){
                    if(Layers(x,Heart)>0)__result+=50;
                    if(IsAddicted(x))__result+=25;
                    if(StateFor(x)?.Roof?.Special==true)__result+=250;
                    return;
                }
                if(Has(x,Oracle))__result+=25;
                if(Layers(x,Heart)>0)__result+=50;
                if(IsAddicted(x))__result+=50;
            }
        }
        // 狩猎目标在瓦伦希娜的最后优先级被压到 10。沿用上面的加速，再单独兜住下限。
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.Speed),MethodType.Getter)]
        static class AddictionFloor{
            [HarmonyAfter("ttrpg.valenna-battle")]
            [HarmonyPriority(Priority.Last)]
            static void Postfix(RoleData __instance,ref int __result){
                if(__result<200&&(IsRoofBoss(__instance.Role)?StateFor(__instance.Role)?.Roof?.Special==true:IsAddicted(__instance.Role)))__result=200;
            }
        }
        static readonly AsyncLocal<BattleRole> Dot=new();
        [HarmonyPatch(typeof(BuffData),nameof(BuffData.TriggerBuff))]
        static class DamageOverTime{
            static void Prefix(BuffData __instance,BattleRole __0,out BattleRole __state){
                __state=Dot.Value;
                if(__instance.Id is 103 or 104&&!IsRoofBoss(__0)&&Layers(__0,Wound)>0)Dot.Value=__0;
            }
            static void Finalizer(BattleRole __state)=>Dot.Value=__state;
        }
        static readonly AsyncLocal<DamageAdditionalData> ActiveHit=new();
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.OnHit))]
        static class Contact{
            static void Prefix(BattleRole __instance,BattleRole __0,ref int __1,DamageData __2,DamageAdditionalData __3,out (DamageAdditionalData hit,bool marked) __state){
                // 原生死亡清理可能在 OnHit 返回 Task 前移除标记，先记下受击时的状态。
                bool marked=BattleHelper.IsInBattle&&__0!=null&&Alive(__instance)&&__0.IsAlly!=__instance.IsAlly&&
                    Layers(__instance,Mark)>0&&(Wears(__0,Terminal)||Wears(__0,RoofTerminal));
                __state=(ActiveHit.Value,marked);ActiveHit.Value=__3;
                if(!Spent(__instance,__2,__3))__1=Incoming(__1,__0,__instance,true);
                if(Dot.Value==__instance)__1=Math.Min(1,Math.Max(0,Hp(__instance)-1));
            }
            static void Finalizer((DamageAdditionalData hit,bool marked) __state){
                ActiveHit.Value=__state.hit;
            }
            static void Postfix(BattleRole __instance,BattleRole __0,(DamageAdditionalData hit,bool marked) __state,ref Task __result){
                if(__state.marked)__result=After(__result,__0,__instance);
            }
            static async Task After(Task original,BattleRole x,BattleRole y){
                await original;
                if(y.IsDeath&&Alive(x))Queue(x,x,B.PowerUpId,2);
            }
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.SetDamage))]
        static class Direct{
            [HarmonyPriority(Priority.Last)]
#if DEP_CURRENT
            static void Prefix(BattleRole __instance,ref uint __0,RoleHitData __3,BattleSettlementContext __4,out IDisposable __state){
                __state=null;
#else
            static void Prefix(BattleRole __instance,ref uint __0,RoleHitData __3){
#endif
                if(!BattleHelper.IsInBattle||!Alive(__instance))return;
                var x=__instance;
                if(__3==null||(!ReferenceEquals(ActiveHit.Value,__3.AddData)&&!Spent(x,__3.DamageData,__3.AddData)))
                    __0=(uint)Incoming((int)Math.Min(int.MaxValue,__0),__3?.Attacker,x,__3?.Attacker!=null);
                // 法术按本段伤害类型判定，和父辈减伤相乘。只在最终扣血入口处理一次。
                if(__3?.DamageData?.DamageType==EDamageType.Magic&&IsRoofBoss(x))__0=__0/2+__0%2;
                if(Dot.Value==x)__0=(uint)Math.Min(1,Math.Max(0,Hp(x)-1));
                // 预计算、OnHit 和直接伤害只在这里扣一次反击与西装减伤。原生护甲与框架暴击均已结算。
                // 锁血只限制体力损失，不能拿剩余体力代替本次伤害判断 10 点门槛。
                var state=StateFor(x);
                if(__0>0&&Mine(x)){
                    int slots=state!=null&&state.End!=state.Round?(state.CountersSet?state.CounterSlots:CountCounters(x)):0;
                    bool suit=IsRoofBoss(x)&&Wears(x,RoofSuit);
                    if(slots>0||suit)__0=(uint)Rules.FinalCounterDamage((int)Math.Min(int.MaxValue,__0),slots,suit);
                }
                int beforeLock=(int)Math.Min(int.MaxValue,__0);
                if(state?.Roof?.Open==true)__0=(uint)RoofRules.DuelDamage(Hp(x),beforeLock);
                else if(state?.PendingWound==true)__0=0;
                else if(Layers(x,Concealed)>0&&Hp(x)>MaskFloor(x))
                    __0=Math.Min(__0,(uint)(Hp(x)-MaskFloor(x)));
                if(__3!=null)__3.Damage=(int)__0;
#if DEP_CURRENT
                // 转阶段在 SetDamage 已截断，后面的改血入口只能读到截断后的值。
                if(__0<beforeLock)__state=ShowGuardNumber(x,RoofRules.GuardDisplay(-beforeLock,-(int)__0),__4);
#endif
            }
#if DEP_CURRENT
            static void Finalizer(IDisposable __state)=>__state?.Dispose();
#endif
        }
    }
}
