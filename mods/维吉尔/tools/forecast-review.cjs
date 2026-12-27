// 使用 C# 的绘制列表。界面尺寸 1920 × 1080，PNG 仅截取悬停层的顶部区域。
'use strict'
const fs=require('node:fs'),path=require('node:path')
const {createCanvas,loadImage}=require('../temp/node_modules/@napi-rs/canvas')
const mod=path.resolve(__dirname,'..'),src=path.join(mod,'resource/vfx/vergilius/field/')
const [source,target,page]=process.argv.slice(2)
if(!target||fs.existsSync(target)||page&&fs.existsSync(page))throw Error('请使用新的输出文件')
const rows=JSON.parse(fs.readFileSync(source,'utf8')),colors=new Map(),originals={}
const statuses={},urls={},warnings={}
async function loadStatuses(){
 const custom={103:'里恩/resource/状态图标/通用状态/流血.png',
  104:'boss战 瓦伦希娜/Project_Depersonal/Assets/Resources/Texture/BuffIcon/valenna_burn_icon.png'}
 const ids=new Set(rows.flatMap(row=>[...row.Parts,...row.Left.flat(),...row.Right.flat(),...row.LeftTerms.flat(),...row.RightTerms.flat()])
  .filter(p=>p.Kind===-6).map(p=>p.Value))
 for(const id of ids){
  const root=path.join(mod,'..',+id>=97264000?'巴士战斗框架':'维吉尔','Project_Depersonal/Assets/Resources')
  let file
  if(custom[id])file=path.join(mod,'..',custom[id])
  else{
   const buff=JSON.parse(fs.readFileSync(path.join(root,'Config/Game/Buff/'+id+'.txt'),'utf8'))
   const key=buff.Data.value.IconPathReference.Key
   const assets=key.startsWith('bus97264_')?path.join(mod,'../巴士战斗框架/Project_Depersonal/Assets/Resources'):root
   file=path.join(assets,'Texture/BuffIcon/'+key+'.png')
  }
  const bytes=fs.readFileSync(file)
  statuses[id]=await loadImage(bytes)
  urls[id]='data:image/png;base64,'+bytes.toString('base64')
 }
}
function drawStatus(ctx,icon,x,y,size){
 if(!icon||!icon.width||!icon.height)return
 const scale=size/Math.max(icon.width,icon.height),w=icon.width*scale,h=icon.height*scale
 ctx.drawImage(icon,x-w/2,y-h/2,w,h)
}
const hex=n=>'#'+n.toString(16).padStart(6,'0')
function tile(atlas,k,clr){
 const key=k+':'+clr
 if(colors.has(key))return colors.get(key)
 const c=createCanvas(256,256),ctx=c.getContext('2d')
 ctx.drawImage(atlas,k%4*256,Math.floor(k/4)*256,256,256,0,0,256,256)
 if(clr!==0xffffff){
   const pix=ctx.getImageData(0,0,256,256),d=pix.data
   for(let i=0;i<d.length;i+=4){
    d[i]*=(clr>>16)/255;d[i+1]*=(clr>>8&255)/255;d[i+2]*=(clr&255)/255
   }
   ctx.putImageData(pix,0,0)
 }
 colors.set(key,c)
 return c
}
async function skill(id){
 if(id===0)return null
 const name=id<887450?'move_'+(id-887400):'ke_'+(id-887450)
 return loadImage(path.join(mod,'Project_Depersonal/Assets/Resources/Texture/SkillIcon/vg945_'+name+'.png'))
}
async function panel(atlas,row){
 const c=createCanvas(1920,480),g=c.getContext('2d')
 const left=await skill(row.Ally),right=await skill(row.Enemy)
 g.imageSmoothingEnabled=true;g.imageSmoothingQuality='high'
 for(const {Kind:k,X,Y,W,H,Rgb,Angle,Alpha,Font,Value,Warning} of row.Parts){
   g.save();g.translate(X+960,Y);g.rotate(Angle*Math.PI/180)
   if(W<0)g.scale(-1,1)
   const w=Math.abs(W)
   g.globalAlpha=Alpha/255;g.fillStyle=hex(Rgb)
   if(k===-1||k===-5){
    g.textAlign=k===-5?'left':'center';g.textBaseline='middle'
    let n=Font
    do{g.font='bold '+n--+'px "Microsoft YaHei","Microsoft YaHei UI",sans-serif'}while(n>=12&&g.measureText(Value).width>w)
    g.shadowColor='black';g.shadowOffsetY=1.5;g.shadowOffsetX=1.5;g.fillText(Value,k===-5?-w/2:0,0)
    if(Warning)g.drawImage(warnings[Warning],w/2-22,-9,18,18)
   }else if(k===-2)g.fillRect(-w/2,-H/2,w,H)
   else if(k===-6)drawStatus(g,statuses[Value],0,0,w)
   else if(k===-3&&left===null){g.font='bold 35px "Microsoft YaHei"';g.textAlign='center';g.textBaseline='middle';g.fillText('斗殴',0,0)}
   else g.drawImage(k===-3?left:k===-4?right:originals[k]||tile(atlas,k,Rgb),-w/2,-H/2,w,H)
   g.restore()
 }
 return c
}
function drawPages(ctx,row,n,icons){
 ctx.clearRect(0,0,1920,480)
 for(const pages of [row.Left,row.Right,row.LeftTerms,row.RightTerms]){
  if(!pages.length)continue
  for(const p of pages[n%pages.length]){
   const x=960+p.X,y=p.Y,w=p.W
   if(p.Kind===-6){ctx.globalAlpha=p.Alpha/255;drawStatus(ctx,icons[p.Value],x,y,w);ctx.globalAlpha=1;continue}
   ctx.fillStyle='#'+p.Rgb.toString(16).padStart(6,'0')
   if(p.Kind===-2){ctx.fillRect(x-w/2,y-p.H/2,w,p.H);continue}
   ctx.font='bold '+p.Font+'px "Microsoft YaHei","Microsoft YaHei UI",sans-serif'
   ctx.textBaseline='middle';ctx.textAlign=p.Kind===-5?'left':'center'
   ctx.fillText(p.Value,p.Kind===-5?x-w/2:x,y,w)
  }
 }
}
function controls(data,urls){
 const images=[...document.images],ctx=document.querySelector('canvas').getContext('2d')
 const icons={}
 let timer,active=-1,step=0
 function paint(){if(active>=0)drawPages(ctx,data[active],step,icons)}
 for(const [id,url] of Object.entries(urls)){
  const icon=icons[id]=new Image()
  icon.onload=paint;icon.src=url
 }
 function show(n){
  clearInterval(timer)
  active=n;step=0
  images.forEach((el,i)=>el.style.display=i===n?'block':'none')
  ctx.clearRect(0,0,1920,480)
  if(n<0)return
  const row=data[n]
  paint()
  timer=setInterval(()=>{step++;paint()},row.Seconds*1000)
 }
 for(const b of document.querySelectorAll('button')){
  b.onpointerenter=()=>show(+b.dataset.slot)
  b.onpointerleave=()=>show(-1)
 }
 window.onblur=()=>show(-1)
}
async function main(){
 await loadStatuses()
 for(const level of new Set(rows.flatMap(row=>row.Parts.map(p=>p.Warning)).filter(Boolean)))
  warnings[level]=await loadImage(path.join(mod,'../巴士战斗框架/resource/ui/danger_'+level+'.png'))
 const atlas=await loadImage(src+'forecast.png'),bg=await loadImage(src+'dustpit.png')
 for(const [k,file] of Object.entries({4:'coin.png',5:'coin-red.png',6:'coin-sever.png',11:'weight.png'}))originals[k]=await loadImage(src+file)
 const scenes=[]
 for(const r of rows)scenes.push(await panel(atlas,r))
 const preview=createCanvas(1920,480),g=preview.getContext('2d')
 g.drawImage(bg,0,-162,1920,1152);g.drawImage(scenes[0],0,0)
 const pages=createCanvas(1920,480)
 drawPages(pages.getContext('2d'),rows[0],0,statuses);g.drawImage(pages,0,0)
 fs.writeFileSync(target,preview.toBuffer('image/png'),{flag:'wx'})
 if(!page)return
 const names=['望血斩　×　皇帝的截除','近战试接　×　皇帝的截除','溺死于血中　×　蜚蠊行军','为死去的血魔举办的葬礼　×　瞄准心脏']
 const pictures=scenes.map((c,i)=>'<img alt="'+names[i]+'" src="data:image/png;base64,'+c.toBuffer('image/png').toString('base64')+'">').join('')
 const slots=names.map((s,i)=>'<button data-slot="'+i+'">'+s+'</button>').join('')
 const html='<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"><title>生死局 · 拼点悬停</title><style>'+
 '*{box-sizing:border-box}body{margin:0;background:#090607;color:#f7e3ba;font:16px "Microsoft YaHei",sans-serif}main{max-width:1920px;position:relative;aspect-ratio:16/9;margin:auto;background:center/cover url("../../resource/vfx/vergilius/field/dustpit.png")}img{display:none;width:100%;pointer-events:none;position:absolute;top:0}section{position:absolute;bottom:12%;width:100%;text-align:center}button{margin:.4vw;padding:1vw 1.35vw;font:bold clamp(12px,1.16vw,22px) "Microsoft YaHei",sans-serif;background:#110c09e6;color:#ffe0a8;border:1px solid #b58846;cursor:pointer}button:hover,button:focus-visible{border-color:#ffc859;background:#671b15;color:white}p{font-size:clamp(12px,1vw,21px);color:#edce9c;text-shadow:1px 2px #000}h2{font-size:clamp(20px,1.65vw,32px)}small{color:#cca16f}</style>'+
 '<main>'+pictures+'<canvas width="1920" height="480" style="position:absolute;top:0;width:100%;pointer-events:none"></canvas><section><small>9-45　 /　 生死局　 /　 离线预览</small><h2>悬停技能槽查看对拼，长文每 5 秒翻页</h2>'+slots+
 '<p>调查员使用 1d10 近战武器，斗殴 80，DB 为 0。决胜示例中皇帝剩余 1520 生命、25 理智。</p></section></main>'+
 '<script>'+drawStatus.toString()+'\n'+drawPages.toString()+'\n('+controls.toString()+')('+JSON.stringify(rows.map(({Left,Right,LeftTerms,RightTerms,Seconds})=>({Left,Right,LeftTerms,RightTerms,Seconds}))).replaceAll('<','\\u003c')+','+JSON.stringify(urls)+')</script></html>'
 fs.writeFileSync(page,html,{flag:'wx'})
}
main().catch(e=>{console.error(e);process.exitCode=1})
