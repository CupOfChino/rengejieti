// 独立审片。帧号从 0 起算，停顿中锁定主体，phase 只推进冲击细节。
const keyFrames={
 2:[13,26,41,52,56,61,68,77],
 3:[15,32,43,48,52,56,65,77],
 5:[10,25,40,53,56,57,68,82],
 7:[9,23,36,49,56,58,67,82],
 8:[16,33,45,52,56,57,66,77],
 9:[15,27,39,49,56,64,73,80],
 10:[13,26,40,50,56,57,65,78],
 11:[14,33,44,51,56,57,67,77],
 13:[12,29,43,51,56,62,68,77],
 17:[12,25,35,47,53,56,57,64],
 18:[9,18,26,36,42,47,55,63],
 21:[13,27,41,51,56,57,69,82],
 22:[27,67,95,109,117,120,133,154],
 24:[15,31,45,53,56,57,66,81],
 26:[12,29,40,48,56,57,66,76],
 27:[12,25,39,49,56,57,64,77],
 28:[13,24,39,50,56,57,66,80],
 29:[14,27,38,50,56,64,73,82],
 30:[10,27,40,49,53,56,57,67],
 31:[9,18,26,36,46,56,63,71],
 33:[29,53,78,106,126,144,162,186],
 34:[11,22,36,47,53,56,57,72],
 130:[10,27,40,49,53,56,57,67]
};
const Sheet=[
 {id:16,name:'真理之拳',subtitle:'无形重压',color:'#a5deee',total:216,hit:161,holds:[[161,4]],
  marks:[35,93,130,153,159,161,176,187],summ:'掌前结印，空气压成锋利的拳面。提肘后七帧落拳，三道气浪追向后排。'},
 {id:1,name:'枯萎术',subtitle:'生机抽离',color:'#bac4ac',total:288,hit:168,holds:[[168,3]],
  marks:[49,102,131,150,166,168,193,235],summ:'枯影从脚底攀上躯干。生机被牵出、折断，残叶卷曲着飘落。'},
 {id:14,name:'星辰之耀',subtitle:'天幕星雨',color:'#afccff',total:258,hit:198,holds:[[184,4],[198,3]],
  marks:[84,126,141,157,184,196,198,211],summ:'星雨从头顶落下。静默四帧后，主星与伴星一同砸穿实界投影。'},
 {id:6,name:'邪眼术',subtitle:'隙中凝视',color:'#f0989e',total:188,hit:108,holds:[[108,3]],
  marks:[30,62,81,96,106,108,116,143],summ:'暗幕上下撕开，赤瞳收窄，视线刺入眉心。裂隙闭合，诅咒仍在。'},
 {id:12,name:'赤印术',subtitle:'三笔朱砂',color:'#ff9379',total:186,hit:108,holds:[[108,3]],
  marks:[27,60,72,85,101,109,128,156],summ:'朱砂定在半空，三笔写成残印。最后一笔落锋，赤芒扫过敌阵。'},
 {id:120,name:'赤印术·回合伤害',subtitle:'余印斜切',color:'#ff9379',total:44,hit:10,holds:[[10,2]],
  marks:[0,3,6,8,10,11,17,28],summ:'每回合触发的短演出。赤印闪现七帧，斜切横贯敌阵，微顿两帧。'},
 {id:15,name:'夜魇召唤术',subtitle:'朔月赐翼',color:'#99d5c1',total:264,hit:165,holds:[[165,3]],
  marks:[53,98,127,144,165,168,175,229],summ:'朔月映入墨池，双眼睁开。翼锋撕开空气，爪痕在落地处亮起。'},
 {id:23,name:'咒逐术',subtitle:'梦境帷幕',color:'#a4e3df',total:336,hit:258,holds:[[258,3]],
  marks:[47,105,151,214,242,251,258,289],summ:'银青帷幕扫过战场，敌意碎成微光。余辉回落，笼罩我方阵地。'},
 {id:25,name:'炎之精召唤术',subtitle:'裂火新生',color:'#ffb079',total:240,hit:147,holds:[[147,2]],
  marks:[21,69,92,115,132,147,148,180],summ:'白炽裂隙中跃出数道活火，扭转、聚形、落地，留下青烟与余烬。'},
 ...['太阳正位','星辰正位','月亮逆位','高塔逆位'].map((label,i)=>({
   id: i?3200+i:32,card:i,name:'塔罗占卜术·'+label,subtitle:['放射日轮','冷青八芒','倒悬残月','雷击裂塔'][i],
   color:['#efc676','#9fddf0','#c6b7fa','#ff8686'][i],total:132,hit:88,holds:[[88,3]],marks:[20,41,58,71,80,88,99,118],
   summ:'三牌滑洗，纵轴翻转半周。'+label+'亮起，纹章收至肩侧。'
 })),
 {id:19,name:'失神与劫难',subtitle:'献祭与黑蚀',color:'#f0968b',total:427,cut:108,hit:180,holds:[[97,2],[180,4]],
  marks:[87,97,158,178,180,182,231,358],summ:'前排祭品的魂丝被抽向天穹。黑蚀张开，灾雷同时劈落敌阵。'},
 ...[
  [2,'血肉防护术','血脉成膜','#ed979b','血线紧贴身形，搏动一拍后染上冷蓝魔力。'],
  [3,'刀锋祝福术','试锋','#f2daaf','寒芒凝成细刃，随弧线斩开，碎光沿锋滑落。'],
  [5,'障壁创造术','琉璃穹顶','#98dfd7','苍青折光从脚边升起，沿透明壁面掠过。'],
  [7,'造雾术','潜行','#a0cbc6','冷雾分层漫过小腿，角色的轮廓在雾中隐去。'],
  [8,'恐惧注入术','心搏骤停','#ce9be2','暗角收拢，敌阵前的精神裂痕同时震开。'],
  [9,'维瑞之印','星角截断','#b7d5ff','五道折线合为星印，无形波纹迎面推出。'],
  [10,'心灵支配术','精神同调','#c6acee','银丝缠向太阳穴，两道逆转的波纹扣住意志。'],
  [11,'致盲术','遮目','#bfc4cd','交叉墨痕剪断视线，友方同时获得掩护。'],
  [13,'刀具附魔术','拭刃','#99cfff','流光沿刀脊直抵锋尖，冷星与刻度同时亮起。'],
  [17,'傀儡操控术','提线','#c1acef','紫丝锁住双腕与头部，向上猛提后崩断。'],
  [18,'制造灰绿粉尘','灰绿凝晶','#bfce97','灰绿旋风向掌心收紧，晶尘和焦火星迸出。'],
  [21,'入梦之药酿造术','星云入梦','#c0b2f8','一滴深紫星云坠入银色水纹，碎星收入掌中。'],
  [22,'痛苦之歌','荆棘共振','#ec758f','暗红五线谱扭曲成刺弦。高音撕开敌阵，断弦四散。'],
  [24,'稳固术','沉锚','#d8c591','古金光弦向下锚入十字印，梦境庇护由此稳固。'],
  [26,'哈斯塔之歌','黄印回响','#ded294','失谐黄印荡开苍黄声波，回声收拢到身侧。'],
  [27,'灵魂出窍术','离躯','#b8deed','灵影从躯干后方剥离，牵连的细丝随之崩断。'],
  [28,'祝福术','破晓','#f9da95','斜射的清晨光束落到肩头，细小金尘逆光升起。'],
  [29,'因果预兆','命运交汇','#e1c2f0','紫金命线在球影中交汇，化作一粒流金。'],
  [30,'惑心低语','耳语','#eab6df','烟丝萦绕耳畔，几枚符文一闪而过。'],
  [130,'惑心低语·负面','缄声','#ee809e','玫红低语陡然收紧，黑丝刺入目标。'],
  [31,'危机探查术','灵觉','#abe6ed','微光绕肩半周，菱形警戒波向前方展开。'],
  [33,'石阵幻境','地脉苏醒','#99bfe6','巨石错落破土，符文从下向上亮起，足边薄雾掩去同伴。'],
  [34,'灵魂封缚术','魂锁','#c5a4f5','两道幽紫锁链交错绞紧，胸口留下极细锁痕。']
 ].map(([id,name,subtitle,color,summ])=>{
  const [total,hit]=id===22?[198,119]:id===33?[210,126]:id===18?[72,42]:[96,56];
  const marks=keyFrames[id];
  return {id,name,subtitle,color,summ,total,hit,holds:[[hit,[22,34].includes(id)?3:2]],marks,extra:true}
 })
];
const Spells=Sheet.slice().sort((a,b)=>(a.card==null?a.id===120?12.5:a.id===130?30.5:a.id:32+a.card*.1)-(b.card==null?b.id===120?12.5:b.id===130?30.5:b.id:32+b.card*.1));
function createSpellStage(images,make){
 const {sin,cos,max,min,abs,sqrt,atan2,PI,hypot}=Math;
 const pos=q=>q<=0?0:q>=1?1:q;
 const S=q=>{q=pos(q);return q*q*(3-2*q)};
 const E=q=>1-(1-pos(q))**3;
 const W=(f,a,b,rise=4,fall=8)=>S((f-a)/rise)*S((b-f)/fall);
 function R(s){
   let h=Math.imul(977+(s|0),0x9e3779b9);
   h=Math.imul(h^h>>>16,0x7feb352d);h=Math.imul(h^h>>>15,0x846ca68b);
   return ((h^h>>>16)>>>0)/4294967296;
 }
 const cache=new Map(),actors=new Map();
 const base=make(1280,720),paper=base.getContext('2d');
 paper.drawImage(images.hall,0,0,1280,720);
 paper.fillStyle='#05071847';paper.fillRect(0,0,1280,720);
 const vignette=paper.createRadialGradient(640,300,210,640,300,795);
 vignette.addColorStop(0,'#080a1300');vignette.addColorStop(1,'#02040ce6');
 paper.fillStyle=vignette;paper.fillRect(0,0,1280,720);
 function body(enemy,col){
  const key=String(enemy)+col;
  if(actors.has(key))return actors.get(key);
  const c=make(360,360),p=c.getContext('2d'),w=images.figures.width/2;
  if(enemy){p.translate(360,0);p.scale(-1,1)}
  p.drawImage(images.figures,enemy?w:0,0,w,images.figures.height,0,0,360,360);
  if(col){p.globalCompositeOperation='source-in';p.fillStyle=col;p.fillRect(0,0,360,360)}
  actors.set(key,c);return c;
 }
 let g,scale;
 // 逐行记录替身的不透明轮廓，灰阶与原图共用 alpha。计算仅做一次。
 const silhouette=make(256,256),ashen=make(256,256),skin=make(256,256);
 const face=silhouette.getContext('2d'),ash=ashen.getContext('2d'),layer=skin.getContext('2d');
 face.drawImage(body(true,''),0,0,256,256);
 const pixels=face.getImageData(0,0,256,256),rgba=pixels.data,contour=[];
 for(let y=0;y<256;y++){
  let left=256,right=-1;
  for(let x=0;x<256;x++){
   const j=4*(x+256*y);
   if(rgba[j+3]>106){left=min(left,x);right=x}
   const lum=.26*rgba[j]+.61*rgba[j+1]+.13*rgba[j+2];
   const v=255*powAsh(lum/255);
   rgba[j]=v*.955;rgba[j+1]=v;rgba[j+2]=v*.981;
  }
  if(right>left&&y%2===0)contour.push([left+752,right+752,301+y]);
 }
 function powAsh(lum){return Math.pow(lum,.71)*1.15}
 ash.putImageData(pixels,0,0);
 function target(paint,grey=0,shrink=0,dx=0,dy=0){
  const display=g;layer.clearRect(0,0,256,256);layer.save();
  if(grey<1)layer.drawImage(silhouette,0,0);
  if(grey>0){layer.globalAlpha=pos(grey);layer.drawImage(ashen,0,0);layer.globalAlpha=1}
  layer.save();layer.translate(-752,-301);g=layer;
  try{paint(layer)}finally{g=display;layer.restore()}
  layer.globalCompositeOperation='destination-in';layer.drawImage(silhouette,0,0);layer.restore();
  const dw=256*(1-.09*min(1.5,max(0,shrink))),dh=256*(1-.035*min(1.5,max(0,shrink)));
  g.drawImage(skin,880-dw/2+dx,557-dh+dy,dw,dh);
 }
 // 只折射被拉扯的三条窄带，不在整幅画布间循环取样。
 function displace(f,strength){
   if(strength<.01)return;
   for(let j=0;j<3;j++){
    const x=385+350*j+79*sin(j+f*.019),y=330+120*sin(f*.04+3*j);
    const offset=(.78+.22*cos(f*.14+j))*2.36*sin(f*.17+2*j);
    const bend=12+4*sin(f*.15+j),w=217+70*cos(f*.06+j);
    refract([[x-w,y+4],[x+14,y-bend],[x+w,y-4],[x+w,y+4],[x-18,y+17],[x-w,y+31]],offset,1.43*cos(.21*f),strength*.8);
   }
 }
 // 低频扭曲控制边界，高频细雾只在背光处可见。小块密度场在不同气流中错时翻动。
 const smoke=new Map();
 function vapor(x,y,w,h,t,seed,a,roll,cold=false){
  if(a<.01||w<1||h<1)return;
  const kind=(seed%3+3)%3,key=kind+(cold?4:0);
  if(!smoke.has(key)){
   const r=make(112,112),c=r.getContext('2d'),m=c.createImageData(112,112),d=m.data;
   const noise=(x,y)=>{
    const u=Math.floor(x),v=Math.floor(y),i=u+v*179+897*kind;
    const tx=S(x-u),ty=S(y-v);
    return (R(i)*(1-tx)+R(i+1)*tx)*(1-ty)+(R(i+179)*(1-tx)+R(i+180)*tx)*ty;
   };
   for(let j=0;j<112;j++)for(let i=0;i<112;i++){
    const x=(i-56)/56,y=(j-56)/56,z=x*x+y*y;
    if(z>1)continue;
    const q=x+.58*noise(2.8*x,3.2*y)+.24*y;
    const p=y+.49*noise(2.3*y,2.2*x)-.46*x;
    const turbulence=.51*noise(4*q,4*p)+.26*noise(8*q,8*p)+.15*noise(17*q,17*p)+.08*noise(33*q,33*p);
    const den=S(1-z)*S(turbulence*2-.31),shine=(1-den)**2;
    const k=4*(j*112+i);
    d[k]=5+shine*(cold?49:122);d[k+1]=1+shine*(cold?10:3);d[k+2]=7+shine*26;
    d[k+3]=255*S(den*1.49);
   }
   c.putImageData(m,0,0);smoke.set(key,r);
  }
  const u=t*.021+seed,skew=.23*sin(u*1.4);
  g.save();g.globalAlpha*=pos(a);g.translate(x,y);g.rotate(roll+.55*sin(u));g.transform(1,.18*cos(u),skew,1,0,0);
  g.drawImage(smoke.get(key),-w,-h,2*w,2*h);g.restore();
 }
 function path(pts){
  g.beginPath();g.moveTo(pts[0][0],pts[0][1]);
  for(let j=1;j<pts.length;j++)g.lineTo(pts[j][0],pts[j][1]);
 }
 function ink(color,alpha,add){
  g.save();g.globalAlpha*=pos(alpha);
  if(add)g.globalCompositeOperation='lighter';
  g.fillStyle=color;
 }
 function poly(pts,color,alpha=1,add=false){
  if(pts.length<3||alpha<.002)return;
  ink(color,alpha,add);path(pts);g.closePath();g.fill();g.restore();
 }
 function line(pts,width,color,alpha=1,add=false){
  if(pts.length<2||width<=.02||alpha<.002)return;
  ink(color,alpha,add);path(pts);g.strokeStyle=color;g.lineWidth=width;g.lineJoin='round';g.stroke();g.restore();
 }
 function beam(pts,width,color,alpha=1,halo=9){
  if(pts.length<2||width<=.02||alpha<.002)return;
  g.save();const a=g.globalAlpha*pos(alpha);
  path(pts);g.lineJoin='round';g.globalCompositeOperation='lighter';g.strokeStyle=color;
  if(halo>width){
   g.globalAlpha=a*.049;g.lineWidth=halo;g.stroke();
   g.globalAlpha=a*.105;g.lineWidth=width+(halo-width)*.45;g.stroke();
   g.globalAlpha=a*.22;g.lineWidth=width+(halo-width)*.14;g.stroke();
  }
  g.globalAlpha=a;g.lineWidth=width;g.stroke();g.restore();
 }
 function glow(x,y,rx,ry,color,alpha=1,angle=0,add=true){
  if(alpha<=.002||rx<.1||ry<.1)return;
  let sprite=cache.get(color);
  if(!sprite){
   sprite=make(224,224);
   const ctx=sprite.getContext('2d'),q=ctx.createRadialGradient(112,112,0,112,112,112);
   for(const [u,k] of [[0,'ff'],[.13,'e0'],[.28,'a0'],[.48,'55'],[.7,'1e'],[.86,'08'],[1,'00']])q.addColorStop(u,color+k);
   ctx.fillStyle=q;ctx.fillRect(0,0,224,224);
   if(cache.size>=100)cache.delete(cache.keys().next().value);
   cache.set(color,sprite);
  }
  g.save();g.globalAlpha*=pos(alpha);if(add)g.globalCompositeOperation='lighter';
  g.translate(x,y);if(angle)g.rotate(angle);
  g.drawImage(sprite,-rx,-ry,rx*2,ry*2);g.restore();
 }
 function spark(x,y,r,color,alpha=1,angle=0){
  if(r<.4||alpha<=.003)return;
  glow(x,y,r*.69,r*.69,color,alpha*.48);
  g.save();g.translate(x,y);g.rotate(angle);
  const v=.079*r;
  poly([[0,-r],[v,-v],[r*.71,0],[v,v],[0,r],[-v,v],[-r*.71,0],[-v,-v]],color,alpha,true);
  g.restore();
 }
 function shade(alpha,color='#05030b'){
  if(alpha<=.002)return;
  ink(color,alpha,false);g.fillRect(0,0,1280,720);g.restore();
 }
 // 按笔触局部法线取宽度，笔毫沿行笔方向断开，固定纸纹相位。
 function brush(pts,width,color,alpha=1,seed=0,dry=.45){
  if(pts.length<2||width<=.025||alpha<.003)return;
  const ps=[];
  for(let i=1;i<pts.length;i++){
   let [x,y]=pts[i-1],[a,b]=pts[i],k=min(13,max(1,Math.ceil(hypot(a-x,b-y)/14)));
   for(let j=0;j<k;j++)ps.push([x+(a-x)*j/k,y+(b-y)*j/k]);
  }
  ps.push(pts[pts.length-1]);
  const n=ps.length;
  if(n<3){line(ps,width,color,alpha);return}
  const sides=[[],[]],hairs=[[],[]];
  for(let j=0;j<n;j++){
   const a=ps[max(0,j-1)],b=ps[min(n-1,j+1)],d=max(.0001,hypot(b[0]-a[0],b[1]-a[1]));
   const dx=(b[1]-a[1])/d,dy=(a[0]-b[0])/d,u=j/(n-1);
   const w=width*.5*Math.pow(max(0,sin(PI*u)),.54)*(1.31-.64*u);
   for(let j0=0;j0<2;j0++){
    const k=(j0?1:-1)*w*(1+dry*(R(seed*23+j*7+j0)-.41));
    const p=h=>[ps[j][0]+k*dx*h,ps[j][1]+k*dy*h];
    sides[j0].push(p(1-.19*dry));hairs[j0].push(p(1.08+.21*dry));
   }
  }
  poly(sides[0].concat(sides[1].reverse()),color,alpha);
  if(width>1.4&&dry>0)for(let j=0;j<2;j++){
   line(hairs[j].slice(j,Math.ceil(n*(j?.94:.8))),max(.48,width*.071),color,dry*alpha);
  }
 }
 function refract(pts,dx,dy,alpha=1){
  if(alpha<.003||pts.length<3)return;
  let l=1280,t=720,r=0,b=0;
  for(const [x,y] of pts){l=min(l,x);r=max(r,x);t=min(t,y);b=max(b,y)}
  l=max(0,l,dx);t=max(0,t,dy);r=min(1280,r,1280+dx);b=min(720,b,720+dy);
  if(l>=r||t>=b)return;
  g.save();path(pts);g.closePath();g.clip();
  g.globalAlpha*=pos(alpha);g.drawImage(g.canvas,(l-dx)*scale,(t-dy)*scale,(r-l)*scale,(b-t)*scale,l,t,r-l,b-t);g.restore();
 }
 function role(x,y,isEnemy,dim,flash,col,scatter=0){
  g.save();g.fillStyle='#04030dc2';g.beginPath();g.ellipse(x,y+110,91,14,0,0,2*PI);g.fill();
  const draw=(ink,x1=0,y1=0)=>g.drawImage(body(isEnemy,ink),x-128+x1,y-135+y1,256,256);
  if(scatter>.005){
   g.save();g.globalCompositeOperation='lighter';
   g.globalAlpha=.53*scatter;draw('#be1222',-2.65*scatter,-.6);
   g.globalAlpha=.38*scatter;draw('#512886',2.39*scatter,.55);g.restore();
  }
  if(flash>0){
   g.globalAlpha=pos(flash);
   draw(col,-2,1);draw(col,2,-1);
  }
  g.globalAlpha=1;draw('');
  if(dim>.002){g.globalAlpha=pos(dim);draw('#04040a')}
  if(flash>.001){g.globalAlpha=pos(flash*.74);g.globalCompositeOperation='lighter';draw(col)}
  g.restore();
 }
 // 负层、正层分别输出透明动画。审片背景和替身始终只用于合成预览。
 const empty=make(360,360);
 const rim=Array.from({length:107},(_,i)=>[880-62*sin((i+5)*PI/124),880+60*sin((i+5)*PI/124),330+2*i]);
 function hollow(paint,grey,shrink,dx,dy){
  // 游戏角色由实际精灵负责，腐影用局部透光的衰败遮罩，脉络沿纵轴抽缩。
  const screen=g;layer.clearRect(0,0,256,256);layer.save();
  layer.translate(-752,-301);g=layer;
  const fall=layer.createRadialGradient(880,439,4,880,439,119);
  fall.addColorStop(0,'#130f0df2');fall.addColorStop(.61,'#110e0c99');fall.addColorStop(1,'#06060500');
  layer.globalAlpha=pos(shrink*1.5);layer.fillStyle=fall;layer.fillRect(754,302,251,254);layer.globalAlpha=1;
  try{paint(layer)}finally{g=screen;layer.restore()}
  const w=256*(1-.09*shrink),h=256*(1-.035*shrink);
  g.drawImage(skin,880-w/2+dx,557-h+dy,w,h);
 }
 function draw(ctx,id,frame,pass=0,layers=36){
  const s=Sheet.find(q=>q.id===id);if(!s)throw Error('没有此分镜');
  let f=min(s.total-1,max(0,Math.round(frame)));
  let phase=0;
  for(const [h,n] of s.holds)if(f>=h&&f<h+n){if(h===s.hit)phase=f-h;f=h}
  if(id===18)f=Math.round(f*4/3);
  const b=f-(id===18?56:s.hit);
  g=ctx;scale=g.canvas.width/1280;
  g.save();
  if(pass){g.clearRect(0,0,g.canvas.width,g.canvas.height);if(s.status){scale=g.canvas.width/416;g.scale(scale,scale);g.translate(-432,-228)}else g.scale(scale,scale)}
  else{g.scale(scale,scale);g.drawImage(base,0,0)}
  const shock=b===0,night=id===19&&shock&&phase===0,negative=id===16&&shock;
  if((id===19||id===16)&&shock){
   const tremor=id===19?[[0,0],[1,-2],[-2,1],[1,0]]:[[0,0],[3,-2],[-1,1],[1,0]];
   g.translate(...tremor[phase]);
  }
  const P={g,f,b,id,bake:!!pass,card:s.card,phase,body:pass?()=>empty:body,target:pass?hollow:target,contour:pass?rim:contour,vapor,R,S,E,W,pos,line,beam,glow,poly,brush,spark,shade,refract};
  if(s.status){
   if(!pass)role(640,436,false,0,0,s.color);
   Aura(P,s.status,layers);g.restore();return;
  }
  const fn=id===1?Wither:id===14?Stellar:id===16?Pressure:id===19?Eclipse:id===6?Malice:
    id===12||id===120?Vermilion:id===15?Nightmare:id===23?Veil:id===25?Ember:s.card!=null?Tarot:
    [8,10,11,17,22,26,30,130,34].includes(id)?Dirge:[5,7,21,24,27,28,33].includes(id)?Sanctum:Omen;
  if(pass){
    fn(P,pass);if(id===19&&pass===1&&!night)displace(f,W(f,115,387,60,109));
    g.restore();return;
  }
  g.save();fn(P,-1);g.restore();
  const pulse=b<0?0:W(b,-1,15,1,10);
  if(s.extra){
   const party=[5,7,24,33].includes(id),crowd=id===8||id===22;
   const hiding=id===7?W(f,36,72,10,17):id===33?W(f,127,185,14,29):0;
   const jump=id===17?-18*W(f,49,70,7,11):0;
   const hostile=[8,9,10,11,17,22,34,130].includes(id);
   const hit=b===0?[.72,.37,.51][phase]:.61*pulse;
   if(party)for(const [x,y] of [[205,436],[445,429]]){
     role(x,y,false,hiding*.41,.27*hit+.33*hiding,s.color,hiding*.28);
   }
   else role(325,436,false,.17*W(b,-54,35,20,35),!hostile&&id!==30?.43*hit:0,s.color);
   if(id===30)role(560,436,false,0,.51*hit,s.color);
   if(crowd)for(const [x,y] of [[850,436],[1080,429]])role(x,y,true,.36*W(b,-34,52,19,32),.72*hit,s.color);
   else role(880,436+jump,true,.23*W(b,-45,34,20,27),hostile?.47*hit:0,s.color);
  }else if(night){
   role(205,436,false,1,0,'#050309');
   role(445,429,false,1,0,'#050309');
   for(const [x,y] of [[850,436],[1080,429]])role(x,y,true,1,.99,'#fff4eb');
  }else if(id===19){
   const taken=W(f,68,156,29,51),split=W(f,115,387,60,109)*(.8+.2*sin(.165*f));
   role(205,436,false,.28*W(f,77,270,43,66),0,s.color,split);
   role(445,429,false,.98*W(f,98,353,11,80),taken*.59*(1-S((f-97)/11)),'#ffb5a4',split);
   for(const [x,y] of [[850,436],[1080,429]])role(x,y,true,.57*W(b,-35,76,21,61),pulse*.43,'#f64139',split);
  }else if(id===6){
   role(325,436,false,.58*W(f,6,161,34,40),0,s.color);
   role(880,436,true,.34*W(f,25,148,40,24)+.36*pulse,.17*pulse,'#f01738');
  }else if(id===12||id===120||id===23){
   const isVeil=id===23;
   if(isVeil)role(205,436,false,.17*W(b,-159,53,84,35),.19*pulse,s.color);
   role(isVeil?445:325,isVeil?429:436,false,.13*W(b,-91,30,49,28),.14*pulse,s.color);
   for(const [x,y] of [[850,436],[1080,429]])role(x,y,true,.3*W(b,-48,21,33,17),pulse*(isVeil?.12:.42),s.color);
  }else if(id===15||id===25){
   role(266,436,false,.24*W(b,-87,58,33,42),.16*pulse,s.color);
   role(1060,436,true,.36*W(b,-122,49,57,37),0,s.color);
  }else if(s.card!=null){
   role(325,436,false,.22*W(b,-118,61,37,31),.20*pulse,s.color);
   role(955,436,true,.52*W(b,-164,54,39,36),0,s.color);
  }else if(id===1){
   role(325,436,false,.26*W(f,98,222,38,54)+.71*W(b,-4,12,4,9),0,s.color);
   g.save();g.fillStyle='#04030dc2';g.beginPath();g.ellipse(880,546,91,14,0,0,2*PI);g.fill();g.restore();
  }else if(negative){
   role(325,436,false,1,0, '#010203');
   role(880,436,true,phase===3?.68:1,[1,1,.86,.55][phase],phase===2?'#cffaff':'#ffffff');
  }else{
   role(325,436,false,.21*W(b,-45,36,26,28),0,s.color);
   // 以替身演示后排位移。正式游戏的击退由结算系统处理。
   const recoil=id===16?pos((b-3)/24):0;
   const dx=165*E(recoil),dy=-23*sin(PI*E(recoil));
   if(recoil>0&&recoil<.82){
    for(let j=2;j>0;j--){
     const trail=E((b-3-j*2.1)/24);
     g.save();g.globalAlpha=.22*(1-recoil)/j;g.globalCompositeOperation='lighter';
     g.drawImage(body(true,'#a0bfd3'),752+165*trail,301-23*sin(PI*trail),256,256);
     g.restore();
    }
   }
   role(880+dx,436+dy,true,.45*W(b,-21,29,16,26),id===16?(b<0?0:.40*(1-S((b-3)/6))):pulse*.95,id===16?'#effcff':s.color);
  }
  g.save();fn(P,1);g.restore();
  if(id===19&&!night)displace(f,W(f,115,387,60,109));
  g.restore();
 }
 return draw;
}
