'use strict'
// node tools/vergilius-ego/stride/build.cjs temp/绽放动作
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {createCanvas}=require('@napi-rs/canvas')
const {tile,core}=require('../idle.cjs')
const {layers}=require('./layers.cjs')
const {clips}=require('./stride.cjs')
const {draw,anchor}=require('./draw.cjs')
function crop(c){
 const w=c.width,h=c.height,d=c.getContext('2d').getImageData(0,0,w,h).data
 let l=w,t=h,r=0,b=0
 for(let y=0;y<h;y++)for(let x=0;x<w;x++)if(d[(y*w+x)*4+3]){
  if(x<l)l=x;if(x>r)r=x;if(y<t)t=y;if(y>b)b=y
 }
 assert(l>=2&&t>=2&&r<w-2&&b<h-2&&l<r&&t<b,'动作越界 '+[l,t,r,b])
 l-=2;t-=2;r+=3;b=Math.max(b,anchor[1])+3
 const im=createCanvas(r-l,b-t)
 im.getContext('2d').drawImage(c,-l,-t)
 return {png:im.toBuffer('image/png'),x:anchor[0]-l,y:anchor[1]-t}
}
async function build(out){
 assert(!fs.existsSync(out),'请指定新的暂存目录')
 const parts=await layers()
 fs.mkdirSync(out);fs.mkdirSync(path.join(out,'frames'))
 const index={version:1,facing:'right',origin:'top-left',axisY:'down',pixelsPerUnit:550,
   idle:{file:'../idle/ego-mantle.png',fps:21,loop:true,breathSeconds:2.8,breathScaleY:.019,inhaleFraction:.42,
    torso:{rect:core,x:248,y:455},mantle:{size:352,x:280,y:311,rects:Array.from({length:82},(_,i)=>[...tile(i),192,192])}},
   clips:{}}
 const lines=[]
 for(const [key,spec] of Object.entries(clips)){
  const row=[key,spec.loop?1:0],frames=[]
  for(let i=0;i<spec.count;i++){
   let frame
   try{frame=crop(draw(parts,key,i))}catch(err){console.error(key,i);throw err}
   const {png,x,y}=frame,id=key+'_'+String(i).padStart(2,'0'),file='frames/'+id+'.png'
   fs.writeFileSync(path.join(out,file),png)
   frames.push({file,x,y})
   row.push([id,x,y,120/spec.fps].join(','))
  }
  lines.push(row.join('|'))
  index.clips[key]={fps:spec.fps,loop:spec.loop,speed:spec.speed,frames}
 }
 fs.writeFileSync(path.join(out,'animation.bytes'),lines.join('\n')+'\n')
 fs.writeFileSync(path.join(out,'index.json'),JSON.stringify(index,null,2)+'\n')
 console.log('绽放移动',lines.length,'段，共',fs.readdirSync(path.join(out,'frames')).length,'张透明帧')
}
if(require.main===module)build(path.resolve(process.argv[2])).catch(e=>{console.error(e);process.exitCode=1})
module.exports={build}
