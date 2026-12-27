// 按编辑器的分镜、脚点、图层和音效键离线合成。可验证暂存目录或已安装的模组。
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {spawn}=require('node:child_process'),{once}=require('node:events')
const {createCanvas,loadImage}=require('@napi-rs/canvas')
const mod=path.resolve(__dirname,'../..'),root=path.resolve(process.argv[2]),dest=path.resolve(process.argv[3])
const {materials,soundId}=require('../materials.cjs')
const {actorFrame,sceneDuration,drawScene}=require('../../../../tools/vfx-editor/scene.mjs')
const {anchors,modelPlacement,visibleSpriteRows,frameAt}=require('../../../../tools/vfx-editor/animation.mjs')
const {parse}=path
const ff=process.env.FFMPEG||'ffmpeg'
const {subtitle}=require('./captions.cjs')
const {audioArgs:mixCues,baptismCue,plans}=require('./soundtrack.cjs')
const baptismVoice=baptismCue().sound
// 维导的台词前后补静音。保留皇帝各招原有单轨和无声防御的导出方式。
function tracks(cues,sounds,frames){
 for(const cue of cues){
  assert(sounds.has(cue.sound)&&cue.speed===1&&!cue.group,cue.sound)
 }
 if(cues.length===1&&cues[0].at===0)return ['-i',sounds.get(cues[0].sound),'-af','volume='+cues[0].volume/100]
 return mixCues(cues.map(c=>({...c,source:sounds.get(c.sound)})),frames)
}
function lookupSounds(root){
 const d=path.join(root,'resource/sound'),sounds=new Map()
 for(const fn of fs.readdirSync(d,{recursive:true})){
  if(!fn.endsWith('.ogg'))continue
  const id=soundId(fn.split(path.sep).join('/'))
  sounds.set(id,path.join(d,fn))
 }
 return sounds
}
async function main(){
 const {media:files,assets:list}=await materials(root)
 const assets=new Map(list.map(a=>[a.id,a]))
 const sounds=lookupSounds(root),assetFor=key=>assets.get(key),images=new Map()
 const locate=url=>{
  const raw=files.get(url.slice(7));assert(raw,url)
  return fs.existsSync(raw)?raw:path.resolve(mod,path.relative(root,raw))
 }
 async function preload(url){
  if(images.has(url))return
  const file=locate(url)
  assert(fs.existsSync(file),file)
  images.set(url,await loadImage(file))
 }
 const imageFor=u=>{assert(images.has(u),u);return images.get(u)}
 const rows=new Map()
 function layoutActor(model,actor,feet,t,clock,override){
  const id=actorFrame(model,actor,t,clock)
  if(!id)return
  const img=imageFor(id),ref=model.frames[0],idle=imageFor(ref)
  if(!rows.has(ref)){
   const c=createCanvas(idle.width,idle.height),g=c.getContext('2d')
   g.drawImage(idle,0,0)
   rows.set(ref,visibleSpriteRows(g.getImageData(0,0,idle.width,idle.height).data,idle.width,idle.height))
  }
  const p=model.feet[id],s=model.pixelScale,k=model.heightScale??1
  let {x,y,w,h}=s?{x:400-p.x*s,y:369-p.y*s,w:img.width*s,h:img.height*s}:
    modelPlacement(img.width,img.height,idle.height,rows.get(ref),model.pivot??.5,p,model.feet[ref])
  return {img,x:(x-400)*k,y:(y-369)*k,w:w*k,h:h*k,flip:(override??actor.flip)?-1:1,points:{}}
 }
 function drawActor(g,model,actor,feet,t,clock,layout){
  if(!layout)return
  const {x,y,w,h,img,flip}=layout
  g.save();g.translate(feet.x,feet.y);g.scale(flip,1);g.imageSmoothingEnabled=false
  g.drawImage(img,x,y,w,h);g.restore()
 }
 const folder=path.join(root,'分镜工程',process.argv[4])
 const filesIn=fs.readdirSync(folder).filter(k=>k.endsWith('.vfx.json')&&(!process.argv[5]||k.startsWith(process.argv[5]))).sort()
 assert(filesIn.length)
 fs.mkdirSync(dest,{recursive:true})
 for(const file of filesIn){
  images.clear()
  const b=JSON.parse(fs.readFileSync(path.join(folder,file),'utf8'))
  const frames=Math.round(30*b.duration),name=file.split('.vfx')[0]
  assert.equal(Math.round(30*sceneDuration(b,assetFor)),frames)
  const cache=new Set()
  for(const side of ['left','right']){
   const m=assetFor(side==='left'?b.model:b.rightModel)
   if(!m)continue
   cache.add(m.frames[0])
   for(const c of [b.actors[side],...b.actors[side].cues,...(side==='left'?b.steps.filter(s=>s.action):[])]){
    if(c.action==='hidden')continue
    assert(m.clips[c.action]||c.action==='idle',c.action)
    for(const u of m.clips[c.action]?.frames||m.frames)cache.add(u)
   }
  }
  for(const u of cache)await preload(u)
  for(const l of b.layers){
   assert(assetFor(l.asset),l.asset)
   for(const url of assetFor(l.asset).frames)assert(fs.existsSync(locate(url)),url)
   assert(l.start<=8&&l.duration>=.1&&l.duration<=8&&l.start+l.duration<=b.duration+.00001)
   assert(l.scaleX<=2.5&&l.scaleX>=.25&&l.scaleY<=2.5&&l.scaleY>=.25)
  }
  const cv=createCanvas(800,480),g=cv.getContext('2d')
  const times=process.env.SAMPLE?process.env.SAMPLE.split(',').map(Number):Array.from({length:18},(_,i)=>Math.floor(i*frames/18))
  const contact=createCanvas(4*300,Math.ceil(times.length/4)*180),q=contact.getContext('2d')
  const audioArgs=tracks(b.audioCues,sounds,frames)
  let proc,closed
  if(!process.env.QUICK){
   proc=spawn(ff,['-nostdin','-n','-hide_banner','-loglevel','error','-threads','1','-filter_threads','1',
    '-f','rawvideo','-pix_fmt','rgba','-s','800x480','-framerate','30','-i','pipe:0',...audioArgs,
    '-vcodec','libx264','-crf','16','-preset','veryfast','-threads','1',
    '-pix_fmt','yuv420p','-c:a','aac','-b:a','160k','-movflags','+faststart',path.join(dest,name+'.mp4')],
    {windowsHide:true,stdio:['pipe','ignore','inherit']})
   closed=once(proc,'close')
  }
  try{
   for(let f=0;f<frames;f++){
    const at=times.indexOf(f)
    if(!proc&&at<0)continue
    const t=(f+.001)/30,required=new Set(cache)
    for(const layer of b.layers){
     const age=t-layer.start
     if(age>=0&&age<=layer.duration+.000001)required.add(frameAt(assetFor(layer.asset),age*layer.playbackRate))
    }
    for(const key of images.keys())if(!required.has(key))images.delete(key)
    for(const key of required)await preload(key)
    drawScene(g,b,t,t,{assetFor,imageFor,layoutActor,drawActor})
    const saying=b.audioCues.findLast(c=>c.at<=t)
    if(saying?.subtitle&&(saying.sound!==baptismVoice||f>=plans.baptism[0].subtitleFrame))subtitle(g,saying.subtitle)
    if(at>=0){
     const x=at%4*300,y=Math.floor(at/4)*180
     q.drawImage(cv,x,y,300,180);q.fillStyle='#ffd692';q.font='12px Consolas';q.fillText(String(f),x+7,y+15)
    }
    if(proc&&!proc.stdin.write(Buffer.from(g.getImageData(0,0,800,480).data)))await once(proc.stdin,'drain')
   }
  }finally{proc?.stdin.end()}
  if(proc)assert.equal((await closed)[0],0)
  fs.writeFileSync(path.join(dest,name+'.jpg'),contact.toBuffer('image/jpeg',91),{flag:'wx'})
  console.log(name,frames,'帧',b.hits.length,'命中')
 }
}
main().catch(e=>{console.error(e);process.exitCode=1})
