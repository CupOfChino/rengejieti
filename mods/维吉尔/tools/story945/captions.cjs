'use strict'
// 在运镜完成后绘制，台词固定在画面底部。坐标随输出尺寸缩放。
const {GlobalFonts}=require('@napi-rs/canvas')
const path=require('node:path')
const face=GlobalFonts.registerFromPath(path.join(process.env.WINDIR||'C:/Windows','Fonts/msyhbd.ttc'),'Story945')
function subtitle(g,line,color='#fffaf0',glow='#ffedc8'){
 const {width:w,height:h}=g.canvas
 g.save()
 g.setTransform(w/800,0,0,h/480,0,0)
 g.font='bold 18px '+(face?'Story945':'"Microsoft YaHei"')
 g.textAlign='center';g.textBaseline='middle';g.lineJoin='round'
 const len=Math.min(790,g.measureText(line).width+148),bg=g.createLinearGradient(400-len/2,0,400+len/2,0)
 for(const [k,v] of [[0,0],[.16,.69],[.84,.69],[1,0]])bg.addColorStop(k,'rgba(6,3,9,'+v+')')
 g.fillStyle=bg;g.fillRect(400-len/2,419,len,38)
 g.strokeStyle='#0d0910';g.lineWidth=3.4;g.strokeText(line,400,438,736)
 g.fillStyle=color;g.shadowColor=glow;g.shadowBlur=5;g.fillText(line,400,438,736)
 g.restore()
}
module.exports={subtitle}
