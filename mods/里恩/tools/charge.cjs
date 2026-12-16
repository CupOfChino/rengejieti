// 绝对时间控制风势。每组从脚边接入，老一组继续往外卷，绝不回缩成光环。
// 开始秒、每秒帧数、起始方位帧、最大风幅/身高、最大高度/身高、倾角、峰值亮度。
module.exports=function charge(base,inserts,current,gust){
 const split=inserts[1].at,join=split+inserts[1].shot.duration;
 const strike=join+8.53-(split-inserts[0].shot.duration);
 const tracks=[
  [ .68,60,50,3.86,.77,-4,1],
  [2.24,48,33,3.51,.53, 5,.71],
  [4.60,67,17,3.16,.64,-3,.75],
  [7.36,54,43,2.86,.36, 5,.59],
  [10.25,62,22,2.54,.50,-4,.86],
  [13.40,51,51,2.26,.30, 2,.69],
  [16.8,72, 4,1.98,.38,-5,.83],
  [19.9,57,36,1.67,.21, 3,.66],
  [23.0,65,13,1.36,.14,-2,.91]
 ];
 const clamp=v=>Math.max(0,Math.min(1,v));
 const smooth=v=>{const k=clamp(v);return k*k*(3-2*k)};
 function wind(t,[start,,phase,diameter,top,tilt,light]){
  const age=t-start,life=clamp(age/(strike-start));
  const formed=smooth(age/(start<1?.32:1.08)),draw=smooth((t-strike)/.44);
  const surge=smooth((t-strike+2.6)/2.6);
  // 风幅持续增长。把抬升与向外飞离分开，最后一股也有三秒多的起势时间。
  const span=.44+.31*smooth(age/(start<1?.47:.94))+(diameter-.75)*(.88*life+.12*surge)+draw*1.94;
  const wave=Math.sin(age*(.92+phase*.005)+phase);
  // 前半程让整圈的风退到雾里。各股交替露出风头，第一股气浪之后再逐步接回原来的亮度。
  const early=1-smooth((t-13.6)/5.8),beat=Math.sin(2.9*age+phase*.41)+.56*Math.sin(5.2*t+phase);
  const lift=.074+.036*formed+(top-.11)*Math.pow(life,.81)+.044*wave*formed+.15*draw+.034*early*beat;
  const angle=tilt+Math.sin(age*1.28+phase)*4.5-6*draw+early*(4.2*beat+4*wave);
  const veil=.45+.22*smooth(t/12)+.15*beat-.14*Math.sin(1.34*t+.4);
  const alpha=light*formed*(.72+.16*life+.12*surge)*(1-smooth((t-strike-.19)/.245))*(1-early*(1-veil));
  return [lift,span,angle,alpha]
 }
 // 与 CinemaBoard.Layer.Sample 使用同样的平滑插值。烘焙后只需线性采样。
 function sample(keys,t){
  let i=0;while(i+1<keys.length&&keys[i+1][0]<=t)i++;
  const a=keys[i],b=keys[i+1]||a,k=b===a?0:(t-a[0])/(b[0]-a[0]),q=k*k*(3-2*k);
  return a.map((v,j)=>v+(b[j]-v)*q)
 }
 function flow(layers,from,to,local){
  const actor=layers.find(l=>l.art==='@hero'),back=[],front=[];
  for(const track of tracks){
   const [start,fps,offset]=track;
   const lo=Math.max(from,start),hi=Math.min(to,strike+.44);
   if(hi<=lo)continue;
   const keys=[],count=Math.ceil((hi-lo)*24);
   for(let i=0;i<=count;i++){
    const t=lo+(hi-lo)*i/count,u=local+(t-from);
    const [lift,span,angle,alpha]=wind(t,track),[,x,y,,h]=sample(actor.keys,u);
    keys.push([u,x,y+h*(.5-lift),h*span,h*span*.449,angle,alpha].map(v=>+v.toFixed(4)))
   }
   // 同一主镜头从插片返回的那个采样点，只有下段可以绘制。
   if(layers===base&&to===split)keys.at(-1)[0]-=.0001;
   const phase=(Math.floor((lo-start)*fps+.0001)+offset)%current.front.frames.length;
   for(const [sheet,batch] of [[current.back,back],[current.front,front]]){
    const frames=sheet.frames.slice(phase).concat(sheet.frames.slice(0,phase));
    batch.push({art:'current',keys,linear:true,sheet:{...sheet,fps,frames}})
   }
  }
  // 阵风、雾团和亮屑也跟随脚点。只在制作时计算轨迹，游戏中不需要粒子模拟。
  function path(art,t,span,curve,near,rate=0){
   if(t<from||t+span>to+.0001)return;
   const keys=[],count=Math.ceil(span*30);
   for(let j=0;j<=count;j++){
    const f=j/count,u=t-from+local+f*span;
    const [,x,y,,h]=sample(actor.keys,u),[dx,up,w,height,r,a]=curve(f);
    keys.push([u,x+h*dx,y+h*(.5-up),h*w,h*height,r,a].map(v=>+v.toFixed(4)))
   }
   const put=(dst,sheet)=>dst.push({art,linear:true,keys,...(sheet?{sheet:{...sheet,fps:rate}}:{})});
   if(rate){put(back,gust.back);put(front,gust.front)}
   else put(near?front:back)
  }
  // 两侧的雾错峰越过脚下。下层贴地，上层被抽向身后，外缘随后被吹散。
  for(const [t,span,side,breadth,lift,power] of [
   [.83,3.28,-1,1.25,.27,.74],[2.31,3.06,1,1.18,.63,.8],
   [4.94,2.38,-1,1.57,.48,.86],[6.03,3.39,1,1.76,.32,.71],
   [7.82,2.71,-1,1.84,.74,.86],[10.08,2.94,1,1.71,.58,.78],
   [10.98,2.09,-1,2.04,.35,.89],[13.18,2.94,-1,2.16,.78,.91],
   [14.55,2.31,1,2.42,.52,.84],[18.24,3.51,-1,2.54,.48,.81],
   [19.58,3.49,1,2.71,.83,.74],[23.22,2.82,1,2.7,.75,.75]
  ]){
   for(let k=0;k<5;k++){
    const near=k===0||k===3,t0=t+span*k*.076,dt=span*(1-k*.076);
    path(k===0?'mist':'vapor',t0,dt,f=>{
     const a=Math.PI*(f*(1.24+.15*k)+.32*k),v=smooth(f),rise=smooth((f-.19)/.81);
     const dx=side*breadth*(.48-.61*v+.17*Math.cos(a)-.19*rise*rise);
     const up=.032+.057*k+lift*rise*(near?.39:1)+.062*Math.sin(a);
     const w=breadth*(.39+.16*(k%3)+.39*v),h=w*(k===0?.16:.31+.16*rise);
     const opacity=power*(near?.47:.92)*smooth(f/.31)*(1-smooth((f-.54)/.46));
     return [dx,up,w,h,side*(6+rise*(k===0?6:38)+8*Math.sin(a)),opacity]
    },near)
   }
  }
  // 一次阵风只掠过一次，交替上挑与横掠。亮屑从风头甩向两侧，最初几秒留出暗部。
  for(const [t,rate,w,h,tilt,power] of [
   [1.86,56,1.42,1.04,-9,.67],[4.47,70,1.95,1.13,14,.83],
   [6.43,60,1.74,1.57,-16,.8],[8.51,72,2.38,1.14,12,.92],
   [10.44,58,1.72,1.39,7,.73],[11.59,69,2.48,1.08,-12,.85],
   [13.93,64,2.9,1.41,17,.94],[14.89,74,2.65,1.72,-12,1],
   [19.08,63,2.85,1.52,16,.88],[21.18,71,3.01,1.27,-14,1]
  ]){
   const dur=84/rate;
   if(t<from||t+dur>to)continue;
   path('gust',t,dur,f=>[.04*Math.sin(f*6),h*.334,w,h,tilt*(.3+f),power],false,rate);
   for(let k=0;k<7;k++){
    const sign=k%2?-1:1,delay=.17+(k*5%7)*.061;
    path('flake',t+dur*delay,dur*.43,f=>{
     const reach=.065+(.21+.18*(k%3))*f*f,size=.014+.03*Math.sin(f*Math.PI);
     return [sign*w*reach,.052+k*.044+h*f*(.27+.069*(k%4)),size,size*.33,-sign*(77-39*f),power*Math.sin(f*Math.PI)*.81]
    },k%3!==1)
   }
  }
  layers.splice(layers.indexOf(actor),1,...back,actor,...front)
 }
 const first=inserts[0].shot;
 // 对峙镜头两侧都保留主景的红线，交替让位给运动中的线，切点不闪烁。
 const middle=inserts[1].shot.layers,d=join-split;
 for(const layer of base.filter(l=>l.art==='thread')){
  const k=sample(layer.keys,split-first.duration).map(v=>+v.toFixed(4));
  const line=(t,a)=>[t,...k.slice(1,6),a];
  middle.splice(middle.findIndex(l=>l.art==='ash'||l.art==='flake'),0,
   {art:'thread',keys:[line(0,k[6]),line(.58,0),line(d-.56,0),line(d,k[6])]})
 }
 flow(first.layers,0,first.duration,0);
 flow(base,first.duration,split,0);
 flow(inserts[1].shot.layers,split,join,0);
 flow(base,join,strike+.47,split-first.duration)
}
