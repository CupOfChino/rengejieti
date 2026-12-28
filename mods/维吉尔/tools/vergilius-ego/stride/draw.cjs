'use strict'
const {createCanvas}=require('@napi-rs/canvas')
const {skin,left,top}=require('./cloth.cjs')
const {state,blood}=require('./stride.cjs')
const anchor=[554,488],width=896,height=512
function fill(g,color,points){
 g.beginPath();g.moveTo(points[0],points[1])
 for(let i=2;i<points.length;i+=2)g.lineTo(points[i],points[i+1])
 g.closePath();g.fillStyle=color;g.fill()
}
function weapon(g,part,s){
 const [x,y]=part.grip
 const swing=s.run?-5+2.4*Math.sin(2*s.phase-1.3):s.wind*(2.6*Math.sin(s.phase-1.1)+1.4*Math.sin(2*s.phase-.7))
 g.save();g.translate(x,y);g.rotate(swing*Math.PI/180);g.drawImage(part.blade,-x,-y);g.restore()
}
function draw(parts,key,i){
 const s=state(key,i),part=s.run?parts.run:parts.idle
 const canvas=createCanvas(width,height),g=canvas.getContext('2d')
 g.translate(...anchor)
 for(const b of s.legs){
  const t=parts.legs[b.id==='far_shoe'?'backShoe':b.tex]
  g.save();g.translate(b.x,b.y*.976);g.rotate(b.a*Math.PI/180)
  g.scale(b.sx*(s.run?1.1:1.06),b.sy*.976);g.drawImage(t.im,-t.x,-t.y);g.restore()
 }
 g.save();g.translate(s.x,s.y);g.rotate(s.angle);g.translate(-s.origin[0],-s.origin[1])
 if(s.run){
   fill(g,'#060506',[318,151,394,133,412,160,382,238,351,251,300,226,300,204])
   fill(g,'#571017',[419,161,443,151,424,201,402,236,380,223,398,178])
   fill(g,'#030203',[271,205,298,200,313,222,282,241])
   fill(g,'#d5d1ce',[272,205,295,200,304,221,284,234])
 }else{
   fill(g,'#0a0709',[199,166,264,162,286,224,276,286,205,297,172,272])
   fill(g,'#641313',[253,191,280,204,293,266,290,298,267,304,250,275])
 }
 g.drawImage(part.body,0,0)
 weapon(g,part,s)
 g.drawImage(skin(part.tail,s,'tail'),left,top)
 if(s.run)g.drawImage(skin(part.front,s,'front'),left,top)
 g.restore()
 blood(g,parts,s)
 return canvas
}
module.exports={anchor,width,height,draw}
