// 拼点悬停面板。左上角起横向编号，每格 256 像素，纸面坐标向下为正。
// 可传新路径做临时预览。默认写入资源目录，拒绝覆盖旧文件。
'use strict'
const fs=require('node:fs')
const path=require('node:path')
const {createCanvas,Path2D}=require('../temp/node_modules/@napi-rs/canvas')
const dst=process.argv[2]||path.join(__dirname,'../resource/vfx/vergilius/field/forecast.png')
if(fs.existsSync(dst))throw Error('请使用尚不存在的输出文件')
const size=256,atlas=createCanvas(1024,1024),out=atlas.getContext('2d')
const tile=createCanvas(512,512),g=tile.getContext('2d')
const tau=Math.PI*2
function cell(i,draw){
  g.clearRect(0,0,512,512)
  g.save()
  g.scale(2,2)
  g.lineJoin='miter'
  g.miterLimit=3
  draw()
  g.restore()
  out.drawImage(tile,i%4*size,Math.floor(i/4)*size,size,size)
}
function gradient(brush,stops){
  for(const [at,c] of stops)brush.addColorStop(at,c)
  return brush
}
function linear(x,y,u,v,stops){return gradient(g.createLinearGradient(x,y,u,v),stops)}
function pathOf(points){
  if(typeof points==='string')return new Path2D(points)
  if(!Array.isArray(points))return points
  const p=new Path2D()
  p.moveTo(points[0],points[1])
  for(let k=2;k<points.length;k+=2)p.lineTo(points[k],points[k+1])
  p.closePath()
  return p
}
function fill(points,color,ink,width){
  const p=pathOf(points)
  g.fillStyle=color;g.fill(p)
  if(width)stroke(p,ink,width)
}
function stroke(points,color,width){
  g.lineWidth=width;g.strokeStyle=color;g.stroke(pathOf(points))
}
function mirror(paint){
  g.save();paint();g.translate(256,0);g.scale(-1,1);paint();g.restore()
}
function radial(cx,cy,r,stops){
  g.fillStyle=gradient(g.createRadialGradient(cx,cy,0,cx,cy,r),stops)
  g.fillRect(cx-r,cy-r,2*r,2*r)
}
function polygon(n,r,phase=-Math.PI/2,inner=r){
  const points=[]
  for(let i=0;i<n;i++){
    const a=tau*i/n+phase,d=i%2?inner:r
    points.push(128+d*Math.cos(a),128+d*Math.sin(a))
  }
  return points
}
const paper='#fff',ink='#080808'
function badge(level){
  // 技能图置于下方，同心 166×166。四角留有暗衬，防止方形图标露出边框。
  const rim=[79,29,177,29,227,81,227,175,177,227,79,227,29,175,29,81]
  const cut=[88,48,168,48,208,91,208,165,168,208,88,208,48,165,48,91]
  const metal=linear(0,27,0,232,[[0,paper],[.18,'#acacac'],[.43,'#eee'],[.59,'#777'],[.86,paper],[1,'#aaa']])
  const deep=linear(0,30,0,228,[[0,'#666'],[.32,'#202020'],[.63,ink],[1,'#676767']])
  fill([41,41,215,41,215,215,41,215],ink)
  fill(rim,deep,ink,12)
  stroke(rim,metal,5)
  stroke([84,38,172,38,218,86,218,170,172,218,84,218,38,170,38,86],ink,8)
  stroke([84,38,172,38,218,86,218,170,172,218,84,218,38,170,38,86],metal,3)
  mirror(()=>{
    fill([26,103,26,80,83,23,104,28,80,33,35,82],metal,ink,3)
    fill([26,153,26,176,75,228,94,229,79,222,34,174],metal,ink,3)
    fill([29,110,38,128,29,146,21,128],ink,metal,3)
    fill([29,118,33,128,29,138,25,128],paper)
    fill([39,39,63,43,44,63],metal,ink,3)
    fill([39,217,63,213,44,193],metal,ink,3)
    if(level>=1){
      // 两枚斜向短焰，外侧深色缺口让低分辨率下仍能分辨等级。
      fill('M 72 40 Q 65 25 43 19 L 51 38 L 29 31 L 40 55 L 20 49 Q 22 71 36 81 L 43 70 Q 25 76 72 40 Z',ink,ink,7)
      fill('M 72 40 Q 65 25 43 19 L 51 38 L 29 31 L 40 55 L 20 49 Q 22 71 36 81 L 43 70 Q 25 76 72 40 Z',metal)
      fill([39,40,62,44,39,66,45,54],ink)
      fill([27,152,14,137,16,176,45,201,37,182],metal,ink,4)
      fill([19,152,29,179,20,172],ink)
    }
    if(level===2){
      // 火冠从上沿向外翻，留出中间图案和底端战徽。
      const crest='M 132 35 L 111 43 C 87 44 87 19 66 10 L 95 18 L 91 5 Q 111 9 123 25 L 128 7 Z'
      fill(crest,paper,ink,4)
      fill('M 120 38 Q 108 22 84 18 Q 108 28 102 37 Z',ink)
      const plume='M 36 111 C 4 100 13 72 4 61 Q 16 65 23 78 C 16 43 38 28 22 11 Q 51 21 55 49 Q 58 38 73 33 C 49 71 24 63 36 111 Z'
      fill(plume,paper,ink,5)
      fill('M 28 93 Q 19 78 34 56 Q 42 41 33 27 Q 54 47 36 67 L 44 65 Q 31 75 28 93 Z',ink)
      fill('M 22 163 L 6 132 L 16 137 L 10 101 Q 27 110 27 128 Z',paper,ink,4)
      fill('M 76 221 L 44 217 L 50 211 Q 20 209 10 185 L 29 192 L 18 171 Q 34 183 45 184 Z',metal,ink,4)
      fill([27,194,54,204,63,216],ink)
    }
  })
  // 透明孔及内圈，实际透出的范围不随等级改变。
  stroke(cut,ink,13);stroke(cut,metal,8)
  g.save();g.globalCompositeOperation='destination-out';fill(cut,paper);g.restore()
  fill([87,218,116,217,128,222,140,217,169,218,143,233,128,251,113,233],ink,ink,5)
  fill([87,218,114,221,128,234,142,221,169,218,143,230,128,247,113,230],paper)
  fill([115,219,128,210,141,219,128,234],metal,ink,4)
  fill([121,219,128,215,135,219,128,227],ink)
}
for(let i=0;i<3;i++)cell(i,()=>badge(i))

// 采用固定角度与长度，重复导出不依赖随机种子。
cell(3,()=>{
  radial(128,128,125,[[0,'#fffbc0'],[.25,'#ff9700ed'],[.52,'#ff5e0066'],[1,'#ff390000']])
  for(const [angle,r,w] of [[-168,122,12],[-143,144,23],[-132,94,6],[-113,65,11],[-80,120,16],[-54,91,15],[-30,140,23],[-16,113,11],[8,106,5],[28,136,19],[45,118,9],[70,81,11],[95,109,13],[113,69,6],[136,154,22],[159,96,9],[177,121,7]]){
    g.save();g.translate(128,128);g.rotate(angle*Math.PI/180)
    fill([0,-w, r,0, r*.56,w*.16, r*.73,w*.32, 0,w],
      linear(0,0,r,0,[[0,'#fff177'],[.53,'#ffa108'],[1,'#ff3c0088']]))
    fill([0,-w*.35, r*.82,0, 0,w*.25],'#ffef88')
    fill([r*.69,-w*.32,r*.98,-w*.67,r*.81,-w*.33],'#ffac22')
    g.restore()
  }
  fill([57,42,111,94,103,73,131,105,168,19,150,98,183,81,160,111,252,121,164,139,192,160,164,155,208,215,138,166,109,237,117,163,62,190,97,149,25,147,89,130,10,115,97,112],'#ffe548')
  radial(128,128,65,[[0,paper],[.36,'#fffadc'],[1,'#ffe05200']])
  fill([55,66,125,110,151,70,139,115,227,86,158,127,220,146,147,142,171,183,132,152,119,198,117,153,56,180,100,135,15,127,106,117],paper)
})

// 4～6 与 11 保留给独立原图。贴图由 ForecastView 直接加载。
// 先按游戏中的目标尺寸画，再归一到单元格，避免拉伸后斜纹变形。
cell(7,()=>{
  g.scale(size/236,size/43)
  const body=[15,1,235,1,235,42,1,42]
  fill(body,linear(0,0,0,43,[[0,paper],[.15,'#ddd'],[.76,'#aaa'],[1,'#666']]),ink,1)
  for(let i=0;i<6;i++){
    const x=15+i*6
    fill([x,1,x+4,1,x-10,42,x-14,42],'rgba(0,0,0,'+(1-i*.14)+')')
  }
  stroke('M 17 2 L 235 2',paper,1)
  stroke('M 4 40 L 235 40',ink,1.2)
})
cell(8,()=>{
  g.scale(size/300,size/36)
  const body=[1,1,291,1,271,35,1,35]
  fill(body,linear(0,0,286,0,[[0,'#888'],[.27,'#aaa'],[.86,paper],[1,'#bbb']]),ink,1.5)
  stroke('M 1 2 L 289 2 L 270 34 L 1 34',paper,1)
  fill([295,1,300,1,280,35,275,35],paper)
  fill([268,1,274,1,254,35,248,35],'#777')
  fill([279,1,281,1,261,35,259,35],ink)
})
cell(9,()=>{
  g.fillStyle=linear(0,0,0,size,[[0,'#000000ed'],[.3,'#000000db'],[.64,'#0000009a'],[.9,'#00000026'],[1,'#00000000']])
  g.fillRect(0,0,size,size)
})
cell(10,()=>fill(polygon(6,116),'#090807'))
fs.writeFileSync(dst,atlas.toBuffer('image/png'),{flag:'wx'})
