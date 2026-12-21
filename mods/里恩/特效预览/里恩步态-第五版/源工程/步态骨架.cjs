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


 // 连跑保留原四张姿势和原画坐标。
 // (157,190) 为腰部注册点，前景是里恩左腿。右腿退后时减弱裤线和鞋底反光。
 function sprite(id,draw){
   region(id,[157,190],[0,0,359,339],(p,copy,q)=>{
     draw(p,copy,q);
     // 腰带以上完整复用原画，保留面具、手套、臂章、外套下摆与裤腰的叠放关系。
     copy(run,0,0,[0,0,359,0,199,175,200,181,196,182,179,180,166,179,161,185,152,193,148,200,110,201,0,201]);
   });
 }
 function pen(p){
   return (c,v,w=0)=>p(c,v,w,'#030203');
 }
 function dress(p){
   // 腰口保留原图，腹部阴影盖住远腿的上边缘。
   p('#100f11',[116,178,153,170,185,180,188,199,164,216,131,215,115,202],3);
   p('#050406',[115,196,153,194,171,212,147,220,134,214,122,213,113,207,111,202],2);
   p('#2a272b',[119,193,132,194,147,201,116,199]);
   p('#141214',[114,204,130,205,158,203,155,205,124,207,117,208]);
 }
 function sole(P,x,y,rot,near){
   // 鞋尖在原画右下角，坐标以鞋底末端为基点。
   const shape=(col,v,w=0)=>{
     let a=[];for(let i=0;i<v.length;i+=2)a.push(...mv([x,y],v[i],v[i+1],rot));P(col,a,w);
   };
   shape('#020202',[-35,-25,-26,-39,-13,-45,-7,-46,0,-1,-10,0,-15,-9,-32,-21],1.4);
   if(near){
     shape('#151414',[-25,-36,-15,-42,-19,-30,-11,-13,-20,-23]);
     shape('#82754d',[-10,-43,-8,-43,-1,-2,-4,-2]);
     shape('#ebe6ab',[-10,-42,-8,-42,-7,-38,-9,-38]);
     shape('#ded7a1',[-5,-6,-2,-6,-1,-2,-4,-2]);
   }
 }
 function passing(P,near){
   // 收回刚蹬完的腿。大腿从裤腰垂下，小腿斜收到身后，鞋尖离地。
   sole(P,236,284,-7,near);
   P(near?'#161416':'#030203',[162,226,191,226,197,234,203,236,222,249,206,270,177,254,169,249],3);
   if(near){
     P('#353136',[168,240,181,252,209,265,206,268,178,253]);
     P('#3c363b',[192,233,201,237,220,249,218,254,209,245]);
     P('#060406',[173,242,192,244,214,258]);
     P('#383237',[202,266,218,249,220,251,206,268]);
   }
   P(near?'#151416':'#0b090a',[147,183,164,177,191,182,193,197,194,226,198,234,191,243,170,251,159,240,149,208],3.2);
   P(near?'#373136':'#1d1a1e',[178,182,189,184,191,192,193,229,189,235,186,202]);
   P('#060406',[152,192,166,207,177,243,167,219,155,209]);
   P('#040304',[170,245,192,232,190,241,180,246,174,246]);
   if(near)P('#353035',[160,179,191,181,192,185,162,181]);
 }
 function loadLeg(P,near){
   // 参照示意的前膝折角。前掌踩地，后跟高于鞋尖，膝盖外轮廓保持尖角。
   // 前掌着地，鞋尖向行进方向折平，抬起的鞋跟接在裤口后侧。
   P('#020202',[176,304,188,287,201,291,206,289,212,291,209,305,204,318,199,325,192,329,172,329,171,325,176,322,183,320,185,315],1.5);
   if(near){
     P('#171416',[187,316,199,303,195,315,190,321,178,325,185,320]);
     P('#83794c',[208,292,211,292,207,306,202,318,198,324,191,328,173,328,173,326,190,326,196,322,200,317,205,305]);
     P('#f0e7b0',[207,292,210,292,209,296,206,296]);
     P('#e9dea5',[173,326,178,326,178,328,173,328]);
   }
   P(near?'#151415':'#030203',[98,261,119,242,136,252,150,264,171,274,204,295,188,320,156,298,148,292,136,287,105,268],3);
   if(near){
     P('#363134',[101,262,132,279,154,292,161,298,184,313,190,307,187,318,154,296,147,291,136,286]);
     P('#3c363a',[139,257,153,268,170,275,202,296,199,300,173,282,151,272]);
     P('#070507',[106,262,130,269,157,284,135,275]);
     P('#302c2f',[184,312,200,296,202,297,188,317]);
   }
   P(near?'#161416':'#0e0c0f',[96,261,108,240,112,236,119,214,126,199,150,193,165,206,152,231,143,242,133,255,120,262,107,264],3);
   P(near?'#363237':'#1c1a1e',[101,258,109,241,115,235,120,218,124,215,118,236,111,242]);
   P(near?'#413b3f':'#292528',[105,261,125,254,139,239,151,216,158,213,142,241,130,254,120,259]);
   P('#050304',[102,260,122,239,137,219,132,231,121,242]);
   if(near)P('#282427',[116,236,128,206,141,204,123,225]);
   P('#030203',[102,262,119,260,135,253,128,259,110,265]);
 }
 function otherSide(P,copy){
   // 远侧长腿沿用原裤脚和鞋底轮廓，屈起的左腿在它之前。
   copy(run,-9,0,[147,186,185,173,208,177,359,280,359,339,335,339,159,218]);
   P('#050405',[143,188,185,182,248,233,263,238,329,288,314,314,246,267,200,237,152,211]);
   P('#211e21',[178,185,250,237,260,238,322,284,312,280,255,242,247,242]);
   P('#151316',[159,210,232,255,314,311,313,313,230,258]);
   P('#010101',[311,313,329,291,341,290,349,337,339,338,332,326]);
   dress(P);
   sole(P,204,303,-7,true);
   P('#131214',[45,269,85,243,119,240,179,249,174,287,144,284,104,281,75,277],3.5);
   P('#383438',[60,270,98,274,133,277,171,282,172,270,173,284,118,279,87,277]);
   P('#312c30',[110,241,177,251,177,255,139,249]);
   P('#020102',[62,267,92,262,136,264,165,273,89,265]);
   P('#151315',[44,269,73,243,105,219,121,204,149,181,184,181,191,199,173,219,120,244,99,256,65,269],3.6);
   P('#343034',[153,183,182,183,184,186,157,186,101,228,85,238,101,223]);
   P('#363135',[51,266,91,253,109,244,162,217,184,204,172,217,119,243,101,254,81,261]);
   P('#030203',[57,265,93,239,135,212,119,225,78,253]);
   P('#080708',[49,268,69,267,96,256,102,258,78,267]);
   P('#070609',[116,200,149,200,163,182,158,201,144,205,116,208]);
   P('#312e31',[164,180,192,181,191,184,166,182]);
 }
 region('dashLeft',[157,190],[0,0,359,339],(p,copy,q)=>q.drawImage(run,0,0));
 fs.copyFileSync(path.join(root,'resource/sd/左脸/基础动作/move.png'),path.join(art,'dashLeft.png'));
 sprite('dashRight',(p,copy)=>otherSide(pen(p),copy));
 sprite('toRight',p=>{let P=pen(p);loadLeg(P,false);dress(P);passing(P,true)});
 sprite('toLeft',p=>{let P=pen(p);passing(P,false);dress(P);loadLeg(P,true)});
 // 蹬伸后足跟向上收，摆动脚从髋下向地面展开。第二个过渡把承重腿推到斜后方。
 // 轮廓按原裤线分面，远侧裤脚压暗，弯曲前掌在接地和推离时分别用两种鞋形。
 function recover(P,n){
   sole(P,293,313,-1,n);
   P(n?'#141315':'#030203',[197,245,216,232,226,240,244,249,278,272,262,300,205,266,199,262],3.3);
   if(n){
    P('#393337',[217,235,235,246,245,250,276,272,273,277,243,254,233,251,216,240]);
    P('#353034',[205,258,212,265,259,295,264,291,262,297,205,264]);
    P('#060406',[210,250,235,267,253,284,217,261]);
    P('#353134',[259,294,273,271,276,273,262,298]);
   }
   P(n?'#161416':'#090809',[148,182,181,179,192,184,219,221,227,229,228,239,216,251,207,265,199,261,184,238,156,210,145,194],3.5);
   P(n?'#3c373a':'#231f23',[171,180,187,182,221,226,225,228,222,233,212,221,184,187,168,184]);
   P('#060506',[152,189,199,247,178,228,153,206]);
   P('#050405',[191,249,212,246,224,233,222,240,209,253,207,262,200,259]);
   if(n)P('#302b30',[157,201,189,237,201,257,190,245,157,207]);
 }
 function reach(P,n){
   // 裤口略向前收，给后膝与亮色鞋底留出空隙。
   const base=P;P=(c,v,w=0)=>base(c,v.map((x,k)=>k%2?x:x-Math.round(clamp((x-126)/62)*10)),w);
   // 前掌即将接地。鞋底先由朝后转成接近竖直，再落到第四版的折趾姿势。
   P('#020202',[160,275,183,261,197,266,202,267,204,280,202,298,198,308,192,314,182,314,181,311,186,303,177,295],2);
   if(n){
    P('#151316',[180,281,197,271,190,298,182,289]);
    P('#8a8056',[199,268,202,268,203,280,201,297,197,307,191,313,184,313,185,311,190,311,195,305,199,296,201,280]);
    P('#efe6ab',[199,268,202,268,202,272,200,272]);
    P('#e9dda2',[184,311,188,311,188,313,184,313]);
   }
   P(n?'#131113':'#030203',[73,268,98,243,123,248,142,251,152,254,187,263,180,299,144,288,132,286,114,280],3);
   if(n){
     P('#3c363b',[128,251,145,253,154,257,185,264,182,268,152,260,146,260]);
     P('#342f33',[86,269,126,280,146,284,177,295,180,288,179,297,145,287,132,284,111,278]);
     P('#040304',[84,268,109,264,144,273,159,280,125,271]);
   }
   P(n?'#161416':'#100e10',[72,268,90,244,103,229,126,202,150,182,176,187,178,205,138,241,113,260,88,268],3.4);
   P(n?'#363235':'#242024',[80,264,104,231,122,213,111,229,98,244]);
   P(n?'#413b3f':'#292528',[80,266,111,255,128,243,163,211,153,225,122,251,109,258]);
   P('#050305',[85,263,127,219,142,213,113,237]);
   P('#030203',[77,267,96,263,120,256,103,265,86,269]);
 }
 function push(P,n){
   // 半蹬时鞋跟向上滚，脚尖仍与基线相切。
   P('#020202',[218,308,233,286,258,293,265,292,268,303,267,320,262,330,255,333,246,333,246,329,247,324,239,319],1.5);
   if(n){
     P('#1a1819',[241,307,257,294,252,314,257,322,246,316]);
     P('#897c50',[262,293,265,293,267,303,266,319,261,329,255,332,247,332,248,330,254,330,260,327,264,318,265,304]);
     P('#e9dda2',[262,293,265,293,265,297,263,297]);
     P('#ede4a5',[247,330,251,330,251,332,247,332]);
   }
   P(n?'#151316':'#030203',[147,262,167,244,195,256,200,260,254,288,241,321,179,290,169,284,157,280],3.2);
   if(n){
    P('#3a3539',[168,248,193,258,200,263,251,289,249,293,201,268,193,264,174,257]);
    P('#322e32',[160,278,182,287,234,312,243,309,240,318,179,287]);
    P('#050405',[158,266,193,282,235,306,190,284]);
    P('#373235',[236,317,250,287,253,289,241,319]);
   }
   P(n?'#161416':'#0f0d0e',[122,203,142,180,189,180,190,201,195,243,196,252,179,273,158,279,150,268,143,242,134,223],3.4);
   P(n?'#393438':'#211e21',[176,182,187,182,192,240,193,251,185,259,185,237]);
   P('#050305',[140,202,158,258,141,234]);
   P('#040304',[148,256,166,264,193,252,176,273,159,278,153,271]);
   if(n)P('#373236',[141,220,155,261,164,265,155,266,148,253]);
 }
 function swing(P,n){
   // 提起摆动脚，鞋尖越过另一侧裤缝。
   const base=P;P=(c,v,w=0)=>base(c,v.map((x,k)=>k%2?x-Math.round(clamp((x-214)/29)*clamp((v[k-1]-120)/71)*10):x-Math.round(clamp((x-160)/58)*6*clamp((v[k+1]-210)/15))),w);
   sole(P,224,268,-12,n);
   P(n?'#131114':'#030203',[93,247,119,222,152,220,165,222,197,222,197,258,157,257,144,255,114,253],3);
   if(n){
     P('#342e32',[104,245,145,251,161,252,193,253,195,244,195,257,155,255,126,253]);
     P('#363135',[140,222,156,222,164,225,195,225,194,229,161,228]);
     P('#050305',[112,239,141,235,174,241,140,239]);
   }
   P(n?'#151315':'#0f0d0f',[90,246,110,224,144,184,162,178,192,183,185,203,146,235,125,244,103,249],3.3);
   P(n?'#3d373c':'#231f21',[96,245,121,239,140,230,182,201,164,218,141,236,120,244]);
   P('#050304',[99,240,124,212,150,196,136,209]);
   P('#050305',[93,246,113,245,131,241,112,248,104,249]);
 }
 for(const near of [true,false]){
   sprite(near?'recoverLeft':'recoverRight',p=>{
     let P=pen(p);(near?reach:recover)(P,false);dress(P);(near?recover:reach)(P,true);
   });
   sprite(near?'pushLeft':'pushRight',p=>{
     let P=pen(p);(near?swing:push)(P,false);dress(P);(near?push:swing)(P,true);
   });
 }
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
// 每 24 格一轮。左右脚相差半轮，6 格蹬伸、2 格收腿、2 格换脚、2 格半蹬。
// 腰部沿起伏曲线连续移动，腿形和鞋形只在落点切图。所有图的腰部注册点为 (157,190)。
const straight=[[166,195],[253,250],[330,303],-79],folded=[[142,205],[76,257],[190,265],-79];
const tuck=[[174,195],[180,237],[211,252],-86],press=[[141,207],[113,258],[192,304],-48];
const retract=[[166,195],[211,247],[262,284],-80],reach=[[142,205],[92,256],[165,281],-73];
const release=[[156,201],[172,258],[241,301],-65],lift=[[160,197],[114,235],[191,231],-90];
const beats=[
 [0,'dashLeft',straight,folded],
 [6,'recoverLeft',retract,reach],
 [8,'toRight',tuck,press],
 [10,'pushRight',lift,release],
 [12,'dashRight',[[162,196],[67,257],[177,270],-86],[[145,202],[243,250],[321,303],-79]],
 [18,'recoverRight',reach,retract],
 [20,'toLeft',press,tuck],
 [22,'pushLeft',release,lift]
];
const dashArc=[[-6,296],[-9,292],[-11,289],[-12,288],[-11,289],[-9,291],[-6,295],[-1,300],[3,305],[6,305],[4,301],[0,301]];
function dashPose(t){
 const f=Math.round(t*24*1e6)/1e6%24;
 const [at,card,front,back]=beats.filter(([frame])=>f>=frame).pop();
 const [drive,y]=dashArc[Math.floor(f)%12];
 return {...gait(at/24,true),drive,y,card,angle:-46,head:28,sway:0,legs:[back,front]};
}
const clips={idle:[90,idle],walk:[28,t=>gait(t,false)],run:[24,dashPose],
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
 run_start:[12,t=>{if(t>=9/12)return dashPose(t/2);let s=blend(gait(.5*t,false),gait(.5*t,true),ease(t));s.sprint=ease(t/.92);if(t<=2/3)plantX(s,1,-39+196/28*12*t+255*t*t-s.drive);return groundPose(s,t<=2/3?1:-1)}],
 run_end:[12,t=>{if(t<3/12)return dashPose(.5+t/2);let s=blend(gait(.5+.5*t,true),gait(.5+.5*t,false),ease(t));s.sprint=1-ease((t-.13)/.87);plantX(s,0,-65+235*t-230*t*t+103*t*t*t-s.drive);return groundPose(s,0)}]};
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
   if(s.card){
     let [h,k,a,angle]=s.legs[i], hip=dash(...h),knee=dash(...k),shoe=dash(...a);
     link(key+'Leg','hips',hip,knee,100);link(key+'Calf',key+'Leg',knee,shoe,100);B(key+'Foot',key+'Calf',shoe,angle);continue;
   }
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
 if(s.card){
   for(let o of slots)sl[o.name]=null;
   paint('waist','hips',s.card);
 }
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
   sheet(beats.map(([at])=>['run',at/24]),4,'large',410,460);
   sheet(beats.map(([at])=>['run',at/24]),4,'poses',305,360);
   sheet([...poses('run_start',13,true),['run',0],...poses('run_end',13,true)],7,'change',190,228);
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
       // 奔跑时切图与骨骼对齐，接触段在同一个时点换鞋形和落点。
       track[key]=list.filter((q,i)=>{
         const j=name==='run'?i:name==='showcase'&&i>=runAt&&i<runEnd?i-runAt:-1;
         // 接触高度来自逐格重心轨迹。髋部连续插值，其余骨骼和整身图同步切换。
         const movingHip=b.name==='hips'&&key==='translate';
         if(movingHip&&j>=0&&i<N){
           q.time=Math.floor(i*1e6/30)/1e6;
           if(j%12===9||j%12===11)q.curve='stepped';
           return true;
         }
         if((name==='run_end'&&i<3)||(name==='run_start'&&i>=9&&i<12)||
            (name==='showcase'&&((i>=runEnd&&i<runEnd+3)||(i>=runAt-3&&i<runAt)))){
           q.time=Math.floor(i*1e6/30)/1e6;q.curve='stepped';return true;
         }
         if(j>=0 && i<N){
           if(!beats.some(([at])=>at===j%24))return false;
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
       if(prev!==a)ar.push({time:(name.startsWith('run')||name==='showcase'&&i>=runAt-3&&i<=runEnd+3)?Math.floor(i*1e6/30)/1e6:+(i/30).toFixed(6),name:a});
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


