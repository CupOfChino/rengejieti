// BV1Gmb26ZEbt 的 9 个攻击段按转黑帧划分。防守只切换 gud，保留常态披风和投影。
'use strict'
const {fs,path,mod,write,vg,out,materials,scene,sec,audio,seq,loadImage,finish}=require('./stage.cjs')
const assert=require('node:assert/strict')
const native=require('./kaiser-native.json')
const {officialLayers}=require('./kaiser-native.cjs')
const entries=[
 ['皇帝的拳',0,141,[39,82]],['皇帝的鞭与拳',141,313,[49,65,104]],
 ['皇帝的捕食',313,449,[57]],['皇帝的笞刑',449,588,[41,61]],
 ['蜚蠊行军',796,982,[51,85,120]],['皇帝的窸窣',588,796,[52,73,93,132]],
 ['皇帝的截除',982,1153,[56,100]],['皇帝的晚宴',1519,1715,[65,94]],
 ['…儿子，要瞄准心脏才行。',1153,1519,[68,135,173,262]],['皇帝的盾',null,76,[]]
]
const raw='维导参考视频.mp4'
const poseKey=k=>'vg_ke-'+k
// 把最后一次突刺的火花和贯穿留在同一个工程。编辑器图层起点最多 8 秒，序列从第 240 帧起算。
async function lastStrike(){
 const sources=[['flight',242,24,221,95,581,.95],['point',258,13,215,117,632,.86],
  ['burst',262,11,336,119,403,.85],['flare',263,14,352,119,240,1],['point',262,17,246,117,559,.5],
  ['cone',261,20,242,119,548,1]]
 const atlas={}
 for(const [id] of sources){
  if(atlas[id])continue
  const a=atlas[id]=[]
  for(let j=0;j<materials.effects['ke-'+id][1];j++)a.push(await loadImage(path.join(out,vg,'fx','ke-'+id+'-'+j+'.png')))
 }
 // 围绕挂点 (221,100) 留足气环上下沿和针锋左端的透明边。
 const width=648,height=434
 seq('ke-last','蜚蠊皇帝 · 瞄准心脏末刺',width,height,43,30,(g,p,f)=>{
  for(const [id,from,len,x,y,w,alpha]of sources){
   const age=f+240-from
   if(age<0||age>=len)continue
   const a=atlas[id],img=a[Math.floor(a.length*age/len)]
   const h=w*img.height/img.width
   g.globalAlpha=alpha;g.drawImage(img,x+width/2-221-w/2,height/2+100-y-h/2,w,h)
  }
 })
}
function build(id){
 const [name,from,to,hits]=entries[id-1],n=to-(from||0),tag=String(id).padStart(2,'0')
 // 十招共用场上站位和地面高度。长臂负责够到目标，披风底部和投影始终固定。
 const x=222,d=338
 const {board:b,fx,save}=scene('蜚蠊皇帝 · '+name,n,poseKey('idle'),x,x+d)
 b.actors.left.rise=b.actors.right.rise=36
 const file=tag+'-'+name
 const audioKey='蜚蠊皇帝/'+file
 b.audioCues=from===null?[]:[audio(raw,from,n,audioKey)]
 b.hits=hits.map(sec)
 const poses=new Map(),react=new Map(),knock=new Map([[0,[0,0]],[n,[0,0]]])
 const pose=(...rows)=>{for(const [f,k]of rows)poses.set(f,k)}
 const push=(f,u,h=0)=>knock.set(f,[u,h])
 // 攻击原件统一挂在 officialLayers，自制特效保留给第九招和常驻虫群。
 const gain={flight:1.35,dust:1.28,flare:1.27,point:1.18}
 function paint(k,label,f,len,u,h,w,opt={}){
  const span=w*(gain[k]??1),size=Math.min(650,Math.round(span)),scale=span/size
  fx('ke-'+k,label,f,len,u,h,size,{...opt,sx:(opt.sx??1)*scale,sy:(opt.sy??1)*scale})
 }
 const right={side:'right'}
 function hit(f,weight=1,up=0,hold=10){
  react.set(f,'hurt');react.set(f+hold,'idle')
  push(f-1,0);push(f+2,Math.round(17*weight),up);push(f+4,Math.round(9*weight),up*.55)
  push(f+6,Math.round(14*weight),up*.28);push(f+hold+2,0)
  if(id===9&&f<=240)paint('flare','受击 · 碎金',f,12,0,120,Math.round(171*weight),right)
 }
 function punch(f,ready,hold=17){
  pose([ready,'4-2'],[ready+3,'4-3'],[ready+5,'4-4'],[f-4,'4-5'],[f-2,'4-mid'],[f-1,'4-6'],[f+2,'4-7'])
  pose([f+hold,'4-mid'],[f+hold+2,'4-5'])
  hit(f,1.15,5)
 }
 function arm(f){
  pose([f,'1-2'],[f+5,'1-3'],[f+17,'1-4'])
 }
 function jaws(start,f){
  pose([start,'3-2'],[start+7,'3-3'],[start+9,'3-4'],[start+11,'3-5'],[start+14,'3-6'],
       [start+17,'3-7'],[start+21,'3-8'],[f-12,'3-9'],[f-8,'3-10'],[f-1,'3-11'],[f+4,'3-12'])
 }
 function spike(f,force){
  pose([f-13,'5-1'],[f-2,'5-mid'],[f-1,'5-2'],[f+15,'5-mid'],[f+17,'5-1'])
  paint('point','针锋 · 一线贯穿',f-3,15,245,121,482,{alpha:.86})
  paint('cone','尖刺 · 锥形破空',f-1,16,242,119,548,{alpha:force>1?1:.84})
  paint('flight','尖刺掠过 · 虫翼',f-6,19,193,93,388,{alpha:.74,back:true})
  hit(f,force,2,9)
 }
 function finishPose(f){
  pose([f,'idle'])
 }
 // 下层虫群在整招内连续循环。击退和抛起只施加给受击方。
 for(let a=0;a<n;){
  const len=n-a<=75||a>=225?n-a:60
  paint('nest','披风下 · 虫群',a,len,0,4,331,{back:true})
  a+=len
 }
 for(let a=0;a<n;){
  const len=n-a<=240?n-a:205
  fx('shadow','皇帝投影',a,len,0,0,290,{back:true})
  fx('shadow','靶点投影',a,len,0,0,151,{...right,back:true});a+=len
 }
 if(id===9){
  // 起手的黑烟从披风下翻起，虫群先向前掠过，身体保持待机。
  paint('dust','脚下 · 浮尘',0,36,4,27,370,{back:true,dy:17})
  paint('flight','展臂前 · 振翅',1,29,79,78,340,{back:true,alpha:.84})
 }
 switch(id){
 case 1:
  punch(39,22);punch(82,58,40);finishPose(129);break
 case 2:
  arm(28);pose([48,'1-11'],[51,'1-4'],[61,'1-5'],[66,'1-6'],[73,'1-7'],[77,'1-4'],[84,'1-3'])
  hit(49,.89,6)
  hit(65,1,12)
  punch(104,87,47);finishPose(159);break
 case 3:
  jaws(19,57);hit(57,1.15,7,14);react.set(59,'hidden');react.delete(71);react.set(123,'hurt');react.set(132,'idle')
  push(119,-32,0);push(123,18,9);push(127,23,0);push(136,0)
  finishPose(125);break
 case 4:
  arm(21);pose([41,'1-11'],[45,'1-5'],[56,'1-6'],[63,'1-7'],[72,'1-8'],[79,'1-9'],[85,'1-10'],[94,'1-11'])
  hit(41,.86,7)
  hit(61,1.12,9,23)
  finishPose(133);break
 case 5:
  pose([16,'3-2'],[23,'3-3'],[29,'3-4'],[35,'3-5'],[46,'3-4'])
  for(const f of hits){
   hit(f,1.04,4,18)
  }
  finishPose(171);break
 case 6:
  arm(30);pose([50,'1-11'],[54,'1-4'],[69,'1-5'],[75,'1-6'],[82,'1-7'],[90,'1-8'],[96,'1-9'],[109,'1-10'],[130,'1-11'])
  hit(52,.86,6)
  for(const f of [73,93,132]){
   hit(f,f===132?1.37:.96,f===132?15:8)
  }
  finishPose(195);break
 case 7:
  pose([32,'2-2'],[40,'2-3'],[53,'2-4'],[56,'2-5'],[64,'2-6'],[74,'2-7'],[98,'2-8'],[107,'2-9'])
  hit(56,1.16,3,17)
  hit(100,1.3,11)
  finishPose(152);break
 case 8:
  jaws(23,65);hit(65,.97,2,19)
  pose([80,'3-13'],[82,'3-14'],[85,'3-15'],[89,'3-16'],[92,'3-17'],[97,'3-18'],
       [100,'3-17'],[103,'3-20'],[106,'3-17'],[109,'3-20'],[112,'3-17'],[115,'3-20'],
       [118,'3-17'],[122,'3-26'],[127,'2-2'],[133,'2-3'])
  react.set(67,'hidden');react.delete(84);react.set(81,'hurt')
  hit(94,1.24,3,38);react.set(95,'hidden');react.set(127,'hurt');react.set(146,'idle')
  push(126,-39,3);push(129,29,25);push(137,59,49);push(145,62,0);push(151,64,7);push(157,64,0);push(185,0)
  finishPose(180);break
 case 9:
  // 第四下在 8 秒之后。后半段换姿留在 steps 上，避免打开工程时把动作键截到第 240 帧。
  pose([39,'2-2'],[47,'2-3'],[97,'5-1'],[189,'5-1'],[228,'2-2'],[233,'2-3'])
  paint('dust','尖刺 · 拉满',32,35,-120,88,372,{back:true})
  for(let j=0;j<3;j++)spike(hits[j],j?1:1.14)
  fx('ego-veil','决胜 · 降暗',225,77,0,129,650,{side:'center',back:true,sx:1.28,sy:1.26})
  paint('last','最终突刺 · 显锋与贯穿',240,43,221,100,648)
  pose([256,'5-1'],[260,'5-mid'],[261,'5-2'],[307,'5-mid'],[309,'idle'])
  hit(262,1.43,15,13);react.delete(262);react.delete(275)
  push(280,54,0);push(311,54,0);push(334,0)
  break
 case 10:
  pose([9,'gud'],[64,'idle'])
  break
 }
 const sorted=m=>[...m].sort((a,b)=>a[0]-b[0])
 const late=sorted(poses).filter(([f])=>f>240)
 // 只在 8 秒后的动作切换处放键。全程无前踏、后坐或冲刺。
 const still=f=>({at:sec(f),x:0,y:0,face:1,reach:0})
 b.steps=[still(0),...late.map(([f,key])=>({...still(f),action:poseKey(key)})),still(n)]
 if(late.length)b.steps.at(-1).action=poseKey(late.at(-1)[1])
 b.targetSteps=sorted(knock).map(([f,[u,y]])=>({at:sec(f),x:u,y}))
 b.actors.left.cues=sorted(poses).filter(([f])=>f<=240).map(([f,k])=>({at:sec(f),action:poseKey(k)}))
 b.actors.right.cues=sorted(react).map(([f,action])=>({at:sec(f),action}))
 for(const k of poses.values())assert(materials.poses['ke-'+k],k)
 officialLayers(id,b,native.tracks)
 save('蟑螂皇帝/技能/'+file)
}
async function main(){
 // 暂存美术可以复用，源目录只读。常规生成不需要第三个参数。
 const cache=process.argv[3]
 if(cache){
  const d=path.join(path.resolve(cache),vg),src=JSON.parse(fs.readFileSync(path.join(d,'materials.json'),'utf8'))
  const reusable=new Set(["ke-nest","ke-flight","ke-dust","ke-flare","ke-burst","ke-point","ke-cone"])
  for(const group of ['poses','effects'])for(const [key,value]of Object.entries(src[group]))if(group==='poses'?key.startsWith('ke-'):reusable.has(key)){
   materials[group][key]=value
   const files=group==='poses'?['poses/'+key+'.png']:Array.from({length:value[1]},(_,i)=>'fx/'+key+'-'+i+'.png')
   for(const file of files)write(vg+'/'+file,fs.readFileSync(path.join(d,file)))
  }
 }else await require('./kaiser-art.cjs')()
 // 重建时使用已验过的前八招序列，避免从旧暂存目录重新引入自制武器层。
 for(const [key,meta] of Object.entries(native.effects)){
  materials.effects[key]=meta
  for(let i=0;i<meta[1];i++){
   const file=vg+'/fx/'+key+'-'+i+'.png'
   write(file,fs.readFileSync(path.join(mod,file)))
  }
 }
 await lastStrike()
 for(let i=1;i<=entries.length;i++)build(i)
 finish()
}
main().catch(e=>{console.error(e);process.exitCode=1})
