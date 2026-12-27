'use strict'
// 坐标均以模组常态 PNG 左上角计，穿插区保留约一个笔画的搭接。
const path=require('node:path'),{createCanvas,loadImage}=require('@napi-rs/canvas')
const root=path.resolve(__dirname,'../..')
const art=path.join(root,'Project_Depersonal/Assets/Resources/Texture/Charator/vg945_guide')
const fx=path.join(root,'resource/vfx/vergilius')
function shape(g,p,fill,line=0){
 g.beginPath()
 for(let i=0;i<p.length;i+=2)if(i)g.lineTo(p[i],p[i+1]);else g.moveTo(p[i],p[i+1])
 g.closePath()
 if(fill){g.fillStyle=fill;g.fill()}
 if(line){g.lineJoin='miter';g.miterLimit=2;g.lineWidth=line;g.strokeStyle='#030304';g.stroke()}
}
async function parts(){
 const idle=await loadImage(path.join(art,'vg945_idle.png')),run=await loadImage(path.join(art,'vg945_run.png'))
 const atlas=await loadImage(path.join(__dirname,'parts.png'))
 const down=await loadImage(path.join(fx,'poses','recoil.png'))
 const pieces={}
 function part(id,w,h,x,y,draw){
   const im=createCanvas(w,h),g=im.getContext('2d')
   pieces[id]={im,x,y,w,h}
   g.translate(x,y);draw(g)
 }
 function trace(g,im,x,y,contour){
   g.save();g.translate(-x,-y);shape(g,contour);g.clip()
   g.drawImage(im,0,0);g.restore()
 }
 // 手留在口袋里。外侧大衣、口袋和手套同骨，腰带下留深色遮挡。
 part('coat',160,270,94,253,g=>{
  trace(g,idle,94,253,[0,0,158,0,158,133,134,143,136,181,139,227,139,255,123,260,103,260,101,237,85,240,87,255,63,245,47,256,0,248])
 })
 part('arm',48,176,22,15,g=>{
  shape(g,[0,123,12,117,21,131,15,144,6,142,-1,137],'#a69d93',3)
  shape(g,[2,127,12,131,13,135,1,130,1,133,10,138,5,138,0,135],'#dedbd5')
  shape(g,[-7,-14,19,-14,23,131,21,147,13,152,9,151,3,140,0,125,-8,112]);g.clip()
  g.translate(23,-12);g.rotate(Math.PI/2)
  g.drawImage(atlas,233,220,236,54,0,0,165,38)
 })
 part('knife',216,265,33,29,g=>{
  g.rotate(100.7*Math.PI/180)
  g.drawImage(atlas,0,0,233,274,-39*.642,-233*.642,233*.642,274*.642)
 })
 part('sprint',233,241,51,233,g=>{
  trace(g,run,177,233,[126,0,353,0,353,210,245,228,234,232,207,221,180,213,162,212,138,216,139,204,127,204,129,130,126,111])
 })
 part('hem',70,108,43,28,g=>{
  trace(g,run,134,128,[92,104,114,104,129,116,129,194,100,202,92,202])
  shape(g,[-9,-15,5,-5,4,60,-10,63],'#080808')
 })
 part('kneel',282,315,152,239,g=>{
   trace(g,down,152,239,[0,0,282,0,282,265,220,265,214,304,172,295,175,255,91,242,0,215])
 })
 // 腰口、裤褶和裤脚沿待机图的黑线、窄反光和深褐色块走，关节内侧允许收折。
 const ink='#040404',slack='#212021',dim='#161515',rim='#37342f'
 part('waist',100,82,50,32,g=>{
   shape(g,[-38,-15,24,-22,38,-4,33,21,9,33,-17,30,-37,6],slack,4)
   shape(g,[3,-14,12,-18,5,12,27,9,23,21,0,24],ink)
 })
 for(const side of ['far','near']){
  const near=side==='near'
  const face=near?slack:'#201f1f'
  part(side+'_upper',64,153,32,31,g=>{
   shape(g,[-21,-12,-7,-18,17,-14,22,1,20,58,18,99,13,113,-10,115,-19,104,-21,40],face,4)
   shape(g,[-19,-10,-14,-12,-15,59,-18,94,-19,61],rim)
   shape(g,[13,14,21,2,18,99,10,106],dim)
   if(near)shape(g,[14,-4,18,1,14,93,9,101],'#090908')
   else shape(g,[-21,8,12,21,-13,22,2,36,-21,27],ink)
  })
  part(side+'_lower',66,133,33,26,g=>{
   shape(g,[-17,-7,-9,-15,17,-10,20,2,19,45,22,92,21,99,-22,99,-20,18,-21,4],face,4)
   shape(g,[-18,5,-14,-3,-14,81,-11,88,-19,88],rim)
   shape(g,[14,5,19,6,18,87,11,87],dim)
   shape(g,[-18,84,-4,89,16,84,20,91,-19,91],'#33322d')
   shape(g,[-22,94,22,94,20,99,-22,99],ink)
   if(near)shape(g,[-2,-1,2,1,-3,93,-6,94],ink)
   else shape(g,[-17,0,-15,8,-13,67,-17,83],'#181719')
  })
  part(side+'_fold',52,56,26,24,g=>{
    shape(g,[-17,-11,17,-7,18,1,10,12,-10,13,-18,4],face)
    shape(g,near?[-4,-9,16,-5,-3,19]:[1,-8,17,-6,14,16],ink)
    shape(g,[-18,-2,-7,-6,-17,4],rim)
  })
 }
 part('shoe',75,46,27,16,g=>{
   shape(g,[-18,-13,16,-13,20,2,24,6,34,12,40,14,41,26,4,26,0,22,-5,26,-18,26],dim,3.6)
   shape(g,[-16,8,19,7,0,10,-16,12],ink)
   shape(g,[13,0,19,3,23,8,37,15,32,16,19,10],'#373632')
   shape(g,[-18,21,40,21,41,26,3,26,-1,22,-4,26,-18,26],ink)
 })
 part('shoe_front',56,44,29,16,g=>{
   trace(g,idle,50,447,[31,445,71,445,73,476,22,476])
   shape(g,[-15,-13,17,-13,18,0,-15,0],dim)
 })
 return pieces
}
module.exports={parts,root,art,fx}
