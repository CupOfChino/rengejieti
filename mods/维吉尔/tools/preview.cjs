// 仅为本模组提供独立分镜目录与音源。直接读取仓库的编辑器前端，不写回实战表。
'use strict'
const fs=require('node:fs'),path=require('node:path'),http=require('node:http')
const {spawn}=require('node:child_process'),assert=require('node:assert/strict')
const {root,read,materials,soundId}=require('./materials.cjs')
const {reviewRoutes}=require('../../../tools/vfx-editor/reviews.mjs')
const {readAudioCues}=require('../../../tools/vfx-editor/audio.mjs')
const editor=path.resolve(root,'../../tools/vfx-editor')
const review=reviewRoutes(path.join(root,'temp','检查记录'))
const pages=['style.css','app.mjs','audio.mjs','animation.mjs','scene.mjs','lucio-preview.mjs','zip.mjs']
const groups=[
 ['维吉里乌斯（常态）','resource/vfx'],
 ['维吉里乌斯（变身）','分镜工程/维吉里乌斯变身'],
 ['血之洗礼','分镜工程/维吉里乌斯二阶段'],
 ['蜚蠊皇帝','分镜工程/蟑螂皇帝/技能'],
 ['状态','分镜工程/状态'],
 ['闪避反击','分镜工程/反击']
]
const escape=name=>name.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;')
async function library(){
 const {assets,media}=await materials(),files=new Map(),sounds=[],boards=new Map()
 const subtitles=new Map(read('resource/voice-subtitles.json').lines.map(v=>[v.file,v.text]))
 for(const [id,f] of media)files.set('/media/'+id,f)
 const soundDir=path.join(root,'resource/sound')
 for(const file of fs.readdirSync(soundDir,{recursive:true}).sort()){
  if(!file.endsWith('.ogg'))continue
  const name=file.split(path.sep).join('/'),id=soundId(name)
  files.set('/sound/'+id,path.join(soundDir,file))
  sounds.push({id,label:name.replaceAll('/',' / '),subtitle:subtitles.get(name),oneShot:name.startsWith('维吉里乌斯/常态/')})
 }
 // 菜单顺序号仅用于本地预览。常态的外置音轨在装入时合并。
 let options=''
 for(const [label,dir] of groups){
  options+='<optgroup label="'+label+'">'
  for(const file of fs.readdirSync(path.join(root,dir)).filter(f=>f.endsWith('.vfx.json')).sort()){
   const board=read(dir+'/'+file),id=String(boards.size+1)
   if(dir==='resource/vfx'){
    const track=read('resource/skill-audio/'+file.replace('.vfx.json','.json'))
    board.audioCues=track.cues.map(({file,...cue})=>({...cue,sound:soundId(file)}))
   }
   boards.set(id,board)
   options+='<option value="'+id+'">'+escape(board.name.split(' · ').at(-1))+'</option>'
  }
  options+='</optgroup>'
 }
 const html=fs.readFileSync(path.join(editor,'index.html'),'utf8')
  .replaceAll('人物特效编辑器','维吉尔 · 生死局分镜')
  .replace(/<a [^>]*href="\/live".*?<\/a>/,'')
  .replace('<select id="sound-skill">','<select id="sound-skill" data-readonly="true">')
  .replace(/<optgroup label="瓦伦希娜">[\s\S]*?<\/select>/,()=>options+'</select>')
  .replace('保存技能音效','请用「保存工程」另存')
 assert(html.includes(options)&&html.includes('data-readonly="true"'),'编辑器菜单结构已变化')
 return {html,boards,assets,files,sounds}
}
async function main(){
 const {html,boards,assets,files,sounds}=await library()
 if(process.argv.includes('--check')){
  assert.equal(boards.size,22)
  const counter=[...boards.values()].find(b=>b.name.endsWith(' · 血刃反击'))
  assert.deepEqual(counter.hits,[0.366667])
  assert.deepEqual(counter.actors.right.cues.filter(c=>c.action==='hurt').map(c=>c.at),counter.hits)
  assert.equal(counter.audioCues.length,1)
  assert.equal(Math.round(counter.audioCues[0].at*30)+5,Math.round(counter.hits[0]*30))
  assert.equal(counter.stage.camera.enabled,false)
  const blind=[...boards.values()].find(b=>b.name.endsWith(' · 盲血'))
  const thorns=blind.layers.filter(l=>l.asset==='vg-ego-spine')
  assert.equal(thorns.length,1)
  assert.equal(blind.hits.length,0)
  assert.equal(blind.audioCues.length,0)
  assert(thorns[0].side==='right'&&thorns[0].anchor==='feet')
  const items=new Map(assets.map(a=>[a.id,a]))
  assert.equal(items.get(thorns[0].asset).frames.length,24)
  for(const file of files.values()){
   const rel=path.relative(root,file)
   assert(!rel.startsWith('..')&&!path.isAbsolute(rel)&&fs.statSync(file).size>0,file)
  }
  for(const b of boards.values()){
   for(const layer of b.layers)assert(items.has(layer.asset),b.name+' '+layer.asset)
   for(const [side,key] of [['left',b.model],['right',b.rightModel]]){
    if(!key)continue
    const model=items.get(key);assert(model,key)
    for(const c of [b.actors[side],...b.actors[side].cues,...(side==='left'?b.steps:b.targetSteps)]){
     if(c.action&&!['hidden','idle'].includes(c.action))assert(model.clips[c.action],b.name+' '+c.action)
    }
   }
   const cues=readAudioCues(b.audioCues)
   assert.equal(cues.length,b.audioCues.length,b.name)
   for(const c of cues)assert(files.has('/sound/'+c.sound),b.name+' '+c.sound)
  }
  console.log(boards.size+' 份分镜，'+assets.length+' 项素材，'+sounds.length+' 个音源，全部位于本模组。')
  return
 }
 const server=http.createServer(async(req,res)=>{
  const host='127.0.0.1:'+server.address().port
  if(req.headers.host!==host||req.headers['sec-fetch-site']==='cross-site')return res.writeHead(403).end()
  const send=(mime,data)=>res.writeHead(200,{'Content-Type':mime,'Cache-Control':'no-store'}).end(data)
  const json=o=>send('application/json; charset=utf-8',JSON.stringify(o))
  try{
   const url=req.url.split('?')[0]
   if(url==='/review'||url.startsWith('/review/'))return await review(req,res,url,host)
   if(req.method!=='GET')return res.writeHead(405).end()
   if(url==='/')return send('text/html; charset=utf-8',html)
   if(url==='/catalog')return json({assets,notes:[],loading:false})
   if(url==='/sounds')return json(sounds)
   const skill=/^\/skill-(preview|audio)\/(\d+)$/.exec(url)
   if(skill&&boards.has(skill[2])){
    const b=boards.get(skill[2])
    return json(skill[1]==='preview'?b:{cues:b.audioCues})
   }
   if(pages.includes(url.slice(1)))return send(url.endsWith('.css')?'text/css':'text/javascript',await fs.promises.readFile(path.join(editor,url.slice(1))))
   if(files.has(url))return send(url.startsWith('/media/')?'image/png':'audio/ogg',await fs.promises.readFile(files.get(url)))
   res.writeHead(404).end()
  }catch(error){console.error(error);if(!res.headersSent)res.writeHead(500).end();else res.destroy()}
 })
 server.listen(0,'127.0.0.1',()=>{
  const url='http://127.0.0.1:'+server.address().port+'/'
  console.log(url)
  if(process.platform==='win32'&&!process.argv.includes('--no-browser'))
   spawn('rundll32.exe',['url.dll,FileProtocolHandler',url],{windowsHide:true,stdio:'ignore'}).on('error',()=>console.log('请在浏览器打开上面的地址。'))
 })
}
if(require.main===module)main().catch(error=>{console.error(error);process.exitCode=1})
