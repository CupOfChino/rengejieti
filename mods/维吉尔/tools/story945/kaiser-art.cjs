// 使用作者的 1339 原帧。长肢图集的缩放各异，按披风底端与躯干比例对齐。
'use strict'
const {fs,path,vg,write,materials,createCanvas,loadImage,clamp,smooth,ease,sin,cos,tau,r,seq}=require('./stage.cjs')
// [脚点横坐标, 脚点高度, 以待机为基准的原图高度, 向右翻转]。长肢贴地时以披风下沿对脚点。
const anchors={
 idle:[460,836,865,1],gud:[390,830,855,1],move:[547,835,855,1],
 '1-2':[434,815,855,1],'1-3':[434,815,855,1],'1-4':[1723,1032,665,1],
 '1-5':[1760,608,622,1],'1-6':[1784,799,650,1],'1-7':[1736,989,688,1],
 '1-8':[1660,1187,758,1],'1-9':[1668,1225,747,1],'1-10':[1660,1314,790,1],
 '1-11':[1768,547,535,1],
 '2-2':[410,1030,877,1],'2-3':[410,1020,877,1],'2-4':[1713,624,690,1],
 '2-5':[1714,604,690,1],'2-6':[1714,610,690,1],'2-7':[1714,615,690,1],
 '2-8':[407,1040,878,1],'2-9':[410,907,878,1],
 '3-2':[437,821,857,1],'3-3':[663,822,857,1],'3-4':[863,825,855,1],'3-5':[1272,832,853,1],
 '3-6':[1456,819,865,1],'3-7':[1519,1106,819,1],'3-8':[1527,1176,831,1],
 '3-9':[1548,1283,886,1],'3-10':[955,1404,925,1],'3-11':[1717,571,600,1],
 '3-12':[1717,575,604,1],'3-13':[1550,1026,673,1],'3-14':[1547,1087,694,1],
 '3-15':[1547,1134,720,1],'3-16':[1547,1143,723,1],'3-17':[1717,571,600,1],
 '3-18':[1536,950,628,1],'3-20':[1536,950,628,1],'3-26':[1717,576,604,1],
 '4-2':[382,830,853,1],'4-3':[382,830,853,1],'4-4':[382,830,853,1],'4-5':[382,830,853,1],
 '4-6':[1313,747,854,1],'4-7':[1305,748,854,1],'5-1':[1280,824,856,1],'5-2':[1667,707,758,1]
}
const source=process.env.EMPEROR||'E:/lim/_save/素材库/_NPC与敌人/SD/1339_Gregor_EmperorAppearance'
const read=k=>loadImage(path.join(source,k+'.png'))
const paint=(key,name,...args)=>seq('ke-'+key,'蜚蠊皇帝 · '+name,...args)
// 屏幕像素，以披风下缘往上约 15～25 px 的中心为共同脚点。保留出拳和挥鞭时的上身倾斜。
const roots={
 '1':[-3,-3,-4,9,25,22,-6,-7,-6,6],
 '2':[9,9,11,11,12,13,-10,-10],
 '3':[-3,0,2,1,1,-24,-20,12,18,-7,-6,-47,-43,-39,-39,-7,-58,null,-58],
 '4':[4,4,4,4,14,14],'5':[-5,-2]
}
// 仅在肩部外侧调臂长，前后两端保留原掌、刃尖与齿形。数值是肢端到脚点的距离。
const reach={'1-5':539,'1-6':536,'1-7':516,'1-11':542,
 '2-2':-202,'2-3':-205,'2-8':-208,'2-9':-207,
 '3-7':421,'3-8':417,'3-9':398,'3-10':255,'3-11':541,'3-12':538,'3-17':541,'3-26':538,
 '4-6':379,'4-7':365,'5-2':488}
const unit=148/474
function place(k,cv,X,Y){
 const [family,no]=k.split('-')
 const dx=k==='3-26'?-6:roots[family]?.[Number(no)-2]??0
 const foot=X+Math.round(dx/unit)
 function exportPose(name,tip){
  // 从原素材分段取样，伸长段前后共用同一列边界，避免手臂和肩膀脱节。
  const w=cv.width,h=cv.height,px=n=>Math.round(n/unit)
  const pad=tip<0?px(Math.abs(tip))-foot:0
  const extra=tip>0?foot+px(tip)-w:0
  const x=[[0,0]],y=[[0,0]]
  if(tip<0)x.push([px(42),px(42)],[foot-px(72),foot-px(72)+pad])
  if(tip>0){
   const shoulder=foot+px(family==='4'?104:family==='5'?81:66)
   const end=w-px(family==='4'?56:family==='3'&&no==='10'?89:74)
   x.push([shoulder,shoulder],[end,end+extra])
  }
  x.push([w,w+pad+extra])
  // 仅回收越出上下画框的鞭梢和巨颚外缘。
  const top=Math.max(0,Y-px(315)),bottom=Math.max(0,h-Y-px(135))
  if(top)y.push([Y-px(188),Y-px(188)-top])
  if(bottom)y.push([Y+px(16),Y+px(16)-top])
  y.push([h,h-top-bottom])
  const output=createCanvas(w+pad+extra,h-top-bottom),ctx=output.getContext('2d')
  ctx.imageSmoothingQuality='high'
  for(let i=1;i<x.length;i++)for(let j=1;j<y.length;j++){
   const [sx,tx]=x[i-1],[sy,ty]=y[j-1]
   ctx.drawImage(cv,sx,sy,x[i][0]-sx,y[j][0]-sy,tx,ty,x[i][1]-tx,y[j][1]-ty)
  }
  materials.poses['ke-'+name]=[foot+pad,Y-top]
  write(vg+'/poses/ke-'+name+'.png',output.toBuffer('image/png'))
 }
 exportPose(k,reach[k])
 if(k==='4-6')exportPose('4-mid',228)
 if(k==='5-2')exportPose('5-mid',347)
}
async function actors(){
 const files=fs.readdirSync(source).filter(f=>!f.includes('#'))
 for(const [k,[x,y,size,mirror]] of Object.entries(anchors)){
  const stem=/^\d/.test(k)?'skill'+k.replace('-','_'):k
  const id=files.find(f=>f.split(/[.,~]/)[0]===stem)
  const img=await read(id.slice(0,-4))
  // 编辑器按常态身高 148/474 缩放。皇帝的待机冠尖离地约 199 px。
  const a=640/size,w=Math.round(img.width*a),h=Math.round(img.height*a)
  const cv=createCanvas(w,h),g=cv.getContext('2d')
  if(mirror){g.translate(w,0);g.scale(-1,1)}
  g.imageSmoothingQuality='high';g.drawImage(img,0,0,w,h)
  place(k,cv,Math.round(mirror?w-x*a:x*a),Math.round(y*a))
 }
}
// 从灰度纹理取透明度，只用于第九招的尘烟。
async function matte(id,fill){
 const img=await read('Fx_T_Shape_'+id),cv=createCanvas(180,180),g=cv.getContext('2d')
 g.drawImage(img,0,0,180,180)
 const image=g.getImageData(0,0,180,180)
 for(let i=0;i<image.data.length;i+=4){
  image.data[i+3]=image.data[i];image.data.set(fill,i)
 }
 g.putImageData(image,0,0);return cv
}
function stamp(g,img,x,y,w,h,a,alpha){
 g.save();g.translate(x,y);g.rotate(a);g.globalAlpha*=clamp(alpha)
 g.drawImage(img,-w/2,-h/2,w,h);g.restore()
}
async function swarm(){
 const wings=[await read('Fx_T_Shape_Flying_Roach_01_0'),await read('Fx_T_Shape_Flying_Roach_01_1')],flat=await read('Default')
 const dust=[await matte('Smoke_04_hw',[32,22,22]),await matte('Smoke_07',[53,34,30])]
 paint('nest','披风下的虫潮',406,120,30,15,(g,p,i)=>{
  for(let k=0;k<67;k++){
   const turn=k*tau*.618,phase=tau*i/30+turn
   const d=(44+135*r(k+6))*(.92+.08*sin(phase))
   const x=201+d*cos(turn+.22*sin(phase)),y=60+d*.23*sin(turn+.22*sin(phase))
   const sz=5+r(k+11)*8
   if(k%6)stamp(g,flat,x,y,sz,sz*.32,turn+sin(phase)*.4,.82)
   else stamp(g,wings[(k+i)%2],x,y-sin(phase)*13-14,sz*1.4,sz*1.4,turn+phase,.95)
  }
 })
 paint('flight','振翅扑面',496,190,24,24,(g,p,i)=>{
  for(let k=0;k<86;k++){
   const a=(p-.34*r(k+11))/(.43+r(k+28)*.22)
   if(a<0||a>=1)continue
   const x=33+431*a,y=108+(r(k+47)-.5)*143*(.35+.65*a)+13*sin(8*a+k)
   const sz=5+18*r(k+13)+17*a*a
   stamp(g,wings[(i+k)%2],x,y,sz,sz,Math.PI+.25*cos(k+a*17),ease(a*7)*ease(6-6*a))
  }
 })
 paint('dust','黑烟滚动',460,186,27,18,(g,p)=>{
  for(let k=0;k<44;k++){
   const v=clamp((p-r(k+8)*.33)/.67)
   if(!v||v>=1)continue
   const s=(56+98*r(k+1))*(.53+ease(v)*.68)
   const x=98+(r(k+22)*255)+46*v,y=123-r(k+56)*24-v*r(k+75)*66
   stamp(g,dust[k%2],x,y,s*1.31,s,r(k)*tau+v*.85,.77*ease(v*4)*(1-smooth(v)))
  }
 })
}
module.exports=async function build(){
 await actors()
 await swarm()
 require('./kaiser-impact.cjs')(paint)
}
