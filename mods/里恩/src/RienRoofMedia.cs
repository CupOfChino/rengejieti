using System;
using BusCombat;
using Game;

namespace RienPartner
{
    // 屋顶一场只申请一次。旧框架没有 BattleMedia，按原流程播放，不让缺少类型阻断整个模组。
    internal static class RoofMedia
    {
        const string Owner="ttrpg.rien.partner";
        static BattleFightContent current;
        static IDisposable lease;
        static bool allowed;
        internal static bool Active(BattleFightContent fight)=>fight!=null&&ReferenceEquals(current,fight);
        internal static bool CanPlay(BattleFightContent fight)=>Active(fight)&&allowed;

        internal static void Begin(BattleFightContent fight){
            if(fight==null||Active(fight))return;
            End();
            current=fight;
            try{
                var protect=typeof(BusApi).Assembly.GetType("BusCombat.BattleMedia")?
                    .GetMethod("Protect",new[]{typeof(BattleFightContent),typeof(string)});
                if(protect==null){
                    allowed=true;
                    Plugin.Warn("当前巴士框架没有战斗演出保护，屋顶按原流程播放。");
                    return;
                }
                lease=(IDisposable)protect.Invoke(null,new object[]{fight,Owner});
                allowed=lease!=null;
                if(!allowed)Plugin.RoofLog("本场已有其他演出，跳过屋顶媒体接管。");
            }catch(Exception ex){Plugin.Warn("屋顶演出保护不可用 "+ex);}
        }
        internal static void End(){
            var old=lease;
            current=null;lease=null;allowed=false;
            old?.Dispose();
        }
    }
}
