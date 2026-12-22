'use strict';
const fs=require('node:fs'),path=require('node:path'),{PNG}=require('pngjs');
const {createCanvas,ImageData}=require('@napi-rs/canvas');
const {sample,geometry,render}=require('../行走/骨架读取.cjs');
const {rate}=require('./步态.cjs');
function reader(dir,file=path.join(dir,'ValencinaRun.json')){
 const data=JSON.parse(fs.readFileSync(file,'utf8')),run=data.animations.run;
 for(const item of Object.values(run.bones))for(const r of item.rotate||[])r.value=r.angle||0;
 // 把工程中的独立贴图打入内存中的预乘透明度图集，沿用试走的 Spine 网格采样。
 let width=0,height=0;
 const regions={},imgs=[];
 for(const group of Object.values(data.skins[0].attachments))for(const name of Object.keys(group)){
   const png=PNG.sync.read(fs.readFileSync(path.join(dir,'images',name+'.png')));
   regions[name]={x:2,y:height+2,w:png.width,h:png.height};
   width=Math.max(width,png.width+4);height+=png.height+4;imgs.push([png,name]);
 }
 const dst=Buffer.alloc(width*height*4);
 for(const [p,name] of imgs){
   const r=regions[name];
   for(let y=0;y<r.h;y++)for(let x=0;x<r.w;x++){
     const j=((r.y+y)*width+r.x+x)*4,i=(y*r.w+x)*4,a=p.data[i+3];
     dst[j+3]=a;for(let z=0;z<3;z++)dst[j+z]=Math.round(p.data[i+z]*a/255);
   }
 }
 const rig={data,page:{width,height,data:dst},regions};
 function pose(frame){
   const t=frame/rate;
   for(const s of data.slots){
     const track=run.slots[s.name]?.attachment;if(!track)continue;
     s.attachment=track.findLast(k=>(k.time||0)<=t+.00006).name;
   }
   return sample(data,'run',t);
 }
 function draw(frame,z=1,visible){
   const w=496*z,h=444*z,{data:rgba}=render(rig,pose(frame),{width:w,height:h,cx:248*z,ground:416*z,scale:z,visible});
   const card=createCanvas(w,h);
   card.getContext('2d').putImageData(new ImageData(new Uint8ClampedArray(rgba),w,h),0,0);return card;
 }
 return {data,draw,pose,geo:f=>geometry(data,pose(f))};
}
module.exports=reader;
