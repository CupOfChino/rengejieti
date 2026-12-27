'use strict'
// 从正式候选复制独立的瓦伦希娜分发目录。开发工程和候选包始终只读。
// node tools/stage_workshop.cjs <候选下的3845388588> <全新的分发目录/3845388588>
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto'),assert=require('node:assert/strict')
const item='3845388588'
const read=p=>fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'')
const hash=data=>crypto.createHash('sha256').update(data).digest('hex').toUpperCase()
function prepare(source,dest){
  const root=path.resolve(source),out=path.resolve(dest)
  assert.equal(path.basename(root),item)
  assert.equal(path.basename(out),item)
  assert(!fs.existsSync(out)&&!out.toLowerCase().startsWith(root.toLowerCase()+path.sep),'请指定新的独立目录')
  assert.equal(JSON.parse(read(path.join(root,'mod.json'))).id,'cupofchino.ValennaBattle')
  assert.equal(String(JSON.parse(read(path.join(root,'Uploader'))).Uploader.value.FileId),item)
  for(const n of ['Bus/ValennaBattle.dll.bytes','Bus/ValennaBattle.assets','Project_Depersonal/Project.rtmeta','resource/vfx/valenna/slashes.bytes'])
    assert(fs.statSync(path.join(root,n)).size>0,n)
  const config=read(path.join(root,'Project_Depersonal/Assets/Resources/Config/InternalConfigure.txt'))
  const map=JSON.parse(config.replace(/^(\s*)(\d+):/gm,'$1"$2":')).ResourceReferenceConfigure.value.ResourceMap
  const types=new Map(),all=new Map()
  for(const entry of Object.values(map).flat()){
    const name='Project_Depersonal/Assets/'+entry.Path
    if(!types.has(name))types.set(name,new Set())
    types.get(name).add(entry.Ext)
  }
  function scan(dir){
    for(const ent of fs.readdirSync(dir,{withFileTypes:true})){
      const p=path.join(dir,ent.name)
      assert(!ent.isSymbolicLink(),p)
      if(ent.isDirectory())scan(p)
      else {assert(ent.isFile(),p);all.set(path.relative(root,p).split(path.sep).join('/'),p)}
    }
  }
  scan(root)
  const drop=new Set()
  for(const [key,ext] of types)if(ext.has('.png'))assert(all.has(key+'.png'),key+' 缺少实体图')
  let saved=0,bytes=0
  for(const [key,f] of all){
    if(!key.startsWith('Project_Depersonal/Assets/Resources/Texture/')||!key.endsWith('.png.rtview'))continue
    const actual=key.slice(0,-7),ext=types.get(actual.slice(0,-4))
    if(ext?.size!==1||!ext.has('.png')||!all.has(actual+'.rtmeta'))continue
    const png=fs.readFileSync(all.get(actual)),preview=fs.readFileSync(f)
    if(png.length<32||png.toString('hex',0,8)!=='89504e470d0a1a0a'||preview.length<=png.length||!preview.subarray(-png.length).equals(png))continue
    drop.add(key);saved+=preview.length
  }
  fs.mkdirSync(out)
  const hashes={}
  for(const [key,f] of all){
    if(drop.has(key))continue
    const target=path.join(out,key),buf=fs.readFileSync(f)
    fs.mkdirSync(path.dirname(target),{recursive:true})
    fs.writeFileSync(target,buf,{flag:'wx'})
    hashes[key]=hash(buf)
    assert.equal(hash(fs.readFileSync(target)),hashes[key],key)
    bytes+=buf.length
  }
  return {bytes,hashes,skipped:[...drop],saved}
}
module.exports={prepare}
if(require.main===module){
  const r=prepare(process.argv[2],process.argv[3])
  console.log('保留 '+Object.keys(r.hashes).length+' 项，共 '+r.bytes+' 字节。省去 '+r.skipped.length+' 个重复预览，共 '+r.saved+' 字节。')
}
