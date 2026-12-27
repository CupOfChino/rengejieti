using System;

namespace ValennaBattle
{
    // 与角色表和技能分镜共用编号，回合从助战入场起算，重选行动不推进轮次。
    internal static class VergiliusRules
    {
        internal const int Guide = 885400, Sword = 885410, Screen = 885431, Heat = 885432, Heart = 885433;
        // 只在实际指向向导后占用。多段、转火重投及内外两层回调共享同一个发放任务。
        internal sealed class GazeUse
        {
            private System.Threading.Tasks.Task _grant;
            internal System.Threading.Tasks.Task Once(Func<System.Threading.Tasks.Task> grant) =>
                _grant ??= grant();
        }

        // 只记录当回合实际失去的生命。跨线的这一击不算作获得坚守后的损失。
        internal sealed class ReceptionLoss
        {
            private int _round = -1, _lost;
            internal bool Crossed(int round, int loss)
            {
                if (loss <= 0) return false;
                if (_round != round) { _round = round; _lost = 0; }
                if (_lost >= 20) return false;
                _lost += Math.Min(loss, 20 - _lost);
                return _lost == 20;
            }
        }

        private static readonly int[,] Pairs = {{1,2},{2,1},{1,3},{2,3},{1,4},{2,4},{1,5},{2,5},{3,4}};
        internal static int Move(int round, int slot) => Guide + Pairs[Math.Max(0,round)%9,Math.Min(1,Math.Max(0,slot))];
        // 卢西奥退场的当回合保留已排好的槽，下一轮从第五组开始。
        internal static int RotationRound(int round,int joined,int afterLucio) =>
            afterLucio>0 && round>=afterLucio ? 4+(round-afterLucio)%5 : Math.Max(0,round-joined);
        internal static int CounterPoints(int damage,ref int carry)
        {
            if(damage<=0)return 0;
            int half=damage/2;
            if((damage&1)!=0){half+=carry; carry=1-carry;}
            return half;
        }
        internal static bool IsMove(int id) => id >= 885401 && id <= 885405;
        internal static int Capacity(int id) => Math.Max(1,id-Guide-1);
        internal static int Shin(int id) => Math.Max(0,id-885403);
        internal static int Power(int id, int burn, int bleed) => Math.Min(2+Shin(id),burn+bleed);
        internal static int Segments(int id) => id == 885405 ? 4 : 3;
        internal static int Shield(bool self,int investigators) => self ? 600 : investigators <= 1 ? 150 : 100;
        internal static int DodgePenalty(int stacks) => 10+Math.Min(10,2*stacks);
        internal static int EyeLoss(int count) => Math.Max(1,4-Math.Max(1,count));
        internal static int HeatCost(int maxHp,int layers) => (int)Math.Min(int.MaxValue,((long)maxHp*layers+199)/200);
        internal static int Tears(int hp,int maxHp) => Math.Max(0,Math.Min(hp-1,(maxHp*3+99)/100));
        internal static int TearCost(int hp,int maxHp,int shield) => Tears(hp+Math.Max(0,shield),maxHp);
        internal static bool Immune(int actorId,int buffId) => actorId==Guide && buffId is 101 or 108;
        internal static bool Lands(bool success,bool forcedDodge) => success && !forcedDodge;
        internal static uint Reduced(uint damage, bool guarded) => guarded ? (uint)(((ulong)damage+3)/4) : damage;
    }
}
