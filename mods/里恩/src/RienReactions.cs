using System;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
using Game;
using HarmonyLib;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        const string OpenPrefix="open_";
        static string BasePose(string key)=>key!=null&&key.StartsWith(OpenPrefix,StringComparison.Ordinal)
            ?key.Substring(OpenPrefix.Length):key;
        static bool IsIdle(string key)=>BasePose(key) is "idle" or "battle_idle" or "sp_idle";
        static string PoseFor(string key,bool open)=>open?OpenPrefix+BasePose(key):BasePose(key);

        static void RefreshPose(BattleRole x)
        {
            if(!Mine(x)||!Alive(x)||x.Model==null||x.Model.SpriteAnim==null)return;
            var current=x.Model.SpriteAnim.CurrentPlayAnimKey;
            if(IsIdle(current)&&current!=PoseFor(current,Unmasked(x)))
                x.Model.PlayIdle(isFight:BattleHelper.IsInBattle);
        }

        // 原生 PlayIdle、PlayDeath 和 PlayDefaultAnim 最终都由这一层选精灵序列。
#if DEP_CURRENT
        [HarmonyPatch(typeof(PlaySpriteAnimation),nameof(PlaySpriteAnimation.Play),typeof(string),typeof(float),typeof(bool?),typeof(bool))]
#else
        [HarmonyPatch(typeof(PlaySpriteAnimation),nameof(PlaySpriteAnimation.Play),typeof(string),typeof(float))]
#endif
        static class PoseSelection
        {
            static void Prefix(PlaySpriteAnimation __instance,ref string __0)
            {
                if(string.IsNullOrEmpty(__0))return;
                var model=__instance.GetComponentInParent<RoleModel>();
                if(model==null||model.SpriteAnim!=__instance||!Mine(model.Role))return;
                var key=BasePose(__0);
                if(!__instance.CheckExitAnim(OpenPrefix+key))return;
                // 若原版先清理了死亡单位的状态，沿用倒下前最后一套切图。
                bool keepOpen=(key=="death"||key=="coma")&&model.Role.IsDeath&&
                    Layers(model.Role,Concealed)==0&&__instance.CurrentPlayAnimKey?.StartsWith(OpenPrefix,StringComparison.Ordinal)==true;
                __0=PoseFor(key,Unmasked(model.Role)||keepOpen);
            }
        }

        // 与瓦伦希娜模组 LucioReactions 相同，保留原版命中结算、闪避判定和死亡消隐。
        [HarmonyPatch(typeof(RoleModel),nameof(RoleModel.PlayModelAnim))]
        static class Reactions
        {
            sealed class Stamp { public int Version; }
            static readonly ConditionalWeakTable<RoleModel,Stamp> Stamps=new();
            static bool Prefix(RoleModel __instance,string __0)
            {
                string key=__0=="Hit"?"gethit":__0=="Dodge"?"dodge":null;
                if(key==null||!BattleHelper.IsInBattle||BattleHelper.GameOptionIsBreak)return true;
                var role=__instance.Role;
                var fight=BattleHelper.FightContent;
                if(fight==null||!Mine(role)||!Alive(role)||role.Model!=__instance)return true;
                var anim=__instance.SpriteAnim;
                key=PoseFor(key,Unmasked(role));
                if(anim==null||!anim.isActiveAndEnabled||!anim.CheckExitAnim(key))return true;
                if(BasePose(anim.CurrentPlayAnimKey) is "death" or "coma")return false;
                var ticket=Stamps.GetOrCreateValue(__instance);
                _=Play(__instance,role,fight,key,ticket,++ticket.Version);
                return false;
            }

            static async Task Play(RoleModel model,BattleRole role,BattleFightContent fight,string key,Stamp ticket,int version)
            {
                try{
                    var anim=model.SpriteAnim;
                    if(anim.CurrentPlayAnimKey!=key)model.PlaySpriteAnim(key,1f);
                    await new WaitForSeconds(.20f);
                    if(ticket.Version==version&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak&&BattleHelper.FightContent==fight&&
                       model!=null&&role.Model==model&&Alive(role)&&anim!=null&&anim.CurrentPlayAnimKey==key)
                        model.PlayIdle(isFight:true);
                }catch(Exception error){Plugin.Warn("里恩战斗反应演出失败 "+error.Message);}
            }
        }
    }
}
