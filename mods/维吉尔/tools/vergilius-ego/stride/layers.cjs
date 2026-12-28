'use strict'
// 只取维吉尔模组中的绽放原帧。头、肩甲、手和血刃固定在各自的骨点上。
// 飘带和披风分层取色，不把原帧残留的腿、刀尖或原地血点一起拉长。
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const path=require('node:path')
const {parts,fx}=require('../../investigator/parts.cjs')
const {tips:idleTips}=require('../idle.cjs')
function within(x,y,p){
 let inside=false
 for(let i=0,j=p.length-2;i<p.length;j=i,i+=2){
   const u=p[i],v=p[i+1],a=p[j],b=p[j+1]
   if((v>y)!==(b>y)&&x<(a-u)*(y-v)/(b-v)+u)inside=!inside
 }
 return inside
}
const sword=[290,292,310,262,527,267,527,367,348,354,306,330,292,311]
const cleaver=[290,231,299,219,327,226,342,253,361,263,374,294,386,309,413,346,
  451,413,430,414,345,330,316,285,290,264,288,245]
const vest=[300,60,528,0,529,140,449,165,401,198,378,232,314,222,298,210,273,195,290,139]
function cut(still,x,y,r,g,b){
 const red=r>g*1.7+11&&r>b*1.1
 if(still){
   if(x>=290&&y>263&&within(x,y,sword))return 'blade'
   if(x>=274&&x<=299&&y>265&&y<316&&!red)return 'body'
   if(y<=177||x>266&&y<=192)return 'body'
   if(red&&x<303&&y<455)return 'tail'
   return ''
 }
 if(x>=288&&y>=219&&within(x,y,cleaver)&&(red||y<248&&x<324))return 'blade'
 if(x>=264&&x<=306&&y>=194&&y<241&&!red)return 'body'
 if(x>365&&y>138&&red&&x>407-(Math.min(y,210)-138)*.37)return 'front'
 if(red&&x<=402&&y>=68&&x<Math.min(383,326+(222-y)*.66)){
   if(y>272&&x>y-60)return ''
   return 'tail'
 }
 if(x>290&&y<142||within(x,y,vest))return 'body'
 return ''
}
function slice(img,still){
 const {width:w,height:h}=img,s=createCanvas(w,h),ctx=s.getContext('2d')
 ctx.drawImage(img,0,0)
 const image=ctx.getImageData(0,0,w,h),d=image.data,buffer=new Uint32Array(d.buffer,d.byteOffset,w*h)
 const maps={},layers={}
 for(const id of ['body','blade','tail','front'])maps[id]=new Uint32Array(w*h)
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){
   const i=y*w+x
   if(!d[4*i+3])continue
   const key=cut(still,x,y,d[i*4],d[i*4+1],d[i*4+2])
   if(key)maps[key][i]=buffer[i]
 }
 // 原跑姿后蹬的黑裤腿遮住了里侧的红布。把同一折面的颜色延伸到断口，
 // 让提腿时下缘仍能完整连到腕后，再和原有衣摆一起进入网格。
 if(!still){
   const fold=[182,293,249,250,285,236,280,255,241,284,257,280,185,313,171,317,202,296,184,302]
   for(let y=236;y<318;y++)for(let x=171;x<=285;x++){
     if(!within(x,y,fold)||maps.tail[y*w+x])continue
     maps.tail[y*w+x]=maps.tail[252*w+222]
   }
 }
 for(const key of ['body','blade']){
   const tile=createCanvas(w,h),g=tile.getContext('2d')
   buffer.set(maps[key]);g.putImageData(image,0,0);layers[key]=tile
 }
 for(const key of ['tail','front'])layers[key]={data:maps[key],w,h}
 layers.origin=still?[220,246]:[345,234]
 layers.grip=still?[286,300]:[287,222]
 layers.tips=still?[idleTips[0],[72,416],[96,376],[177,389],[213,390],[239,432],[287,395]]:
   [[23,230],[64,337],[88,287],[105,380],[152,304],[190,369],[443,298],[400,298]]
 // 在真实布片内寻找最接近的像素，血珠在脱落前必须连着布面。
 layers.tips=layers.tips.map(([u,v],i)=>{
   const layer=!still&&i>=6?'front':'tail'
   let nearest,dist=Infinity
   for(let y=v-16;y<=v+16;y++)for(let x=u-16;x<=u+16;x++){
     if(x<0||y<0||x>=w||y>=h||!maps[layer][y*w+x])continue
     const d=(x-u)**2+(v-y)**2
     if(d<dist){dist=d;nearest=[x,y,layer]}
   }
   if(!nearest)throw Error('找不到衣摆 '+u+','+v)
   return nearest
 })
 return layers
}
async function layers(){
 const legs=await parts()
 // 原图的远腿为纯黑剪影，近腿保留常态的深色西裤和高光。
 for(const id of ['far_upper','far_lower','far_fold','shoe']){
  const source=legs[id],im=createCanvas(source.w,source.h),g=im.getContext('2d')
  g.drawImage(source.im,0,0);g.globalCompositeOperation='source-in';g.fillStyle='#030203';g.fillRect(0,0,im.width,im.height)
  legs[id==='shoe'?'backShoe':id]={...source,im}
 }
 const result={legs}
 for(const k of ['idle','run'])result[k]=slice(await loadImage(path.join(fx,'poses','ego-'+k+'.png')),k==='idle')
 return result
}
module.exports={layers}
