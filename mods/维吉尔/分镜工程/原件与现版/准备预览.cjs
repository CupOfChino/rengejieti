// 离线使用实战技能表，复用编辑器舞台与本机原图。
const fs=require('node:fs'), path=require('node:path'), {pathToFileURL}=require('node:url')
const mod=path.resolve(__dirname,'../..'), repo=path.resolve(mod,'../..'), editor=path.join(repo,'tools/vfx-editor')
const cache=path.join(mod,'temp/维导同屏缓存')
const read=f=>fs.readFileSync(f,'utf8').replace(/^\uFEFF/,'')
const url=f=>pathToFileURL(f).href
const source=k=>read(path.join(editor,k+'.mjs'))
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
  const {assets,media}=await require('../../tools/materials.cjs').materials()
  const projects={},audio={},textures={},used=new Set()
  for(const id of [887401,887402,887403,887404,887405,887406,887407,887408,887409,887419]){
    const {board:p,cues}=JSON.parse(read(path.join(mod,'resource/skills',id+'.json')))
    projects[id]=p
    for(const a of [p.model,p.rightModel,...p.layers.map(l=>l.asset)])if(a)used.add(a)
    const spoken=new Set()
    audio[id]=cues.filter(c=>{
      if(!c.group)return true
      if(spoken.has(c.group))return false
      spoken.add(c.group);return true
    }).map(c=>{
      const file=path.join(mod,'resource/sound',c.file)
      if(!fs.existsSync(file))throw Error('缺少声音 '+file)
      return [c.at,url(file),(c.volume??100)/100,c.speed||1]
    })
  }
  const arts=assets.filter(a=>used.delete(a.id))
  if(used.size)throw Error([...used].join(','))
  for(const id of new Set(json(arts).match(/\/media\/[a-f0-9]+/g))){
    const file=media.get(id.slice(7))
    if(!file||!fs.existsSync(file))throw Error('缺少贴图 '+id)
    textures[id]=url(file)
  }
  // 本地 file:// 下调色需要读取像素，只有受击靶需要转成内嵌数据。
  for(const a of arts.filter(a=>a.kind==='model'&&a.tint)){
    for(const id of new Set(json(a).match(/\/media\/[a-f0-9]+/g)||[]))
      textures[id]='data:image/png;base64,'+fs.readFileSync(new URL(textures[id])).toString('base64')
  }
  const out=(name,value)=>{
    const file=path.join(cache,name)
    if(fs.existsSync(file)&&read(file)===value)return
    const backup=file+'.bak'
    const existed=fs.existsSync(file)
    if(existed)fs.copyFileSync(file,backup,fs.constants.COPYFILE_EXCL)
    fs.writeFileSync(file,value)
    if(read(file)!==value)throw Error('请检查缓存 '+file)
    if(existed)fs.unlinkSync(backup)
  }
  fs.mkdirSync(cache,{recursive:true})
  out('renderer.js',scene())
  out('catalog.js','const catalog='+json({assets:arts,projects,audio})+',textures='+json(textures)+';\n')
  console.log('九招与变身',arts.length,'组素材',Object.keys(textures).length,'张贴图')
}
run().catch(e=>{console.error(e);process.exitCode=1})
