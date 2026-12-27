'use strict'
const fs=require('node:fs'),path=require('node:path')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const {parts,art}=require('./parts.cjs')
const {pose,bones,rad}=require('./motion.cjs')
const x=238,y=500
async function renderer(){
 const textures=await parts(),idle=await loadImage(path.join(art,'vg945_idle.png'))
 function draw(name,i=0,scale=1){
   const c=createCanvas(530*scale,514*scale),g=c.getContext('2d')
   g.scale(scale,scale);g.translate(x,y)
   if(name==='idle')g.drawImage(idle,-94,-474)
   else for(const b of bones(pose(name,i))){
     const tex=textures[b.tex]
     g.save();g.translate(b.x,b.y);g.rotate(b.a*rad);g.scale(b.sx,b.sy)
     g.drawImage(tex.im,-tex.x,-tex.y);g.restore()
   }
   return c
 }
 return {textures,draw}
}
async function board(output){
 const {draw}=await renderer()
 const c=createCanvas(1460,1200),g=c.getContext('2d')
 g.fillStyle='#d6c9c0';g.fillRect(0,0,c.width,c.height)
 const rows=[['idle',0],['stand',0],...([0,4,9,15,18,26,31].map(i=>['walk',i])),
  ['dodge',3],...([0,2,4,7,9,11,13,16,19,22].map(i=>['run',i]))]
 rows.forEach(([n,i],k)=>{
  const X=k%5*292,Y=Math.floor(k/5)*300
  g.fillStyle='#917b71';g.fillRect(X,Y+268,292,1)
  g.drawImage(draw(n,i),X+3,Y-2,286,277)
  g.fillStyle='#3c2a21';g.font='13px Arial';g.fillText(n+' / '+i,X+117,Y+288)
 })
 fs.writeFileSync(output,c.toBuffer('image/png'))
}
if(require.main===module)board(process.argv[2]).catch(e=>{console.error(e);process.exitCode=1})
module.exports={x,y,renderer}
