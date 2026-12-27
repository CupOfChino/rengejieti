// 本地生成。只读取师徒分镜、正式资源与编辑器，不启动游戏或工坊。
const fs=require('node:fs'), path=require('node:path'), {pathToFileURL}=require('node:url'),{createHash}=require('node:crypto')
const mod=path.resolve(__dirname,'../..'), repo=path.resolve(mod,'../..'), editor=path.join(repo,'tools/vfx-editor')
const release=path.resolve(process.argv[2]||path.join(repo,'工坊待上传/4.0.2-里恩演出与心光-1227/3845388588'))
const cache=path.join(mod,'temp/师徒同屏缓存')
const read=f=>fs.readFileSync(f,'utf8').replace(/^\uFEFF/,'')
const url=f=>pathToFileURL(f).href
const source=k=>read(path.join(editor,k+'.mjs'))
const load=k=>import(url(path.join(editor,k+'.mjs')))
const json=JSON.stringify
function pack(k,ret,pre=''){
  const body=source(k).replace(/^import .+$/gm,'').replace(/^export /gm,'')
  return '(()=>{\n'+pre+'\n'+body+'\nreturn {'+ret+'};\n})();\n'
}
function scene(){
  const app=source('app'), start=app.indexOf('const spriteMetrics ='),end=app.indexOf('function tick(',start)
  if(start<0||end<=start) throw Error('请检查编辑器的角色绘制入口')
  return 'const Anim='+pack('animation','anchors,anchorLabels,width,height,drawLayer,frameAt,previewDuration,pose,poseAnchors,visibleSpriteRows,modelPlacement,clamp')+
    'const Luc='+pack('lucio-preview','lucioFramesPerSecond,lucioHeight,lucioMotion,drawLucioEchoes,drawLucioEffects,lucioEffectIds,paintedSprite','const {clamp}=Anim;')+
    'const Scene='+pack('scene','sceneDuration,actorPoseAt,actorFrame,drawScene,scenePlacements',
       'const {anchors,anchorLabels,width,height,drawLayer,frameAt,previewDuration,pose}=Anim;\nconst {lucioFramesPerSecond,lucioHeight,lucioMotion,drawLucioEchoes,drawLucioEffects}=Luc;')+
    'function painter(assetFor,imageFor){\nconst {anchors,poseAnchors,visibleSpriteRows,modelPlacement,drawLayer}=Anim,{paintedSprite}=Luc,{actorPoseAt,actorFrame}=Scene,byId=()=>({checked:false});\n'+
    app.slice(start,end)+'\nreturn {assetFor,imageFor,drawActor,layoutActor,guides:false};\n}\n'
}
async function run(){
  let val
  const {getCatalog}=await load('catalog'),{readSkillProject}=await load('skill-projects')
  const {lucioMaterials,readLucioProject}=await load('lucio-projects')
  await getCatalog({assetMods:[mod],projectOnly:true},null,({assets},media)=>{val={assets,media}})
  const luc=await lucioMaterials(release)
  const projects={}, audio={}, files={}, embedded={},ids=[885121,885124,885125,885126,885127,885128,885129,885301,885302,885303,885304,885305]
  const needed=new Set()
  for(const id of ids){
    const l=id>=885301, p=l?await readLucioProject(release,String(id)):await readSkillProject(path.join(mod,'temp/特效浏览器'),String(id))
    if(l&&p.lucio.playbackRate!==1.25)throw Error('请复核调速 '+id)
    p.stage={grid:false,background:'#383237'}
    for(const a of p.imported??[]) a.frames=a.frames.map(s=>{
      if(!s.startsWith('data:image/'))throw Error('不是内嵌图片 '+a.label)
      const key='@'+createHash('sha256').update(s).digest('hex').slice(0,20)
      embedded[key]=s
      return key
    })
    const imports=new Set((p.imported??[]).map(a=>a.id))
    for(const key of [p.model,p.rightModel,...p.layers.map(x=>x.asset)]) if(key&&!imports.has(key))needed.add(key)
    projects[id]=p
    const cues=JSON.parse(read(path.join(release,'resource/skill-audio',id+'.json'))).cues
    const seen=new Set()
    audio[id]=cues.filter(c=>{
      if(c.group>0&&seen.has(c.group))return false
      seen.add(c.group)
      return c.volume>0
    }).map(c=>{
      const f=path.join(release,'resource/sound',c.file)
      if(!fs.existsSync(f))throw Error('找不到 '+f)
      return [c.at*(l?1:0.6),url(f),c.volume/100,c.speed||1]
    })
  }
  const assets=[...val.assets.filter(a=>needed.has(a.id)),...luc.assets]
  for(const id of needed) if(!assets.some(a=>a.id===id))throw Error('缺少素材 '+id)
  const media=new Map([...val.media,...luc.media])
  // 只有需要读像素的模型、染色图和内嵌帧转成 data URL，其余原地读。
  const used=new Set(json(assets).match(/\/media\/[0-9a-f]+/g))
  const pixels=new Set(json([...luc.assets,...assets.filter(a=>a.kind==='model')]).match(/\/media\/[0-9a-f]+/g))
  for(const key of used){
    const f=media.get(key.slice(7))
    if(!f||!fs.existsSync(f))throw Error(key)
    files[key]=pixels.has(key)?'data:image/png;base64,'+fs.readFileSync(f).toString('base64'):url(f)
  }
  fs.mkdirSync(cache,{recursive:true})
  const out=(file,data)=>{
    const dst=path.join(cache,file)
    if(fs.existsSync(dst)&&read(dst)===data)return
    if(fs.existsSync(dst))throw Error('请先移走旧缓存再重建 '+dst)
    fs.writeFileSync(dst,data,{flag:'wx'})
  }
  const packed=fs.readFileSync(path.join(mod,'resource/vfx/valenna/slashes.bytes')).toString('base64')
  out('瓦伦实战.js',"const nativeBytes='"+packed+"';\n")
  out('renderer.js',scene())
  out('index.js','const catalog='+json({projects,assets,audio})+';\n')
  out('textures.js','const textures='+json(Object.assign(files,embedded))+';\n')
  console.log(ids.length+' 招，'+used.size+' 张外部图，'+Object.keys(embedded).length+' 张独立内嵌帧')
}
run().catch(e=>{console.error(e);process.exitCode=1})
