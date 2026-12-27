// 三段剧情共用的声音表。重配已渲染的画面时只换音轨，绝不读视频里的混音。
// 在模组目录运行 node tools/story945/soundtrack.cjs temp/换声 [baptism|duet|feast]
'use strict'
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const {createHash}=require('node:crypto'),{spawnSync}=require('node:child_process')
const root=path.resolve(__dirname,'../..'),dir=path.join(root,'resource/sound/生死局')
const plans=require('../../分镜工程/蟑螂皇帝/剧情/声音.json')
const {feast,duet}=require('../../分镜工程/蟑螂皇帝/剧情/时序.json')
const cuts={baptism:{title:'维吉里乌斯-血之洗礼-变身',frames:273},duet,feast}

function cues(name){
 const cut=cuts[name]
 assert(cut&&plans[name]?.length,'缺少声音表 '+name)
 return plans[name].map(row=>{
  const {at,volume,trim=0,file}=row,source=path.resolve(dir,file)
  assert(source.startsWith(dir+path.sep)&&file.endsWith('.ogg')&&fs.existsSync(source),file)
  assert(Number.isFinite(at)&&at>=0&&at<cut.frames/30&&Number.isFinite(trim)&&trim>=0,file)
  assert(Number.isFinite(volume)&&volume>=0&&volume<=100,file)
  return {...row,source}
 })
}
function baptismCue(write){
 const [cue]=cues('baptism'),relative='生死局/'+cue.file
 if(write)write('resource/sound/'+relative,fs.readFileSync(cue.source))
 const sound=createHash('sha256').update('瓦伦希娜 / '+relative.replaceAll('/',' / ')).digest('hex').slice(0,20)
 return {sound,at:cue.at,volume:cue.volume,speed:1,group:0,subtitle:cue.subtitle}
}
// 输入 0 仅提供画面。每条素材按 44100 Hz 采样点独立定位，留白补零到片尾。
function audioArgs(rows,frames){
 if(!rows.length)return ['-f','lavfi','-t',String(frames/30),'-i','anullsrc=r=44100:cl=stereo']
 const inputs=rows.flatMap(c=>['-threads','1','-i',c.source])
 const filters=rows.map(({volume,at,trim=0},i)=>{
  const start=Math.round(trim*44100),delay=Math.round(at*44100)
  return '['+(i+1)+':a]aresample=44100,aformat=sample_fmts=fltp:channel_layouts=stereo,'+
    'atrim=start_sample='+start+',asetpts=PTS-STARTPTS,volume='+volume/100+
    (start?',afade=t=in:d=0.022':'')+',adelay='+delay+'S:all=1[a'+i+']'
 })
 const tags=rows.map((_,i)=>'[a'+i+']').join('')
 const limit=frames*1470
 filters.push(tags+'amix=inputs='+rows.length+':normalize=0,apad=whole_len='+limit+',atrim=end_sample='+limit+'[mix]')
 return [...inputs,'-filter_complex_threads','1','-filter_complex',filters.join(';'),'-map','0:v','-map','[mix]']
}
function soundtrack(name){
 return audioArgs(cues(name),cuts[name].frames)
}
function remux(name,dest){
 const cut=cuts[name],filename=cut.title+'.mp4',out=path.resolve(dest,filename)
 assert(!fs.existsSync(out),'需要新的输出路径 '+out)
 const r=spawnSync(process.env.FFMPEG||'ffmpeg',['-n','-nostdin','-v','error','-xerror','-threads','1',
  '-i',path.join(root,'video',filename),...soundtrack(name),'-c:v','copy','-c:a','aac','-b:a','160k',
  '-ar','44100','-movflags','+faststart',out],{windowsHide:true})
 if(r.status!==0)throw r.error||Error(r.stderr.toString())
 console.log(cut.title,plans[name].length+' 条声音，沿用原画面')
}
if(require.main===module){
 const [, ,dest,part]=process.argv
 assert(dest&&(!part||Object.hasOwn(cuts,part)),'请指定输出目录，可选 baptism、duet 或 feast')
 fs.mkdirSync(dest,{recursive:true})
 for(const name of part?[part]:Object.keys(cuts))remux(name,dest)
}
module.exports={audioArgs,baptismCue,cues,cuts,plans,soundtrack}
