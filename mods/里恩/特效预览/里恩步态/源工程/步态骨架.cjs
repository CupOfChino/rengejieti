// 里恩探索步态。世界坐标采用原始贴图像素，向左行进，Y 向下。导出时转换为 Spine 坐标。
const fs=require('fs'), path=require('path'), {createCanvas,loadImage}=require('@napi-rs/canvas');
const root=path.resolve(__dirname,'../../..'), tmp=fs.mkdtempSync(path.join(root,'temp','RienRig-')), dest=path.join(tmp,'build'), art=path.join(dest,'images');
fs.mkdirSync(art,{recursive:true}); console.log(tmp);
const read=f=>loadImage(path.join(root,'resource/sd/左脸',f+'.png'));
const tau=2*Math.PI,rad=Math.PI/180, sin=a=>Math.sin(a*rad),cos=a=>Math.cos(a*rad),rot=([x,y],a)=>[x*cos(a)-y*sin(a),y*cos(a)+x*sin(a)];
const sub=([x,y],[u,v])=>[x-u,y-v],add=([x,y],[u,v])=>[x+u,y+v],mv=(p,x,y,a)=>add(p,rot([x,y],a)),len=p=>Math.hypot(...p),ang=([x,y])=>Math.atan2(y,x)/rad;
const clamp=x=>Math.min(1,Math.max(0,x)),mix=(a,b,t)=>a*(1-t)+b*t,ease=t=>(t=clamp(t),t*t*(3-2*t)),r=n=>Math.round(n*1000)/1000;
const TEX={}, slots=[],ATT={},BONES=[],seq=[];
function region(name,center,rect,fn,angle=0){
 let [x,y,w,h]=rect,c=createCanvas(w,h),q=c.getContext('2d');q.translate(-x,-y);
 function poly(col,p,line=0,outline='#030204'){q.beginPath();for(let i=0;i<p.length;i+=2)q.lineTo(p[i],p[i+1]);q.closePath();q.fillStyle=col;q.fill();if(line){q.strokeStyle=outline;q.lineWidth=line;q.lineJoin='round';q.stroke()}}
 const copy=(a,dx,dy,p)=>{q.save();q.beginPath();for(let i=0;i<p.length;i+=2)q.lineTo(p[i],p[i+1]);q.closePath();q.clip();q.drawImage(a,dx,dy);q.restore()};
 fn(poly,copy,q); const d=sub([x+w/2,y+h/2],center);
 TEX[name]={c,x:d[0],y:d[1],w,h,angle};fs.writeFileSync(path.join(art,name+'.png'),c.toBuffer('image/png'));
}
async function parts(){
 const [free,stand,hand,run]=await Promise.all(['持柄与衔接/skill1_4','持柄与衔接/skill1_1_#8689','持柄与衔接/skill1_2_#6280','基础动作/move'].map(read));
 // 拆出面具、头发与下颌。领口延伸到颈后，低头时不会透出背景。
 region('mask',[65,118],[3,-2,126,126],(p,copy)=>copy(stand,0,0,[3,-2,129,-2,129,118,97,118,89,108,81,115,64,123,54,122,34,111,4,109]));
 region('coat',[61,228],[19,100,100,139],(p,copy)=>{
   p('#070609',[49,141,57,109,78,104,87,126,95,149,75,183],2);
   p('#181519',[34,170,39,180,70,132,101,140,105,169,91,191,98,215,94,222,80,222,61,231,35,223,32,195],4);
   p('#393338',[76,203,96,205,95,210,79,207]);p('#050305',[90,216,98,214,96,223,77,228]);
   copy(free,-44,0,[27,129,49,117,62,117,78,111,97,119,115,130,105,149,99,171,98,181,91,186,99,205,88,218,78,226,62,235,53,231,46,234,22,219,28,206,31,198,35,190,35,181,28,165]);
 });
 region('hip',[61,228],[22,208,85,57],(p,copy)=>{
   p('#121013',[28,219,92,216,98,243,85,253,56,261,28,247],3);
   copy(stand,0,0,[31,223,55,220,84,220,101,243,97,252,87,250,67,245,48,245,25,239]);
   p('#000000',[26,232,55,245,62,261,32,243]);
 });
 // 近侧绣章上臂、前臂及白边袖口。插兜和跑动共用。
 region('crest',[108,146],[90,127,47,76],(p,copy)=>{
   p('#141215',[99,144,112,136,125,170,132,190,109,199,98,175],3);
   copy(stand,0,0,[114,129,134,133,135,185,120,195,104,199,96,170,104,148]);
 },-Math.atan2(45,10)/rad);
 region('bent',[118,191],[78,178,63,67],(p,copy)=>{
   p('#161417',[104,195,129,182,136,201,105,238,85,218],3);
   copy(stand,0,0,[82,218,105,197,102,195,128,179,141,207,103,242,87,227]);
 },-ang([-23,36]));
 region('pocket',[95,227],[79,209,29,35],(p,copy)=>{
   copy(stand,0,0,[80,218,92,213,108,233,102,244,94,235]);
 });
 // 手离开口袋后露出的手套，沿用同一套原画。
 region('relax',[15,252],[1,245,26,41],(p,copy)=>{
   p('#010103',[6,249,21,251,21,267,26,281,15,283,4,270]);
   copy(stand,0,0,[3,248,23,250,21,265,26,283,13,285,1,269]);
 },-83);
 region('salute',[32,174],[25,147,56,45],(p,copy)=>{
   copy(hand,-4,0,[26,166,34,163,46,151,50,154,70,148,73,153,60,159,76,156,79,162,59,166,59,168,77,166,79,172,64,174,75,179,75,184,58,180,51,181,34,188,27,181]);
 },13);
 region('touch',[16,119],[-2,56,48,70],(p,copy)=>{
   copy(run,0,0,[-1,59,7,57,16,73,21,59,29,60,26,75,40,72,44,81,24,94,29,110,24,118,14,123,4,120,7,107,6,92,-1,74]);
 },80);
 // 远臂在身体后方，袖口抬起时才越过前襟。
 region('sleeve',[0,0],[-18,-15,35,82],p=>{
  p('#080709',[-13,-2,-6,-11,9,-7,14,2,13,41,12,56,0,61,-14,53,-12,34,-15,30],3);
  p('#252326',[-13,1,-8,-6,-10,25,-13,30]);p('#141315',[0,-7,10,3,10,35,4,30,-4,12]);
  p('#000000',[-13,27,6,42,13,41,8,53,-11,48,-14,40]);
 },-90);
 region('cuff',[0,0],[-19,-14,38,76],p=>{
  p('#1b191b',[-12,-8,9,-9,14,4,13,19,15,51,-14,51,-13,29,-15,20,-13,11],3.5);
  p('#343034',[-12,13,-7,1,-9,35,-6,46,9,47,14,49,-12,50]);
  p('#000000',[-14,3,6,-8,11,0,-2,1,-12,11,1,4,-8,19,-14,23]);
  p('#f2eef1',[-13,50,14,50,12,56,-11,56],2.2);
  for(let y=32;y<=44;y+=6){p('#988861',[6,y,8,y-2,11,y,9,y+3,6,y+3],1.2);p('#ede2b4',[7,y,9,y-1,9,y+1,7,y+2])}
 },-90);
 // 西裤沿原稿明暗分面，膝盖互相覆盖。裤脚可以独立于鞋面翻转。
 for(let f of [0,1]){
  let key=f?'back':'front';
  region(key+'Thigh',[0,0],[-25,-23,50,139],p=>{
    p(f?'#060506':'#171517',[-19,-9,-9,-17,9,-17,18,-10,19,9,15,73,17,88,15,96,18,102,12,108,-10,109,-16,98,-16,45],3);
    if(f){
     p('#181618',[-17,-7,12,-10,17,1,14,31,-5,14,16,39,15,48,-16,15]);
     p('#000000',[-16,6,17,21,15,85,-16,52]);p('#1e1a1e',[-14,55,14,81,10,100,-15,70]);
     p('#3b363a',[15,54,15,91,10,90]);
    }else{
     p('#383336',[-18,-2,-12,-4,-12,16,-15,51,-11,81,-5,99,-13,98,-16,75]);
     p('#363135',[9,-11,18,-3,16,43,13,75,16,87,12,93,10,62]);
     p('#060406',[-5,-6,-2,11,-2,77,2,100,-5,74]);
     p('#000000',[-12,89,0,97,9,91,9,100,14,103,-5,107]);
    }
  },-90);
  region(key+'Shin',[0,0],[-25,-14,51,127],p=>{
   p('#161416',[-13,-4,-4,0,11,-6,15,-3,14,7,15,11,14,16,20,98,21,103,-18,104,-17,62,-16,16,-16,8,-14,4],3);
   p('#302d30',[-14,2,-10,6,-12,70,-11,96,3,98,9,91,11,96,17,91,19,101,-17,102]);
   p('#343034',[10,-4,15,-2,12,5,15,11,12,16,19,95,13,96,12,46,8,13]);
   if(f){p('#050405',[-15,-4,6,3,13,-4,9,7,2,5,-15,2]);p('#070607',[-15,14,-10,20,-12,94,-16,99])}
   else{p('#040304',[-13,-6,2,-2,10,-6,-2,14]);p('#050405',[-3,11,-1,46,0,100,-3,90])}
  },-90);
 }
 region('loafer',[33,420],[-2,404,57,40],(p,copy)=>{
  p('#030204',[16,406,46,408,48,431,20,438,10,429]);copy(stand,0,0,[-1,421,17,413,51,420,50,443,-1,443]);
 });
 region('toeOn',[103,425],[80,409,46,40],(p,copy)=>{
  p('#030204',[87,410,117,410,121,440,86,443]);copy(stand,0,0,[83,426,122,423,125,448,83,448]);
 });
}

// 每种步态定义单脚的支撑和腾空段，另一只脚错半圈。前掌离地前绕鞋尖滚动。
function foot(s,fast,i){
 const support=fast?.36:.595, stride=fast?450:248, start=fast?-79:-65, off=(i?1:-1)*(fast?6:10), phase=(s+(i?0:.5))%1;
 const ground=t=>{
   let a=(fast?10:12)*(1-ease(t/.078))-(fast?68:46)*ease((t-(fast?.19:.41))/(fast?.17:.185));
   const pivot=[a>0?13:-30,21], [x,y]=sub(pivot,rot(pivot,a));
   return [start+t*stride+off+x,424+y,a];
 };
 if(phase<=support)return ground(phase);
 let u=(phase-support)/(1-support), [x,y,a]=ground(support),[X,Y,A]=ground(0);
 let keys=fast?[[0,x,y,a],[.15,126+off,356,-87],[.23,130+off,329,-97],[.32,106+off,308,-100],[.43,68+off,303,-85],[.54,28+off,319,-65],[.67,-25+off,343,-34],[.79,-70+off,373,-7],[.90,-92+off,392,6],[1,X,Y,A]]:
 [[0,x,y,a],[.16,66+off,399,-47],[.38,25+off,396,-37],[.60,-28+off,404,-15],[.84,-71+off,411,8],[1,X,Y,A]];
 return curve(keys,u);
}
function curve(k,t){
 let j=1;while(t>k[j][0]&&j<k.length-1)j++;
 let a=k[j-1],b=k[j],p=k[j-2]||a,q=k[j+1]||b,h=b[0]-a[0],v=clamp((t-a[0])/h);
 return a.slice(1).map((x,i)=>{i++;return mix(x,b[i],ease(v)) + v*(1-v)*h*((1-v)*(b[i]-p[i])/(b[0]-p[0])-v*(q[i]-a[i])/(q[0]-a[0]))});
}
function gait(t,fast){
 let b=t%1, k=360*t, c=cos(k-17), hipY=fast?curve([[0,243],[.135,257],[.31,237],[.41,227],[.50,243]],t%.5)[0]:233+5.3*cos(k*2-67)-1.1*cos(2*k+5);
 let obj={y:hipY,angle:fast?-32+2.1*sin(2*k-28):-3+.95*cos(k*2+24),twist:fast?2*sin(k):3.8*sin(k-82),head:fast?17+1.4*cos(2*k):1+.7*sin(2*k-40),chest:0,sprint:fast?1:0,cycle:t,breath:0,swing:c,
   shoulder:fast?7*sin(k):0,rest:0,sway:fast?cos(k-23):0};
 for(let i of [0,1]){
  [obj['x'+i],obj['y'+i],obj['a'+i]]=foot(b,fast,i);
 }
 return obj;
}
function idle(t=0){
 return {y:228,angle:0,twist:0,head:0,chest:1,sprint:0,cycle:0,breath:-2.6*(1-cos(360*t)),swing:0,sway:0,shoulder:0,rest:1,
 x0:-28,y0:423,a0:0,x1:42,y1:425,a1:0};
}
const blend=(a,b,f)=>Object.fromEntries(Object.keys(a).map(k=>[k,mix(a[k],b[k],f)]));
const clips={idle:[90,idle],walk:[28,t=>gait(t,false)],run:[18,t=>gait(t,true)],
 walk_start:[11,t=>{
  let w=gait(0,false),s=blend(idle(),w,ease(t));s.chest=1-ease((t-.04)/.89);s.cycle=.78+.22*t;
  s.x0=mix(-28,w.x0,t*t*(2-t));s.y0=mix(420,w.y0,ease(t));s.a0=w.a0*ease((t-.54)/.46);
  [s.x1,s.y1,s.a1]=curve([[0,42,425,0],[.23,31,410,-13],[.5,-1,399,-12],[.84,-56,410,6],[1,w.x1,w.y1,w.a1]],t);
  s.y-=Math.sin(t*Math.PI)*1.5;return s;
 }],
 walk_end:[13,t=>{
  let w=gait(.5,false),s=blend(w,idle(),ease(t/.73));s.chest=ease((t-.30)/.70);s.cycle=.5+.32*ease(t/.76);
  s.x0=mix(w.x0,-28,1-(1-clamp(t/.82))**2);s.a0=w.a0*(1-ease(t/.2));s.y0=mix(w.y0,420,ease(t/.65));
  [s.x1,s.y1,s.a1]=curve([[0,w.x1,w.y1,w.a1],[.18,78,401,-41],[.4,60,396,-28],[.55,36,414,-7],[.67,42,425,0],[1,42,425,0]],t);
  s.y+=3.3*sin(t*360)*Math.sin(t*Math.PI);return s;
 }],
 run_start:[12,t=>{let s=blend(gait(.5*t,false),gait(.5*t,true),ease(t));s.sprint=ease(t/.86);return s}],
 run_end:[12,t=>{let s=blend(gait(.5+.5*t,true),gait(.5+.5*t,false),ease(t));s.sprint=1-ease((t-.13)/.87);return s}]};
function ik(a,b,l,m,side){
 let v=sub(b,a),d=len(v),angle=ang(v)+side*Math.acos(Math.max(-1,Math.min(1,(l*l+d*d-m*m)/(2*l*d))))/rad;
 return mv(a,l,0,angle)
}
function pose(s){
 let bones={},sl={},base=[61,s.y],bodyA=s.angle,run=s.sprint,lift=s.chest;
 function B(n,parent,pt,angle=0,stretch=1,length=0){
    if(!seq.includes(n)){seq.push(n);BONES.push({name:n,...(parent?{parent}:{}),...(length?{length}:{})})}
    bones[n]={p:pt,a:angle,z:stretch};
 }
 function paint(slot,bone,n){
    if(!ATT[slot]){slots.push({name:slot,bone});ATT[slot]={}}
    sl[slot]=n;
    if(n&&TEX[n]){let t=TEX[n],v=rot([t.x,t.y],t.angle);ATT[slot][n]={x:r(v[0]),y:r(-v[1]),width:t.w,height:t.h,rotation:r(-t.angle)}}
 }
 function link(n,parent,a,b,size){
   let d=sub(b,a);B(n,parent,a,ang(d),1,size);B(n+'Img',n,a,ang(d),len(d)/size);
 }
 B('root',null,[61,445]);B('hips','root',base);
 let waist=add(base,[0,s.breath*.35]),T=(x,y)=>mv(waist,x-61,y-228,bodyA);
 B('chest','hips',waist,bodyA);let neck=add(T(65,118),[s.twist*.55,s.breath*.65]);let headA=bodyA+s.head;
 B('head','chest',neck,headA);
 let far=add(T(40,147),[s.twist,s.breath*.35]),near=add(T(108,146),[-s.twist*.8,s.breath*.4]);
 // 交替负重。用两节骨骼反求膝盖方向，脚踝使用世界目标；伸展到极限时仅在接缝处消化少量长度。
 for(let i of [0,1]){
   let key=i?'front':'back',sign=i?1:-1;
   let hip=add(base,[sign*(14-4*run)-.35*s.twist,5]),shoe=[61+s['x'+i],s['y'+i]],d=len(sub(shoe,hip));
   let k=ik(hip,shoe,Math.max(d*.504,99),Math.max(d*.496,97.5),1);
   let bend=curve([[0,3],[.105,19],[.265,7],[.393,4],[.5,20],[.645,40],[.73,47],[.85,33],[.95,6],[1,3]],(s.cycle+(i?0:.5))%1)[0];
   let planted=mv(hip,d*.505,mix(bend,i?1:-2,s.rest),ang(sub(shoe,hip)));
   k=[mix(planted[0],k[0],run),mix(planted[1],k[1],run)];
   link(key+'Leg','hips',hip,k,100);link(key+'Calf',key+'Leg',k,shoe,100);B(key+'Foot',key+'Calf',shoe,s['a'+i]);
 }
 // 近手由插袋过渡到屈肘后摆，肩章不翻面。
 let pe=T(118,191),pw=T(95,227),bump=sin(180*run);
 let elbow=[mix(pe[0],near[0]+48-6*s.sway,run)+7*bump,mix(pe[1],near[1]+22+10*s.sway,run)];
 let wrist=[mix(pw[0],elbow[0]-12-12*s.sway,run)+12*bump,mix(pw[1],elbow[1]+53-3*s.sway,run)-9*bump];
 link('pocketArm','chest',near,elbow,46);link('pocketSleeve','pocketArm',elbow,wrist,43);
 B('pocketHand','pocketSleeve',wrist,mix(bodyA,ang(sub(wrist,elbow))+22,run));
 // 远手由垂下至抚胸。奔跑时白手套贴在头部局部坐标，肘点按肩、腕反算。
 let a=88+25*s.swing+bodyA, b=104+26*cos(360*s.cycle-23)+bodyA;
 let e=mv(far,52,0,a),w=mv(e,54,0,b),gloveA=b-12-6*cos(360*s.cycle-55);
 let ca=curve([[0,e[0],e[1],w[0],w[1],gloveA],[.29,18,198,1,238,92],[.55,9,190,7,217,59],[.78,8,185,22,189,19],[1,11,182,32,174,-13]],lift);
 let ctrl=Math.min(1,lift*4);
 e=[ca[0],ca[1]+(s.y-228+s.breath*.4)*ctrl];w=[ca[2],ca[3]+(s.y-228+s.breath*.4)*ctrl];gloveA=ca[4];
 let g='relax';
 if(lift>.47)g='salute';
 if(run>0){
   let tr=mv(neck,-38,-10,headA);
   let destW=add(tr,[0,0]), t=ease(run),arc=sin(180*run);
   w=[mix(w[0],destW[0],t)-59*arc,mix(w[1],destW[1],t)+12*arc];
   let bend=ik(far,w,54,58,-1);
   e=[mix(e[0],bend[0],ease(run/.43)),mix(e[1],bend[1],ease(run/.43))];
   gloveA=mix(gloveA,280+headA,ease(run/.85)); if(run>.53)g='touch';
 }
 link('freeArm','chest',far,e,52);link('freeSleeve','freeArm',e,w,54);B('whiteGlove','freeSleeve',w,gloveA);
 function limb(key){
   paint(key+'Shoe',key+'Foot',key==='front'&&s.rest>.77?'toeOn':'loafer');
   paint(key+'Pants',key+'LegImg',key+'Thigh');paint(key+'Hem',key+'CalfImg',key+'Shin');
 }
 let forward=lift>.15||run>.32;
 paint('farShoulder','freeArmImg','sleeve');paint('swingCuff','freeSleeveImg',forward?null:'cuff');paint('swingHand','whiteGlove',forward?null:g);
 limb('back');paint('waist','hips','hip');limb('front');
 paint('jacket','chest','coat');paint('pocket','pocketHand',run>.35?'relax':'pocket');paint('upper','pocketArmImg','crest');paint('elbow','pocketSleeveImg','bent');
 paint('face','head','mask');paint('highCuff','freeSleeveImg',forward?'cuff':null);paint('highHand','whiteGlove',forward?g:null);
 return {bones,sl};
}

function sample(name,t){return pose(clips[name][1](t))}
function paintPose(ctx,P,px,y,scale,side=1){
 ctx.save();ctx.translate(px,y);ctx.scale(scale*side,scale);ctx.translate(-61,-445);
 for(let {name,bone} of slots){let src=TEX[P.sl[name]];if(!src) continue;
 let {p,a,z}=P.bones[bone];ctx.save();ctx.translate(...p);ctx.rotate(a*rad);ctx.scale(z,1);ctx.rotate(src.angle*rad);ctx.drawImage(src.c,src.x-src.w/2,src.y-src.h/2);ctx.restore()}
 ctx.restore()
}
function sheet(labels,n,file,w=220,h=310){
 let c=createCanvas(n*w,Math.ceil(labels.length/n)*h),ctx=c.getContext('2d');ctx.fillStyle='#b3adb0';ctx.fillRect(0,0,c.width,c.height);ctx.font='13px Arial';ctx.imageSmoothingQuality='high';
 labels.forEach(([name,t],i)=>{let x=i%n*w+w*.55,y=(1+Math.floor(i/n))*h-24;ctx.fillStyle='#766568';ctx.fillRect(x-w*.55,y,w,1);ctx.fillStyle='#20191f';ctx.fillText(name+'  '+t.toFixed(2),x-45,y+15);paintPose(ctx,sample(name,t),x,y,(h-36)/455)});
 fs.writeFileSync(path.join(tmp,file+'.png'),c.toBuffer('image/png'));
}

const movie=[
 ['idle',45,45],['walk_start',0,11],['walk',0,56],['run_start',0,12],
 ['run',9,54],['run_end',0,12],['walk',0,42],['walk_end',0,13],['idle',0,45]];
const frames=movie.reduce((a,x)=>a+x[2],0);
function scene(f){
 f=((f%frames)+frames)%frames;
 for(let [name,from,count] of movie){
  if(f<count){let n=clips[name][0];return [name,((f+from)%n)/n]}
  f-=count;
 }
 return ['idle',.5];
}
clips.showcase=[frames,t=>{let [anim,v]=scene(t*frames);return clips[anim][1](v)}];

async function main(){
 await parts();let pose0=sample('idle',0);
 let poses=(n,k,end=false)=>Array.from({length:k},(_,i)=>[n,i/(end?k-1:k)]);
 if(process.argv.includes('check')){
   sheet([...poses('walk',12),...poses('run',18)],6,'loop',206,258);
   sheet([...poses('walk_start',6,true),...poses('run_start',6,true)],6,'change',240,330);
   sheet([['idle',0],['walk',.5],['run',.615]],3,'detail',407,505);sheet([...poses('walk_end',6,true),...poses('run_end',6,true)],6,'stop',202,300);return;
 }
 compile(pose0)
}
main().catch(e=>{console.error(e);process.exitCode=1})

function compile(rest){
 const wrap=x=>x-360*Math.floor((x+180)/360);
 function local(P,b){
   let o=P.bones[b.name],parent=P.bones[b.parent];
   if(!parent)return [0,0,0,1];
   let [x,y]=rot(sub(o.p,parent.p),-parent.a);
   return [x,-y,wrap(parent.a-o.a),o.z];
 }
 const D={skeleton:{spine:'3.8.75',images:'./images/',fps:30,width:444,height:470,x:-225,y:-6},
 bones:BONES.map(b=>{let [x,y,a,z]=local(rest,b);return {...b,x:r(x),y:r(y),rotation:r(a),scaleX:r(z)}}),
 slots:slots.map(o=>rest.sl[o.name]?{...o,attachment:rest.sl[o.name]}:o),skins:[{name:'default',attachments:ATT}],animations:{}};
 for(let [name,[N]] of Object.entries(clips)){
   let poses=Array.from({length:N+1},(_,i)=>sample(name,i/N)),bones={},tracks={};
   for(let b of BONES){
     if(!b.parent)continue;
     let [x,y,a,z]=local(rest,b),track={},translate=[],rotate=[],scale=[];
     for(let [i,P] of poses.entries()){
        let [X,Y,A,Z]=local(P,b),time=+(i/30).toFixed(6);
        translate.push({time,x:r(X-x),y:r(Y-y)});rotate.push({time,angle:r(wrap(A-a))});scale.push({time,x:r(Z/z),y:1});
     }
     for(let [key,list] of Object.entries({translate,rotate,scale})){
       let unit=key=='scale'?1:0,keys=key=='rotate'?['angle']:['x','y'];
       if(!list.some(q=>keys.some(k=>Math.abs(q[k]-unit)>.00001)))continue;
       track[key]=list.filter((q,i)=>i==0||i==N||keys.some(k=>Math.abs(list[i-1][k]+list[i+1][k]-2*q[k])>.00001));
     }
     if(Object.keys(track).length)bones[b.name]=track;
   }
   for(let sl of slots){
     let ar=[],prev;
     for(let i=0;i<=N;i++){
       let a=poses[i].sl[sl.name];
       if(prev!==a)ar.push({time:+(i/30).toFixed(6),name:a});
       prev=a;
     }
     if(ar.length>1||ar[0].name!==rest.sl[sl.name])tracks[sl.name]={attachment:ar};
   }
   D.animations[name]={bones,slots:tracks};
 }
 const write=(p,obj)=>fs.writeFileSync(p,JSON.stringify(obj));
 write(path.join(dest,'Rien.json'),D);
 let images={};for(let n in TEX)images[n]=TEX[n].c.toDataURL('image/png');
 write(path.join(tmp,'rig.json'),{data:D,images,movie,durations:Object.fromEntries(Object.entries(clips).map(([k,v])=>[k,v[0]]))});
 for(let name of ['walk','walk_start','walk_end','run','idle','run_start','run_end','showcase']){
 let target=path.join(tmp,name);fs.mkdirSync(target,{recursive:true});
 write(path.join(tmp,name+'.json'),{class:'export-png',exportType:'animation',skeletonType:'single',skeleton:'Rien',animationType:'single',animation:name,skinType:'current',scale:100,fps:30,renderImages:true,renderBones:false,renderOthers:false,renderSelection:false,maxBounds:true,open:false,lastFrame:true,rangeStart:0,rangeEnd:clips[name][0],msaa:0});
 }
 console.log('skeleton',D.bones.length,'slots',slots.length,'parts',Object.keys(TEX).length,fs.statSync(path.join(dest,'Rien.json')).size);
}


