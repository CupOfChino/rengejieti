'use strict';
// 借行走末端的持刀架势压低重心，再接跑步第 20 格。返回时用同侧脚承重。
const W=require('../行走/步态.cjs'),K=require('../行走/骨架读取.cjs');
const {limbs}=require('../行走/分件.cjs'),u=K.unit,rad=Math.PI/180;
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const lower=[.12,.35,.63,.84,1];
function lean(d,t,alt=0){
 const k=K.sample(d,'walk',alt*W.cycle/2/W.fps);
 function shift(b,x=0,y=0,r=0){
   const j=k[b]??={};
   j.x=(j.x||0)+x/u;j.y=(j.y||0)-y/u;j.r=(j.r||0)+r;
 }
 // 向前屈髋。只有平移继承的肩、头、武器各自跟进。
 shift('com',-21*t,36*t);
 shift('body_1',0,0,16*t);shift('body_2',0,0,32*t);
 shift('body_3',0,0,22*t);shift('body_4',0,0,48*t);
 shift('arm1',0,0,42*t);shift('arm2',0,0,9*t);
 // 背剑绕背带压向身后。穿过垂直方向时略向景深内侧转，剑柄藏在头后，鞘尾不触地。
 const turn=84*t*rad;
 shift('body_7',30*(Math.cos(turn)-1)-72*Math.sin(turn)+33*t*t,72*(1-Math.cos(turn))-30*Math.sin(turn)-3*Math.sin(Math.PI*t)-13*t*t,84*t);
 const foreshorten=Math.sin(Math.PI*t)**2;
 k.body_7.sx=1-.11*foreshorten;k.body_7.sy=1-.11*foreshorten;
 shift('body_7',0,12*foreshorten);
 shift('body_6',0,0,19*t);
 shift('weapon_acc_1',0,0,39*t);
 // 第四节只继承位移，故需单独抬起中段。发梢的抬升从后半拍才开始。
 shift('hair_1',0,0,53*t-8*t*t);shift('hair_2',0,0,4*t);shift('hair_3',0,0,12*t);
 // 两脚着地时辫梢都刚越过高点。远脚接第 20 格，近脚接第 8、9 格后回落。
 shift('hair_4',0,0,72*t-(alt?18:17)*t*t);shift('hair_5',0,0,15*t);
 shift('hair_6',0,0,-10*t-6*t*t);shift('hair_8',0,0,9*t*t);shift('hair_9',0,0,9*t*t);
 for(let i=0;i<2;i++){
   const foot=W.footAt(limbs[i],i,alt/2,'walk');
   foot.roll+=t*(i===alt?8:17);
   W.plant(limbs[i],k,foot,1);
 }
 const {b}=K.world(d,k);
 for(const side of ['far','near']){
   const near=side==='near',arm=b[near?'arm1':'arm2'],weapon=b.body_6;
   function offset(b,x,y,a){
    const c=Math.cos(a*rad),s=Math.sin(a*rad);
    return [b.x+(x*c+y*s)/u,b.y+(x*s-y*c)/u];
   }
   const [ex,ey]=offset(arm,near?4:-23,near?65:60,arm.a);
   const blade=k.body_6.r;
   const [gx,gy]=offset(weapon,near?-3:-60,near?-4:-32,blade);
   const tilt=blade-(near?28:24);
   const [wx,wy]=offset({x:gx,y:gy},near?12:-14,near?-12:-10,tilt);
   const bind=d.bones.find(q=>q.name===side+'_wrist');
   const hand=d.bones.find(q=>q.name===side+'_hand');
   k[side+'_wrist']={x:ex-bind.x,y:ey-bind.y,r:Math.atan2(wy-ey,wx-ex)/rad-bind.rotation,sx:Math.max(.24,Math.hypot(wx-ex,wy-ey)*u/30)};
   k[side+'_hand']={x:gx-hand.x,y:gy-hand.y,r:tilt-hand.rotation};
 }
 return k;
}
function transition(){
 const rig=W.build();
 return function draw(name,i,z=1,alt=0){
  const {data}=rig;
  const pose=name==='lean'?lean(data,i,alt):K.sample(data,name,i/W.fps);
  const w=560*z,h=516*z;
  const img=K.render(rig,pose,{width:w,height:h,cx:244*z,ground:484*z,scale:u*z});
  for(let x=0;x<w;x++)if(img.data[4*x+3]||img.data[4*((h-1)*w+x)+3])throw Error('上下裁切 '+name+' '+i);
  for(let y=0;y<h;y++)if(img.data[4*y*w+3]||img.data[4*((y+1)*w-1)+3])throw Error('左右裁切 '+name+' '+i);
  const c=createCanvas(w,h);
  c.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(img.data),w,h),0,0);
  return c;
 }
}
module.exports={transition,lower,lean};
