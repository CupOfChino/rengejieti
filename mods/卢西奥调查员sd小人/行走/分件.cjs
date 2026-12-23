'use strict';
// 图集的有效分辨率约为游戏内显示的两倍。重建裤缝和手套时沿用这个采样密度。
const fs=require('node:fs'),path=require('node:path');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const K=require('./骨架读取.cjs'),u=K.unit;
const pos=([x,y])=>[(x-113)/u,(447-y)/u];
const RAD=Math.PI/180;
const limbs=[
 {id:'far',hip:[93,230],knee:[97,326],ankle:[99,420],sole:445,toe:33,heel:16,center:106},
 {id:'near',hip:[128,230],knee:[131,329],ankle:[132,420],sole:448,toe:29,heel:22,center:114}
];
function poly(g,color,p,stroke=0){
 const arr=p.split(' ').map(Number);g.beginPath();
 for(let i=0;i<arr.length;i+=2)g.lineTo(arr[i],arr[i+1]);
 g.closePath();g.fillStyle=color;g.fill();
 if(stroke){g.lineWidth=stroke;g.lineJoin='miter';g.strokeStyle='#080508';g.stroke()}
}
function cut(g,s){
 const a=s.split(' ').map(Number);g.beginPath();for(let i=0;i<a.length;i+=2)g.lineTo(a[i],a[i+1]);g.closePath();g.clip();
}
function layer(rig,slot){
 const a=K.render(rig,{}, {width:716,height:904,cx:226,ground:894,scale:u*2,visible:n=>n===slot});
 const img=createCanvas(a.width,a.height);
 img.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(a.data),a.width,a.height),0,0);return img;
}
function glove(g,near){
 // 指节压在剑柄或鞘口上，腕口向袖子方向打开。双手的指尖朝向不同。
 const ink='#080507',dark='#190f10',wine='#342020',lit='#512e2a';
 if(near){
  poly(g,dark,'-16 -7 -11 -13 1 -14 10 -19 19 -6 14 -2 10 7 6 12 -11 10 -16 6',2.7);
  poly(g,wine,'-14 -6 -8 -11 1 -12 9 -16 16 -7 8 0 5 5 -12 3');
  poly(g,lit,'-13 -6 -9 -11 1 -12 -3 -9');
  poly(g,ink,'3 -13 11 -5 9 -5 1 -12');
  poly(g,wine,'-16 -4 -17 5 -13 10 -9 10 -9 -4',1.8);
  for(let i=0;i<3;i++){
   g.save();g.translate(-10+6*i,-2+.4*i);
   poly(g,i===0?wine:dark,'0 0 6 .5 6 9 3 13 0 12',1.65);
   poly(g,lit,'1 1 5 1.5 5 3 1 2');g.restore();
  }
 }else{
  poly(g,dark,'-19 -15 -7 -17 -3 -12 10 -12 16 -8 16 3 11 8 -8 7 -14 -1 -19 -2',2.6);
  poly(g,wine,'-17 -13 -8 -15 -4 -10 8 -11 13 -7 9 0 -10 -2 -15 -5');
  poly(g,lit,'-11 -10 -4 -9 8 -10 11 -8 -7 -7');
  poly(g,ink,'-11 -6 -6 -15 -8 -6 -13 -2');
  for(let i=0;i<4;i++){
   g.save();g.translate(-9+6*i,-5+Math.abs(i-1.5)*1.6);
   poly(g,i===0?dark:wine,'0 0 6 -1 6 8 4 12 .5 11',1.75);
   poly(g,lit,'1 0 5 0 5 2 1 2.5');g.restore();
  }
 }
}
function prepare(){
 const src=K.load(path.resolve(__dirname,'../原画')),d=structuredClone(src.data);
 const rig={...src,data:d,regions:{...src.regions}},skin=d.skins[0].attachments;
 delete d.transform; d.animations={};
 d.skeleton={spine:'3.8.75',fps:30,images:'./images/',audio:'./'};
 const atRest=K.world(d,{}).b;
 const slotMap=Object.fromEntries(d.slots.map(s=>[s.name,s]));
 function bone(name,parent,p){
  const a=atRest[parent]||{x:0,y:0,a:0},[X,Y]=pos(p);
  if(a.a!==0)throw Error('父级旋转 '+name);
  d.bones.push({name,parent,x:X-a.x,y:Y-a.y});
  atRest[name]={x:X,y:Y,a:0};
 }
 // 每个新部件有独立透明边，避免双线性采样串色。
 function part(name,parent,box,draw,local=false){
  const [x,y,w,h]=box,canvas=createCanvas(w*2,h*2),g=canvas.getContext('2d');
  g.scale(2,2);g.translate(-x,-y);draw(g);
  const image=g.getImageData(0,0,w*2,h*2);
  for(let j=0;j<image.data.length;j+=4)for(let c=0;c<3;c++)image.data[j+c]*=image.data[j+3]/255;
  rig.regions[name]={x:0,y:0,w:w*2,h:h*2,image};
  const b=atRest[parent],[X,Y]=local?[(x+w/2)/u,-(y+h/2)/u]:pos([x+w/2,y+h/2]);
  const a={x:X-(local?0:b.x),y:Y-(local?0:b.y),width:w/u,height:h/u};
  skin[name]={[name]:a};slotMap[name]={name,bone:parent,attachment:name};
  return a;
 }
 // 依次沿外圈与内部排点，Spine 以 hull 个顶点识别外缘。
 function mesh(a,box,cols,rows,influences){
  const [x,y,w,h]=box,points=[],triangles=[],vertices=[],uvs=[],edges=[];
  const nx=cols.length-1,ny=rows.length-1,idx=(i,j)=>points.indexOf(j*(nx+1)+i);
  for(let i=0;i<nx;i++)points.push(i);
  for(let j=0;j<ny;j++)points.push(j*(nx+1)+nx);
  for(let i=nx;i>0;i--)points.push(ny*(nx+1)+i);
  for(let j=ny;j>0;j--)points.push(j*(nx+1));
  const hull=points.length;
  for(let j=0;j<hull;j++)edges.push(2*j,2*((j+1)%hull));
  for(let j=1;j<ny;j++)for(let i=1;i<nx;i++)points.push(j*(nx+1)+i);
  for(const i of points){
   const px=cols[i%(nx+1)],py=rows[Math.floor(i/(nx+1))];
   uvs.push((px-x)/w,(py-y)/h);
   const [X,Y]=pos([px,py]),weights=Object.entries(influences(px,py)).filter(([,f])=>f>0);
   vertices.push(weights.length);
   for(const [key,f] of weights){
    const b=atRest[key];vertices.push(d.bones.findIndex(e=>e.name===key),X-b.x,Y-b.y,f);
   }
  }
  for(let i=0;i<nx;i++)for(let j=0;j<ny;j++){
   const l=idx(i,j),r=idx(i+1,j),t=idx(i+1,j+1),b=idx(i,j+1);
   triangles.push(l,r,t,l,t,b);
  }
  delete a.x;delete a.y;Object.assign(a,{type:'mesh',hull,vertices,uvs,edges,triangles});
 }
 const trousers=layer(src,'leg2'),shoes=layer(src,'leg1');
 const draw=(g,img)=>g.drawImage(img,0,0,358,452);
 for(const L of limbs){
  const n=L.id,near=n==='near',thigh=n+'_thigh',shin=n+'_shin',boot=n+'_shoe';
  bone(thigh,'com',L.hip);bone(shin,thigh,L.knee);bone(boot,shin,L.ankle);
  // 膝部的外轮廓和裤线来自原贴图，只补走开以后露出的内侧黑边。
  const legBox=near?[100,203,60,225]:[71,203,50,225];
  const a=part(n+'_leg','root',legBox,g=>{
   if(near){
    poly(g,'#060305','104 220 111 221 118 342 118 423 114 423 110 314 105 256');
    g.save();cut(g,'104 205 161 205 161 427 114 427 114 345 110 278');
    draw(g,trousers);g.restore();
    poly(g,'#090408','104 223 108 239 113 321 117 374 117 421 113 422 111 345 107 277');
   }else{
    poly(g,'#050304','100 216 112 215 116 279 117 332 118 424 101 422');
    g.save();cut(g,'70 201 106 201 112 295 115 355 115 425 70 425');draw(g,trousers);g.restore();
   }
  });
  const [x,y,w,h]=legBox,mid=L.knee[1];
  mesh(a,legBox,[x,x+w/2,x+w],[y,222,232,247,mid-30,mid-17,mid-7,mid,mid+7,mid+17,mid+30,399,418,y+h],(_,y)=>{
   const hip=y<222?1:y<232?1-(y-222)*.062:y<247?(247-y)*.025:0;
   const f=Math.max(0,Math.min(1,.5+(y-mid)/60));
   return {com:hip,[thigh]:1-hip-f,[shin]:f};
  });
  const shoeBox=near?[108,415,51,37]:[62,415,60,37];
  const shoe=part(boot,boot,shoeBox,g=>{
   if(near){
    poly(g,'#0a0605','114 419 149 418 152 438 114 440');
    g.save();cut(g,'117 419 160 419 160 451 110 451 112 435');draw(g,shoes);g.restore();
   }else{
    poly(g,'#080505','83 420 115 417 119 445 80 445');
    poly(g,'#2e2020','91 424 112 422 115 438 103 438');
    poly(g,'#ecdcae','103 440 116 440 116 443 101 443');
    g.save();cut(g,'61 417 115 417 110 446 61 446');draw(g,shoes);g.restore();
   }
  });
  if(near){
   bone('toe',boot,[114,442]);
   mesh(shoe,shoeBox,[108,113,123,134,159],[415,424,434,444,452],(x,y)=>{
    const f=Math.max(0,Math.min(1,(134-x)/21))*Math.max(0,Math.min(1,(y-422)/14));
    return {toe:f,[boot]:1-f};
   });
  }
 }
 part('waist','com',[70,201,93,51],g=>{
  cut(g,'74 202 160 202 160 233 146 237 112 242 79 237');draw(g,trousers)
 });
 for(const n of ['far','near']){
  const near=n==='near',arm=near?'arm1':'arm2',sleeve=layer(src,arm);
  const cuff=near?[157,200]:[62,194];
  bone(n+'_wrist','root',cuff);bone(n+'_hand','root',[113,447]);
  // 手臂原图只有反背的半截袖口。分开白袖、前臂、深色手套做转肘。
  part(n+'_sleeve',arm,near?[134,120,65,101]:[42,120,55,101],g=>{
   if(near)cut(g,'131 117 200 117 200 223 168 217 144 190 136 181');
   else cut(g,'40 120 99 120 99 190 81 197 69 216 43 212');
   draw(g,sleeve);
  });
  part(n+'_skin',n+'_wrist',[-9,-13,46,26],g=>{
   poly(g,'#090508','-7 -11 33 -8 35 8 -7 11');
   poly(g,'#f2dfd4','-5 -8 31 -6 31 6 -5 8');
   poly(g,'#dfc6bc','-5 6 31 4 31 6 -5 8');
  },true);
  part(n+'_glove',n+'_hand',[-24,-23,49,42],g=>glove(g,near),true);
 }
 d.slots=['hair','wep','far_shoe','far_leg','near_shoe','near_leg','waist',
  'far_skin','far_glove','near_skin','near_glove','far_sleeve','near_sleeve',
  'body','head','body_acc','wep2','weapon_acc','acc2','acc1'].map(n=>slotMap[n]);
 for(const k of Object.keys(skin))if(!d.slots.some(s=>s.name===k))delete skin[k];
 return rig;
}
module.exports={prepare,limbs,pos};
