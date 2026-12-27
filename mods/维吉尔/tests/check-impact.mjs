// 从维吉尔模组目录运行 node tests/check-impact.mjs [生成表目录]。只读，无需启动游戏。
import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'
import {fileURLToPath} from 'node:url'
import {busStep} from '../../../tools/vfx-editor/scene.mjs'

const root=fileURLToPath(new URL('../',import.meta.url))
const stage=process.argv[2]?path.resolve(process.argv[2]):root
const read=file=>JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''))
const frame=t=>Math.round(t*30)
const hits=[[6,14,32],[6,13,32],[8,36,69],[6,15,27],[6,31,57,94]]
const dirs=[[1,1,1],[1,1,1],[1,-1,-1],[1,-1,1],[1,1,-1,1]]
for(const [index,beats] of hits.entries()){
 const id=887401+index,source=id-2000
 const {board:b,cues}=read(path.join(stage,'resource/skills/'+id+'.json'))
 assert.deepEqual(b,read(path.join(root,'resource/vfx/'+source+'.vfx.json')),id+' 分镜与实战不一致')
 assert.deepEqual(cues,read(path.join(root,'resource/skill-audio/'+source+'.json')).cues)
 const sounds=cues.filter(c=>!c.group).map(c=>frame(c.at)+2)
 assert.deepEqual(b.hits.map(frame),beats)
 assert(b.layers.length<=96&&!b.stage.camera.enabled)
 for(const track of [b.steps,b.targetSteps,b.actors.left.cues,b.actors.right.cues]){
  let last=-1
  for(const k of track){
   assert(k.at>last&&k.at<=b.duration,id+' 动作关键帧顺序')
   last=k.at
  }
 }
 const actor=f=>busStep(b.steps,f/30),target=f=>busStep(b.targetSteps,f/30)
 // 两端真正接触时应已切换到目标脚点。接触距离不随战场起始间距变化。
 for(const [n,f] of beats.entries()){
  const a=actor(f),v=target(f),gap=(v.x-a.x)*a.face
  assert.equal(a.reach,1,id+' 命中位置仍受出发点影响')
  assert.equal(a.face,dirs[index][n],id+' 出刀朝向')
  assert(gap>=60&&gap<=150,id+' 接触距离 '+gap)
  assert(sounds.includes(f)&&b.actors.right.cues.some(c=>c.action==='hurt'&&frame(c.at)===f),id+' 声画不同步')
 }
 for(const [j,step] of b.steps.entries()){
  if(!step.snap)continue
  const prev=b.steps[j-1],before=actor(frame(step.at)-.25)
  assert.deepEqual([before.reach,before.x,before.y],[prev.reach,prev.x,prev.y],id+' 瞬移前滑步')
 }
 assert.equal(b.targetSteps.at(-1).y,0)
 if(id===887404)for(const f of [36,43,50,56,64]){
  assert(sounds.includes(f)&&actor(f).x===-127&&actor(f).reach===1)
  assert(target(f+1).x>target(f).x&&target(f+3).x<0,'连刺未跟随刀声回弹')
 }
 if(id===887403||id===887405){
  const release=id===887403?42:107,dir=id===887403?-1:1
  if(id===887405){
   assert.equal(release-beats.at(-1),13,'闭嘴踢中到蹬出应相隔 13 帧')
   assert.equal(sounds.at(-1),release,'二次发力和踢飞音同步')
   assert.equal(frame(b.duration),150,'闭嘴收招')
   assert(b.layers.some(l=>l.asset==='vg-kick'&&frame(l.start)===release),'二次冲击')
   assert(b.targetSteps.some(k=>frame(k.at)===121&&k.y===0)&&Math.abs(target(121).y)<1e-6,'落地')
   assert(target(120).y>0&&target(123).y>0,'先落地再回弹')
  }
  assert(Math.abs(target(release-1).x-target(release-4).x)<12,'蓄力时提前击飞')
  assert((target(release+3).x-target(release-1).x)*dir>90,'蹬出方向或力度异常')
 }
 console.log(b.name,frame(b.duration)+' 帧，'+beats.length+' 次命中，'+b.layers.length+' 层，声画与脚点通过')
}
