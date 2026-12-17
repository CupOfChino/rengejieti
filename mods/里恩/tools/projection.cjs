// 屋顶专用。立刀与压低重心沿用调查员脚点，动作切换是逐帧替换，不叠加第二次战斗动作。
const fs=require('node:fs'),path=require('node:path');
const glass=require('../../巴士战斗框架/tools/cinema_glass.cjs');
const round=x=>+x.toFixed(5);
module.exports=function project(base,inserts,dir){
 const begin=10.46;
 const mirror=glass({time:begin,x:-90,y:420,radius:534});
 const intro=inserts[0].shot.layers,middle=inserts[1].shot.layers;
 const sizes={};
 function stage(layers,index=0){
  const actor=layers.filter(l=>l.art==='@hero')[index],parts=[];
  const keys=actor.keys;
  function pose(art,lo,hi,scale,dx=0,speed=0){
   // 相邻动作共用切点，旧帧提前一个微小量离场，避免恰好采到两张小人。
   for(const part of parts)if(part.keys.at(-1)[0]===lo)part.keys.at(-1)[0]=round(lo-.00001);
   if(!sizes[art]){
    const img=fs.readFileSync(path.join(dir,'终局',art+'.png'));
    sizes[art]=img.readUInt32BE(16)/img.readUInt32BE(20)
   }
   const count=Math.ceil((hi-lo)*60),lines=[];
   for(let j=0;j<=count;j++){
    const q=j/count,t=lo+q*(hi-lo);
    let k=1;while(k<keys.length-1&&keys[k][0]<t)k++;
    const a=keys[k-1],b=keys[k],v=Math.min(1,Math.max(0,(t-a[0])/(b[0]-a[0]))),s=v*v*(3-2*v);
    const [,x,y,,h,,alpha]=a.map((n,i)=>n+(b[i]-n)*s);
    const z=h*scale;
    lines.push([t,x+h*(dx+q*speed),y+(h-z)/2,z*sizes[art],z,0,alpha].map(round))
   }
   parts.push({art,linear:true,keys:lines})
   // 沿着原图上的鞘纹投一束蓝紫色反光，底色和描边仍透出来。
   const gleam={reverie:[185,440,148,251,155,410],turn:[184,440,148,251,155,410],
    look:[184,440,148,251,155,410],brace:[381,409,59,84,148,159],poise:[371,371,56,55,127,130]}[art];
   if(gleam){
    const [iw,ih,x1,y1,x2,y2]=gleam,angle=-Math.atan2(x2-x1,y2-y1)*180/Math.PI;
    const dh=Math.hypot(x2-x1,y2-y1);
    for(const [color,thick,power] of [['#6868e7',29,.17],['#4645df',16,.58],['#aa9bff',2,.61]]){
     parts.push({art:color,linear:true,keys:lines.map(([t,x,y,w,h])=>{
      const s=h/ih,a=.8+.2*Math.cos((x+y)*.018);
      return [t,x+s*(x1+x2-iw)/2,y+s*(y1+y2-ih)/2,s*thick,s*dh,angle,power*a].map(round)
     })})
    }
   }
  }
  return {pose,place(){layers.splice(layers.indexOf(actor)+1,0,...parts)}}
 }
 // 镜头切入近景才破镜。裂纹穿过投影中心，后方留一束偏冷的透光。
 const a=stage(intro);
 a.pose('reverie',begin,13.1,.96);
 a.place();
 const chip=(art,pairs,w,h)=>({art,keys:pairs.map(([t,k])=>[t,-90,420,w,h,0,k])});
 const top=intro.findIndex(l=>l.art==='shade');
 intro.splice(top<0?intro.length:top,0,
  chip('#1c2038',[[10.015,0],[10.32,.34],[10.6,.02],[11,0]],3300,2000),
  ...mirror.layers,
  chip('glint',[[10.25,0],[10.428,.86],[10.54,0]],880,1010),
  chip('#eafaff',[[10.384,0],[10.465,.97],[10.524,.42],[10.77,.05],[11.03,0]],3400,2000));
 // 主段局部 3.08 秒第一股气浪，5.1 秒插入对峙，8.53 秒起手，9 秒红场。
 const b=stage(base);
 b.pose('reverie',0,1.66,.96);
 b.pose('turn',1.66,2.19,.96);
 b.pose('look',2.19,3.055,.96);
 b.pose('pivot',3.055,3.136,.865);
 b.pose('brace',3.136,6.025,.867);
 b.pose('shift',6.025,6.117,.824);
 b.pose('poise',6.117,8.53,.797);
 b.pose('draw',8.53,8.626,.8,0,.02);
 b.pose('dash',8.626,8.693,.576,.018,.09);
 b.pose('swing',8.693,8.786,.712,.09,.09);
 b.pose('follow',8.786,8.985,.718,.18,.035);
 b.place();
 const c=stage(middle);c.pose('brace',0,4.976,.867);c.place();
 // 下蹲后风从肩膀前掠过，保留外圈强度，前景稍透出人物。
 for(const layers of [base,middle]){
  const hero=layers.findIndex(l=>l.art==='@hero');
  for(const l of layers.slice(hero+1))if(['current','spiral'].includes(l.art)){
   l.keys=l.keys.map(([t,x,y,w,h,r,a])=>{
    const duck=layers===middle?1:Math.min(1,Math.max(0,(t-3.02)/.45));
    return [t,x,y,w,h,r,round(a*(1-.32*duck))]
   })
  }
 }
 const d=stage(base,1);
 const hold=base.filter(l=>l.art==='@hero')[1].keys;
 d.pose('follow',hold[0][0],hold.at(-1)[0],.718,.084);
 d.place();
 // 海滩与走廊结束后，回到斩落瞬间。和回忆前共用收刀姿势与脚点。
 const back=stage(base,2),last=base.filter(l=>l.art==="@hero")[2].keys;
 back.pose("follow",last[0][0],last.at(-1)[0],.718,.084);
 back.place();
 const ending=last.at(-1)[0]+inserts.reduce((n,c)=>n+c.shot.duration,0);
 return {window:[begin,round(ending+.001)],png:mirror.png};
}
