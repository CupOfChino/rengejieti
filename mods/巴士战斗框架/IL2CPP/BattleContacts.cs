// 角色回调只读。游戏会把 ref 参数复制到临时量，不能通过改写它们改变真实扣血。
using System;
using System.Collections.Generic;
using Game;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BusCombat.Gameplay
{
    public sealed class BattleContacts
    {
        // 两个通知都按攻击者、受击者、原生回调数值传参。受击者的实际扣血需另查。
        public event Action<BattleRole,BattleRole,int> Attack;
        public event Action<BattleRole,BattleRole,int> Hit;

        readonly Func<BattleFightContent> current;
        readonly List<Watch> watches=new();
        BattleFightContent battle;
        bool closed;
        internal BattleContacts(Func<BattleFightContent> current) => this.current=current;
        public void Observe(BattleRole role)
        {
            if(closed || !PlayerLoopHelper.IsMainThread || role==null || CoreHelper.IsInNetworkWorld) return;
            var fight=current();
            if(fight==null || string.IsNullOrEmpty(fight.Key) || role.BattleRecordKey!=fight.Key) return;
            if(!ReferenceEquals(battle,fight)) Reset();
            battle=fight;
            foreach(var watch in watches)
                if(ReferenceEquals(watch.Role,role)) return;
            watches.Add(new Watch(this,role));
        }
        internal void Refresh()
        {
            if(battle!=null && (CoreHelper.IsInNetworkWorld || !ReferenceEquals(battle,current()))) Reset();
        }
        internal void Reset()
        {
            battle=null;
            foreach(var watch in watches) watch.Remove();
            watches.Clear();
        }
        internal void Close()
        {
            closed=true;
            Reset();
            Attack=null;
            Hit=null;
        }
        void Notify(Action<BattleRole,BattleRole,int> callback,BattleRole from,BattleRole to,int amount)
        {
            if(closed || callback==null || !PlayerLoopHelper.IsMainThread) return;
            try
            {
                if(battle==null || CoreHelper.IsInNetworkWorld || !ReferenceEquals(current(),battle) ||
                    from==null || to==null || from.BattleRecordKey!=battle.Key || to.BattleRecordKey!=battle.Key) return;
                callback(from,to,amount);
            }
            catch(Exception e) { Debug.LogException(e); }
        }
        sealed class Watch
        {
            internal readonly BattleRole Role;
            readonly BattleContacts owner;
            internal Watch(BattleContacts owner,BattleRole role)
            {
                this.owner=owner;
                Role=role;
                Role.AttackModifiers+=OnAttack;
                Role.HitModifiers+=OnHit;
            }
            void OnAttack(ref AttackInfo info) => owner.Notify(owner.Attack,Role,info.target,info.AttackPoint);
            void OnHit(ref HitInfo info) => owner.Notify(owner.Hit,info.Attacker,Role,info.Damage);
            internal void Remove()
            {
                Role.AttackModifiers-=OnAttack;
                Role.HitModifiers-=OnHit;
            }
        }
    }
}
