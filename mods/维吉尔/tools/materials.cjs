// 复用编辑器的姿势解析。预览靶、短刀、心和音源均从本工程读取。
'use strict'
const fs=require('node:fs'),path=require('node:path'),{createHash}=require('node:crypto')
const {vergiliusMaterials}=require('../../../tools/vfx-editor/skill-projects.mjs')
const {lucioHeight,lucioReferenceFps}=require('../../../tools/vfx-editor/lucio-preview.mjs')
const root=path.resolve(__dirname,'..')
const read=file=>JSON.parse(fs.readFileSync(path.join(root,file),'utf8').replace(/^\uFEFF/,''))
const key=text=>createHash('sha256').update(text).digest('hex').slice(0,20)
// 原分镜的音频键包含旧音源库名。保留键值可直接重开作者手调的旧稿。
const soundId=relative=>key('瓦伦希娜 / '+relative.replaceAll('/',' / '))
async function materials(base=root){
 const {assets,media}=await vergiliusMaterials(base)
 for(const asset of assets)asset.source='维吉尔 · 生死局'
 for(const url of assets.find(a=>a.id==='vg-heart').frames){
  const id=url.slice(7)
  media.set(id,path.join(root,'resource/vfx/vergilius/glow',path.basename(media.get(id))))
 }
 const feet={},pivots=read('resource/preview/pivots.json')
 function motion(name){
  const file=path.join(root,'resource/preview',name+'.png'),id=key(file),url='/media/'+id
  media.set(id,file);feet[url]=pivots[name]
  return {frames:[url],fps:lucioReferenceFps,loop:true}
 }
 assets.push({kind:'model',id:'lucio-editor-target',label:'受击靶',source:'维吉尔 · 分镜参考',
  ...motion('idle'),clips:{hurt:motion('hurt')},feet,heightScale:lucioHeight/184,tint:'#7e6d79'})
 return {assets,media}
}
module.exports={materials,root,read,soundId}
