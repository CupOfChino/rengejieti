using System;
using System.Linq;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    // 只计算槽号。已由玩家接管的敌槽不参与普通分配，决胜双方永远保留给彼此。
    internal static class EncounterOrder
    {
        internal static int[] Match(int[] guide,int[] emperor,Func<int,bool> taken){
            var pairs=Enumerable.Repeat(-1,guide.Length).ToArray();
            int heart=Array.IndexOf(emperor,K.Heart);
            int funeral=Array.IndexOf(guide,R.Funeral);
            if(heart>=0&&funeral>=0)pairs[funeral]=heart;

            int GuideHigh(int i){
                int id=guide[i];
                return R.BasePower(id)+R.FacePower(id,R.Mang(id),0)*R.Segments(id);
            }
            var free=Enumerable.Range(0,guide.Length).Where(i=>R.Attack(guide[i])&&guide[i]!=R.Funeral).ToList();
            var enemies=Enumerable.Range(0,emperor.Length).Where(i=>emperor[i]!=K.Guard&&emperor[i]!=K.Heart&&
                K.Get(emperor[i])!=null&&!taken(i)).ToArray();

            // 先给所有无人接管的绿币分配小招。强招只看固有威力，避免按反红加成把大招送去截除。
            foreach(int j in enemies.Where(j=>K.Get(emperor[j]).Coin==K.Kind.Sever)){
                if(free.Count==0)break;
                int i=free.OrderBy(GuideHigh).First();
                pairs[i]=j;
                free.Remove(i);
            }
            var rest=enemies.Where(j=>K.Get(emperor[j]).Coin!=K.Kind.Sever)
                .OrderByDescending(j=>K.Get(emperor[j]).Power+K.Get(emperor[j]).Count*K.Get(emperor[j]).Face)
                .ThenByDescending(j=>K.Get(emperor[j]).Capacity).ToArray();
            int pos=0;
            foreach(int i in free.OrderByDescending(GuideHigh)){
                if(pos==rest.Length)break;
                pairs[i]=rest[pos++];
            }
            return pairs;
        }
    }
}
