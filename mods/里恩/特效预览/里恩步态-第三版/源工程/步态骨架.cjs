// 里恩探索步态。世界坐标采用原始贴图像素，向左行进，Y 向下。导出时转换为 Spine 坐标。
const fs=require('fs'), path=require('path'), {createCanvas,loadImage}=require('@napi-rs/canvas');
const root=path.resolve(__dirname,'../../..');fs.mkdirSync(path.join(root,'temp'),{recursive:true});const tmp=fs.mkdtempSync(path.join(root,'temp','RienRig-')), dest=path.join(tmp,'build'), art=path.join(dest,'images');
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


 // 单独的冲跑下身。以 move 原稿的裤缝、裤口、鞋底为准，露出的关节内侧用原色补全。
 function strip(name,a,b,mask,fill){
  let v=sub(b,a);
  region(name,[0,0],[-25,-29,151,60],(p,copy,q)=>{
   fill(p);q.save();q.scale(100/len(v),1);q.rotate(-ang(v)*rad);q.translate(-a[0],-a[1]);copy(run,0,0,mask);q.restore();
  });
 }
 region('driveHip',[157,190],[107,160,96,63],(p,copy)=>{
   p('#100e10',[117,191,128,178,172,171,188,191,168,214,127,213],3);
   copy(run,0,0,[112,188,143,180,169,166,199,168,201,194,169,211,150,221,109,210]);
 });
 strip('strideFront',[166,195],[253,250],[152,184,181,179,207,179,277,234,245,268,160,218,147,203],p=>{
   p('#151315',[-14,-15,17,-17,80,-16,104,-14,114,-6,112,10,101,15,-8,16],3);
   p('#393238',[-4,-13,99,-14,109,-9,60,-10,-3,-10]);
 });
 strip('driveFront',[253,250],[330,303],[255,231,347,286,323,322,239,263],p=>{
   p('#141214',[-10,-11,-2,-16,11,-15,32,-11,30,14,-3,15,-11,10],3);
 });
 strip('strideBack',[142,205],[76,257],[108,207,145,201,175,216,105,265,69,273,54,271],p=>{
   p('#111011',[-11,-15,14,-18,100,-14,111,-6,115,8,94,16,5,16,-16,7],3);
 });
 strip('driveBack',[76,257],[190,265],[68,266,118,248,146,240,194,246,190,286,69,276],p=>{
   p('#030203',[-13,0,-5,-12,7,-15,25,-17,101,-16,101,17,-6,16],2);
 });
 region('sprintShoe',[0,0],[-36,-23,58,49],(p,copy,q)=>{
   p('#020202',[-31,20,-21,6,-15,-9,14,-10,14,20]);
   q.save();q.beginPath();q.rect(-31,-19,46,36);q.clip();q.rotate(79*rad);q.translate(-329,-302);copy(run,0,0,[327,315,340,289,358,289,360,339,335,339]);q.restore();
   p('#040304',[-31,17,15,17,15,21,-31,21]);p('#776e46',[-31,18,14,18,14,20,-31,20]);p('#f5e8a3',[-30,18,-27,18,-27,20,-30,20]);p('#dccb8f',[10,18,13,18,13,20,10,20]);
 });
 // 冲跑沿用左脸的前倾领口、扶面罩与收腕姿势。上臂、袖口和头部分别绕原稿关节转动。
 region('driveCoat',[157,190],[37,68,135,143],(p,copy)=>{
  p('#110f12',[67,112,83,83,122,90,148,121,158,181,134,198,95,152],3);
  copy(run,0,0,[39,117,83,82,115,73,134,85,142,119,153,126,164,148,153,163,155,192,145,201,126,199,109,181,106,175,76,154,62,145,56,136,39,136]);
 },46);
 region('driveCollar',[80,100],[-3,-3,140,128],(p,copy)=>{
  copy(run,0,0,[-1,-2,137,-2,135,73,110,85,101,84,85,92,78,104,51,122,33,104,27,105,25,117,16,121,3,118,-2,111]);
 },18);
 region('driveElbow',[23,165],[-2,105,47,83],(p,copy)=>{
  p('#0b090c',[2,118,28,112,40,146,25,176,14,183],2);
  p('#0a080b',[7,116,10,111,24,111,24,121,11,124],2);
  p('#dad6d9',[9,111,21,111,22,117,13,119,9,118]);
  copy(run,0,0,[-2,119,17,117,31,113,40,147,35,166,11,188,-1,170]);
 },-ang([-7,-47]));
 region('driveArm',[67,140],[9,118,78,72],(p,copy)=>{
  p('#1b191b',[69,130,79,149,21,181,24,160,47,139],3);
  copy(run,0,0,[40,122,82,152,12,189,34,146,34,130]);
 },-ang([-44,25]));
 region('driveCrest',[130,98],[110,76,90,49],(p,copy)=>{
  p('#161417',[120,88,130,84,190,95,181,119,136,118],2);
  copy(run,0,0,[113,83,131,76,192,94,179,118,141,123,122,111]);
 },-ang([54,10]));
 region('driveWrist',[184,108],[152,88,55,102],(p,copy)=>{
  p('#151415',[172,104,196,96,193,156,164,155],3);
  copy(run,0,0,[171,99,201,91,204,163,193,175,166,171,164,185,155,185,157,163,164,152,167,116]);
 },-ang([-10,52]));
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
// 每步 12 帧，根骨骼跟随匀速镜头。横向偏移取向左为负。
// 第 0 帧落地，1..4 帧吸收重心，5..8 帧压前掌蹬伸，9..11 帧腾空换脚。
// 每行是时点、髋部相对镜头的横移、髋高（向下为正）、躯干角、头部相对躯干角。
// move 的髋部到领口是 (-77,-90)，美术原稿相对竖直线约 40.55°；骨骼 -50.45° 时可见前倾约 45°。
const strideKeys=[
 [0,-21,251,-50.45,30],[1,-16,263,-49.5,30],[2,-1,273,-49,29],
 [3,15,278,-49.5,28.5],[4,25,277,-51,28.8],[5,25,273,-53,30],
 [6,17,264,-54,31.5],[7,5,257,-53.5,32],[8,-4,254,-51.8,31.5],
 [9,-11,248,-50.8,31],[10,-17,245,-50.45,30.5],[11,-21,246,-50.45,30],[12,-21,251,-50.45,30]
];
function driveAt(t){return curve(strideKeys,Math.min(12,t*24))}
// 以向左为前方。支撑期鞋底按地面速度后移，滚动轴依次为后跟、全掌、前掌。
// 冲跑末端的后脚脚尖压地，另一只脚先收至腰下，再前伸。两足相位相差半圈。
function foot(s,fast,i){
 const support=fast?1/3:.58, stride=fast?666:196, start=fast?-39:-47, off=(i?1:-1)*(fast?5:8), phase=(s+(i?0:.5))%1;
 const ground=t=>{
   let a=fast?-4-9*(1-ease(t/.07))-68*ease((t-.154)/(support-.154)):6*(1-ease(t/.068))-26*ease((t-.415)/(support-.415));
   const pivot=[a>0?14:-31,21], [x,y]=sub(pivot,rot(pivot,a));
   // 承重时用脚尖做世界锚点。减去相机内的冲量，避免角色向前送时鞋底同时向前滑。
   const follow=fast?strideKeys[0][1]-driveAt(t)[0]:0;
   return [start+t*stride+off+x+follow,424+y,a];
 };
 if(phase<=support)return ground(phase);
 let u=(phase-support)/(1-support), [x,y,a]=ground(support),[X,Y,A]=ground(0);
 let keys=fast?[[0,x,y,a],[.11,135+off,378,-92],[.23,124+off,344,-108],[.35,100+off,324,-112],[.48,75+off,323,-102],[.60,44+off,338,-85],[.75,23+off,350,-78],[.835,-27+off,373,-44],[.922,-60+off,401,-14],[1,X,Y,A]]:
 [[0,x,y,a],[.14,53+off,408,-30],[.34,32+off,408,-23],[.53,0+off,410,-13],[.70,-33+off,414,-1],[.865,-51+off,418,4],[1,X,Y,A]];
 return curve(keys,u);
}
function curve(k,t){
 let j=1;while(t>k[j][0]&&j<k.length-1)j++;
 let a=k[j-1],b=k[j],p=k[j-2]||a,q=k[j+1]||b,h=b[0]-a[0],v=clamp((t-a[0])/h);
 return a.slice(1).map((x,i)=>{i++;return mix(x,b[i],ease(v)) + v*(1-v)*h*((1-v)*(b[i]-p[i])/(b[0]-p[0])-v*(q[i]-a[i])/(q[0]-a[0]))});
}
function gait(t,fast){
 let b=t%1, k=360*t, c=cos(k-17), stance=fast?driveAt(t%.5):null,hipY=fast?stance[1]:231+3.9*cos(k*2-77)-.6*cos(2*k+5);
 let obj={drive:fast?stance[0]:0,y:hipY,angle:fast?stance[2]:-2.3+.88*cos(k*2+24),twist:fast?2*sin(k):3.8*sin(k-82),head:fast?stance[3]:1+.7*sin(2*k-40),chest:0,sprint:fast?1:0,cycle:t,breath:0,swing:c,
   shoulder:fast?7*sin(k):0,rest:0,sway:fast?cos(k-23):0};
 for(let i of [0,1]){
  [obj['x'+i],obj['y'+i],obj['a'+i]]=foot(b,fast,i);
 }
 return obj;
}
// 过渡段中的旋转与平移分开插值，脚尖的圆弧会穿地。按当前鞋底角度重算接触高度。
function groundPose(s,weight){
 for(let i of [0,1]){
  let a=s['a'+i],v=445-21*cos(a)-(a>0?14:-31)*sin(a);
  if(i===weight || s['y'+i]>v)s['y'+i]=v;
 }
 return s;
}
function plantX(s,i,ground){
 const a=s['a'+i];s['x'+i]=ground+(1-cos(a))*(a<0?-31:14)+21*sin(a);
}
function idle(t=0){
 return {y:228,angle:0,twist:0,head:0,chest:1,sprint:0,cycle:0,breath:-2.6*(1-cos(360*t)),swing:0,sway:0,shoulder:0,rest:1,
 x0:-28,y0:424,a0:0,x1:42,y1:424,a1:0};
}
const blend=(a,b,f)=>Object.fromEntries(Object.keys(a).map(k=>[k,mix(a[k],b[k],f)]));
// 时间轴仍为 30 fps。每步只放四张姿势，落脚 1 格、蓄力 1 格、蹬伸 5 格、腾空 5 格。
// 第二列是连续动作里的采样位置。左右腿相差 12 格，足尖与地面同拍。
// 走跑切换沿用连续动作，入点和出点都是落脚。
const beats=[[0,0],[1,3.8],[2,8],[7,9.15]];
function dashPose(t){
 const f=(Math.round(24*t*1e6)/1e6)%24, side=f>=12?12:0, i=f-side;
 const [,mark]=beats.filter(([at])=>at<=i).pop();
 const s=gait((side+mark)/24,true);
 if(mark===3.8){s.drive-=9;s.y-=5; s.x0+=9; s.x1+=9}
 return s;
}
const clips={idle:[90,idle],walk:[28,t=>gait(t,false)],run:[24,dashPose],run_smooth:[24,t=>gait(t,true)],
 walk_start:[11,t=>{
  let w=gait(0,false),s=blend(idle(),w,ease(t));s.chest=1-ease((t-.04)/.89);s.cycle=.78+.22*t;
  s.a0=w.a0*ease((t-.54)/.46);
  s.x0=mix(-28,43,t*t*(2-t))-31-(-31*cos(s.a0)-21*sin(s.a0));
  [s.x1,s.y1,s.a1]=curve([[0,42,424,0],[.23,32,414,-11],[.5,-1,406,-9],[.84,-38,417,4],[1,w.x1,w.y1,w.a1]],t);
  s.y-=Math.sin(t*Math.PI)*1.5;return groundPose(s,0);
 }],
 walk_end:[13,t=>{
  let w=gait(.5,false),s=blend(w,idle(),ease(t/.73));s.chest=ease((t-.30)/.70);s.cycle=.5+.32*ease(t/.76);
  s.a0=w.a0*(1-ease(t/.2));s.x0=mix(-55,-28,1-(1-clamp(t/.82))**2)+14-(14*cos(s.a0)-21*sin(s.a0));
  [s.x1,s.y1,s.a1]=curve([[0,w.x1,w.y1,w.a1],[.18,60,410,-26],[.4,45,409,-17],[.55,36,414,-7],[.67,42,424,0],[1,42,424,0]],t);
  s.y+=3.3*sin(t*360)*Math.sin(t*Math.PI);return groundPose(s,0);
 }],
 run_start:[12,t=>{let s=blend(gait(.5*t,false),gait(.5*t,true),ease(t));s.sprint=ease(t/.92);if(t<=2/3)plantX(s,1,-39+196/28*12*t+255*t*t-s.drive);return groundPose(s,t<=2/3?1:-1)}],
 run_end:[12,t=>{let s=blend(gait(.5+.5*t,true),gait(.5+.5*t,false),ease(t));s.sprint=1-ease((t-.13)/.87);plantX(s,0,-65+235*t-230*t*t+103*t*t*t-s.drive);return groundPose(s,0)}]};
function ik(a,b,l,m,side){
 let v=sub(b,a),d=len(v),angle=ang(v)+side*Math.acos(Math.max(-1,Math.min(1,(l*l+d*d-m*m)/(2*l*d))))/rad;
 return mv(a,l,0,angle)
}
function pose(s){
 let bones={},sl={},base=[61+(s.drive||0),s.y],bodyA=s.angle,run=s.sprint,lift=s.chest;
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
 let profile=run>=.84, turn=ease((run-.38)/.57);
 const towards=(a,b)=>[mix(a[0],b[0],turn),mix(a[1],b[1],turn)];
 const dash=(x,y)=>mv(waist,x-157,y-190,bodyA+46);
 neck=towards(neck,dash(80,100)); B('head','chest',neck,headA);
 let far=add(T(40,147),[s.twist,s.breath*.35]),near=add(T(108,146),[-s.twist*.8,s.breath*.4]);
 near=towards(near,dash(130,98));far=towards(far,dash(67,140));
 // 交替负重。用两节骨骼反求膝盖方向，脚踝使用世界目标；伸展到极限时仅在接缝处消化少量长度。
 for(let i of [0,1]){
   let key=i?'front':'back',sign=i?1:-1;
   let hip=add(base,[sign*(14-4*run)-.35*s.twist,5]),shoe=[base[0]+s['x'+i],s['y'+i]],d=len(sub(shoe,hip));
   let k=ik(hip,shoe,Math.max(d*.504,99),Math.max(d*.496,97.5),1);
   // 蹬伸到最后一瞬接近直腿；由接触点插值，避免 IK 到极限突然弹直。
   let phase=(s.cycle+(i?0:.5))%1,extend=curve([[0,0],[.21,0],[.25,.10],[7/24,.33],[8/24,.94],[9/24,.46],[.425,0],[.5,0],[1,0]],phase)[0];
   let line=mv(hip,d*.505,3.6,ang(sub(shoe,hip)));
   k=[mix(k[0],line[0],clamp(extend)),mix(k[1],line[1],clamp(extend))];
   let bend=curve([[0,2],[.095,7],[.25,2],[.396,2],[.5,10],[.627,23],[.718,30],[.825,18],[.946,4],[1,2]],(s.cycle+(i?0:.5))%1)[0];
   let planted=mv(hip,d*.505,mix(bend,i?1:-2,s.rest),ang(sub(shoe,hip)));
   k=[mix(planted[0],k[0],run),mix(planted[1],k[1],run)];
   link(key+'Leg','hips',hip,k,100);link(key+'Calf',key+'Leg',k,shoe,100);B(key+'Foot',key+'Calf',shoe,s['a'+i]);
 }
 // 近手由插袋过渡到屈肘后摆，肩章不翻面。
 let pe=T(118,191),pw=T(95,227),bump=sin(180*run);
 let elbow=[mix(pe[0],near[0]+48-6*s.sway,run)+7*bump,mix(pe[1],near[1]+22+10*s.sway,run)];
 let wrist=[mix(pw[0],elbow[0]-12-12*s.sway,run)+12*bump,mix(pw[1],elbow[1]+53-3*s.sway,run)-9*bump];
 let shoulderSwing=3.8*s.sway;
 elbow=towards(elbow,mv(near,54,10,bodyA+46+shoulderSwing));
 wrist=towards(wrist,mv(elbow,-10,52,bodyA+46+shoulderSwing));
 link('pocketArm','chest',near,elbow,46);link('pocketSleeve','pocketArm',elbow,wrist,43);
 B('pocketHand','pocketSleeve',wrist,mix(bodyA,ang(sub(wrist,elbow))+22,run));
 // 远手由垂下至抚胸。奔跑时白手套贴在头部局部坐标，肘点按肩、腕反算。
 let a=88+22*s.swing+bodyA, b=103+24*cos(360*s.cycle-23)+bodyA;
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
 e=towards(e,dash(23,165));
 w=towards(w,mv(neck,-64,18,headA+18));
 link('freeArm','chest',far,e,52);link('freeSleeve','freeArm',e,w,54);B('whiteGlove','freeSleeve',w,gloveA);
 function limb(key){
   const fg=key==='front';
   paint(key+'Shoe',key+'Foot',profile?'sprintShoe':fg&&s.rest>.77?'toeOn':'loafer');
   paint(key+'Pants',key+'LegImg',profile?(fg?'strideFront':'strideBack'):key+'Thigh');
   paint(key+'Hem',key+'CalfImg',profile?(fg?'driveFront':'driveBack'):key+'Shin');
 }
 let forward=lift>.15||run>.32;
 paint('farShoulder','freeArmImg',profile?'driveArm':'sleeve');paint('swingCuff','freeSleeveImg',forward?null:'cuff');paint('swingHand','whiteGlove',forward?null:g);
 limb('back');paint('waist','hips',profile?'driveHip':'hip');limb('front');
 paint('jacket','chest',profile?'driveCoat':'coat');paint('pocket','pocketHand',profile?null:run>.35?'relax':'pocket');paint('upper','pocketArmImg',profile?'driveCrest':'crest');paint('elbow','pocketSleeveImg',profile?'driveWrist':'bent');
 paint('face','head',profile?'driveCollar':'mask');paint('highCuff','freeSleeveImg',profile?'driveElbow':forward?'cuff':null);paint('highHand','whiteGlove',!profile&&forward?g:null);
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
 ['run',12,72],['run_end',0,12],['walk',0,42],['walk_end',0,13],['idle',0,45]];
const runAt=movie.slice(0,movie.findIndex(([name])=>name==='run')).reduce((a,x)=>a+x[2],0);
const runEnd=runAt+movie.find(([name])=>name==='run')[2];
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
   sheet([['run',.12],['run',1/3],['run',.93],['run_start',.7]],2,'large',680,813);
   sheet([0,1,2,7,12,13,14,19].map(f=>['run',f/24]),4,'poses',305,360);
   sheet([...poses('walk_start',6,true),...poses('run_start',6,true)],6,'change',240,330);
   sheet([['idle',0],['walk',.5],['run',.333333]],3,'detail',407,505);sheet([...poses('walk_end',6,true),...poses('run_end',6,true)],6,'stop',202,300);return;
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
 const D={skeleton:{spine:'3.8.75',images:'./images/',fps:30,width:456,height:470,x:-229,y:-6},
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
       // 只对奔跑段使用 Spine 阶梯曲线。跳过重复的格，段尾保留正常衔接。
       track[key]=list.filter((q,i)=>{
         const j=name==='run'?i:name==='showcase'&&i>=runAt&&i<runEnd?i-runAt:-1;
         if(j>=0 && i<N){
           if(!beats.some(([at])=>at===j%12))return false;
           q.time=Math.floor(i*1e6/30)/1e6;q.curve='stepped';return true;
         }
         return i==0||i==N||(name==='showcase'&&i===runEnd)||keys.some(k=>Math.abs(list[i-1][k]+list[i+1][k]-2*q[k])>.00001);
       });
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


