// 离线设计稿共用。生死局只有维导助战路线，拼点是战斗规则。
// 数据核对位置：本地 Wiki 的主线战斗 9-45 → 援助单位与蜚蠊皇帝 → 技能。
const Battle945=(()=>{
 // 名称、基础威力、硬币威力、硬币数、望、攻击容量、异常加币上限、模组全部命中的燃烧与流血施加量。
 const moves=[
  ['灼热穿刺',14,2,3,0,1,2,4],['灼热切割',15,2,3,0,1,2,4],['追随流向',18,2,3,0,2,2,2],
  ['我将开拓道路',21,3,3,1,3,3,2],['闭嘴',23,3,4,2,4,4,4],
  ['内出血',26,2,3,0,3,0,12],['望血斩',27,2,3,0,4,0,10],
  ['溺死于血中',35,3,3,2,5,0,18],['为死去的血魔举办的葬礼',45,1,5,3,4,0,23]
 ];
 // 名称、基础威力、硬币威力、硬币数、对方每枚红币提供的额外基础威力。
 const foes=[
  ['皇帝的拳',12,11,2,0],['皇帝的鞭与拳',12,8,3,0],['皇帝的捕食',13,13,1,10],
  ['皇帝的笞刑',14,13,2,0],['蜚蠊行军',10,10,3,0],['皇帝的窸窣',17,8,4,0],
  ['皇帝的截除',12,8,2,20],['皇帝的晚宴',10,9,2,20],['…儿子，要瞄准心脏才行。',60,3,4,0],['皇帝的盾',10,10,1,0]
 ];
 function guide(i,{burn=0,bleed=0,self=0,can=true,skill=90,ext=0}={}){
  const [name,base,face,n,w,cap,limit,peel]=moves[i],red=i>=5,m=can?w:0;
  const target=burn+bleed,stacks=target+(red?self:0);
  // 9-45 的预设威力。常态只看目标，绽放只有望提供额外币值。
  const bonus=Math.min(limit,Math.floor(target/6)),value=face+m+bonus;
  const top=base+value*n;
  // 沿用模组的正面率修正，独立于硬币威力和命中伤害。
  const tier=Math.min(2,Math.floor(stacks/2)),extra=5*Math.trunc((ext+5*tier)/5);
  const p=Math.max(0,Math.min(100,skill+extra))/100;
  return {name,base,face,n,w,m,cap,limit,peel,red,stacks,bonus,value,p,top};
 }
 // 决胜试算。按原段号标记已退拼红币，出反仍能触发未破命中。
 // direct 为本段实际直伤，破盾和上限真伤独立结算，不递归触发命中。
 function heart(hits,lost,{max=330,hp=max,guard=600,rescues=0}={}){
  const rows=[];
  for(const hit of hits){
   if(hp<=0)break;
   const intact=hit.seg>=lost,oldGuard=guard;
   const direct=lost===4?Math.ceil(hit.power/5):hit.power;
   const paid=Math.min(guard,direct);
   guard-=paid;
   let saved=0;
   function hurt(points){
    hp=Math.max(0,hp-points);
    if(!hp&&rescues>0){rescues--;saved++;hp=max}
   }
   hurt(direct-paid);
   let extra=0;
   if(intact&&hp>0){
    guard=0;
    extra=Math.ceil(max/4);
    hurt(extra);
   }
   rows.push({seg:hit.seg,intact,direct,spent:oldGuard-guard,extra,guard,hp,saved});
  }
  return {rows,hp,guard,rescues};
 }
 return {moves,foes,guide,heart,barrier:600};
})();
