// 在模组目录运行 node tools/vergilius-ego/check.mjs。只读工程和素材，不启动浏览器。
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
import {materials} from '../materials.cjs';
import {actorFrame,scenePlacements} from '../../../../tools/vfx-editor/scene.mjs';
import {reels,filename,audioCues} from './sound.mjs';
import {bloodArt} from './blood-art.mjs';

const mod=fileURLToPath(new URL('../../',import.meta.url));
const dir=process.argv[2]?path.resolve(process.argv[2]):path.join(mod,'分镜工程/维吉里乌斯二阶段');
const {media,assets}=await materials(mod);
const byId=new Map(assets.map(a=>[a.id,a]));
const model=byId.get('vergilius-editor-model');
const {defs}=bloodArt();
function png(url){
  const file=media.get(url.slice('/media/'.length));
  assert(file,'未登记资源 '+url);
  const data=fs.readFileSync(file);
  assert.equal(data.subarray(0,8).toString('hex'),'89504e470d0a1a0a',file);
  assert.equal(data.toString('ascii',data.length-8,data.length-4),'IEND',file);
  return [data.readUInt32BE(16),data.readUInt32BE(20)];
}

const poses=Object.keys(model.clips).filter(id=>id.startsWith('vg_ego-'));
for(const id of poses){
  const url=model.clips[id].frames[0],{x,y}=model.feet[url], [w,h]=png(url);
  assert(x>=0&&x<=w&&y>=0&&y<=h,'脚点越界 '+id);
}
const expected=new Set();
let frames=0;
for(const [key,[label,n,w,h]] of Object.entries(defs)){
  const id='vg-ego-'+key,asset=byId.get(id);
  // 害虫素材仍可从编辑器选用，但不属于维吉里乌斯。
  if(key!=='stars')expected.add(id);
  assert.equal(asset?.label,label,id);
  assert.equal(asset.frames.length,n,id);
  for(const frame of asset.frames)assert.deepEqual(png(frame),[w,h],id);
  frames+=n;
}
const files=fs.readdirSync(dir).filter(f=>f.endsWith('.vfx.json')).sort();
assert.equal(files.length,4);
for(const [i,file] of files.entries()){
  const board=JSON.parse(fs.readFileSync(path.join(dir,file),'utf8'));
  const {duration,hits,layers,steps,targetSteps,actors:{left,right}}=board;
  assert(file.startsWith('0'+(i+1)+'-')&&file.endsWith('-'+board.name.split(' · ').at(-1)+'.vfx.json'),file);
  assert.equal(board.model,model.id);
  assert.equal(board.stage.camera.enabled,false);
  assert(duration>0&&duration<=8&&layers.length<=96&&left.cues.length<=32&&right.cues.length<=32,file);
  assert.equal(hits.length,[3,3,3,5][i]);
  const summoning=left.cues.filter(c=>/^vg_ego-(palm|cast|cast-b)$/.test(c.action));
  assert.equal(summoning.length>0,i===3,file+' 空手召雨仅属于葬礼');
  assert(!layers.some(l=>l.name.includes('交锋')),file+' 不应重放拼点');
  const reel=reels[i];
  assert.equal(Math.round(duration*30),reel.to-reel.from);
  assert.deepEqual(hits.map(t=>Math.round(t*30)+reel.from),reel.hits);
  const expectedCues=audioCues(reel);
  assert.equal(board.audioCues.length,expectedCues.length);
  for(const [idx,c] of board.audioCues.entries()){
    const key=filename(reel.cuts[idx][1]);
    assert.equal(c.sound,expectedCues[idx].sound,key);
    assert.equal(c.at,expectedCues[idx].at,key);
    assert(c.volume>0&&c.speed===1&&c.group===0,key);
    assert.equal(fs.readFileSync(path.join(mod,'resource/sound',key)).toString('ascii',0,4),'OggS',key);
  }
  const spans=key=>layers.filter(l=>l.asset==='vg-ego-'+key).map(l=>[Math.round(l.start*30),Math.round((l.start+l.duration)*30)]);
  const overlaps=(a,b)=>assert(spans(a).some(([s,e])=>spans(b).some(([u,v])=>s<u&&u<e&&e<v)),file+' 缺少衔接 '+a+' → '+b);
  if(i===0)overlaps('cleave','moon');
  if(i===1){
    assert(!left.cues.some(c=>/palm|cast|dive|fold/.test(c.action)),'望血斩持剑牵血');
    overlaps('pool','siphon');overlaps('siphon','pearl');overlaps('pearl','burst');overlaps('burst','spine');
  }
  if(i===2)assert(steps[2].at<hits[0]&&steps[3].at>hits[1],'留刃时只震靶子');
  if(i===3){
    for(const key of ['pool','rise','shower','tide','lances'])assert(layers.some(l=>l.asset==='vg-ego-'+key),key);
    overlaps('pool','rise');overlaps('rise','shower');overlaps('shower','tide');
    // 检查落枪与留刺的实际接帧、位置和前后景，防止在血海起势时清屏或换位。
    const fall=byId.get('vg-ego-shower'),stay=byId.get('vg-ego-lances');
    const bytes=url=>fs.readFileSync(media.get(url.slice('/media/'.length)));
    assert(bytes(fall.frames.at(-1)).equals(bytes(stay.frames[0])),'血刺末帧与留地首帧不一致');
    for(const behind of [true,false]){
      const row=asset=>layers.filter(l=>l.asset===asset.id&&l.behind===behind);
      assert.equal(row(fall).length,1);assert.equal(row(stay).length,1);
      const [a]=row(fall),[b]=row(stay);
      assert(Math.abs(a.start+a.duration-b.start)<.00001,'血刺落地与驻留之间有断帧');
      assert(b.start<=hits[3]&&b.start+b.duration>=hits[4],'血刺应留至末斩');
      for(const key of ['side','anchor','x','y','size','angle','opacity','flipX','flipY','scaleX','scaleY']){
        assert.equal(a[key],b[key],a.name+' 落地后发生变化 '+key);
      }
    }
    assert.deepEqual([163,169,180].map(f=>Math.round(scenePlacements(board,f/30,f/30,{}).positions.left.feet.x)),[656,244,662]);
  }
  for(const track of [left.cues,right.cues,steps,targetSteps,hits.map(at=>({at}))]){
    assert(track.every(({at},j)=>at>=0&&at<=duration&&(!j||at>track[j-1].at)),file+' 时间轴越界或重叠');
  }
  for(const {action} of [left,...left.cues])assert(poses.includes(action),file+' '+action);
  for(const t of [0,1/30])assert.equal(actorFrame(model,left,t,t),model.clips['vg_ego-run'].frames[0]);
  assert.equal(actorFrame(model,left,duration,duration),model.clips['vg_ego-idle'].frames[0]);
  assert(targetSteps.at(-1).x===0&&targetSteps.at(-1).y===0,file+' 靶位未复原');
  // 直接从编辑器的脚点解算检查，避免 reach 与 x 各自不动却选错参考点。
  const foot=f=>{
    const time=+(f/30).toFixed(6);
    return scenePlacements(board,time,time,{}).positions.left.feet;
  };
  assert.equal(steps.length,2*[3,4,2,8][i]+2,file+' 冲刺次数');
  const jumps=steps.filter(s=>s.snap).map(s=>Math.round(s.at*30));
  assert.deepEqual(jumps,[[7,21],[10,16,152],[11,63],[140,161,169,178]][i],file+' 瞬移落点');
  for(let k=1;k<steps.length;k++){
    const a=Math.round(steps[k-1].at*30),b=Math.round(steps[k].at*30);
    const x=foot(a).x,y=foot(b).x;
    if(k%2){
      assert(b-a>=2,file+' 落点未停稳');
      for(let f=a;f<=b;f+=.5)assert.deepEqual(foot(f),foot(a),file+' 停步漂移 '+f);
    }else if(steps[k].snap){
      assert.equal(b-a,1,file+' 瞬移跨帧');
      assert(Math.abs(y-x)>=80,file+' 瞬移距离');
      // 不只采样整帧。以 120 Hz 复查落点前没有被插值出中途姿势。
      for(let f=a+.25;f<b;f+=.25)assert.deepEqual(foot(f),foot(a),file+' 瞬移滑行 '+f);
      assert(spans('rush').some(([s,e])=>s===a&&e>b),file+' 穿身缺残光');
    }else{
      assert(Math.abs(y-x)>=80 && b-a===2,file+' 踏步距离或帧数');
      for(let f=a+.5;f<=b;f+=.5)assert((foot(f).x-foot(f-.5).x)*(y-x)>0,file+' 冲刺反向');
    }
  }
  for(const layer of layers){
    assert(!/攻击害虫|vg-ego-stars/.test(layer.asset+layer.name),file+' 不应播放攻击害虫');
    if(/^vg-ego-(slash|loop|cleave|haze)$/.test(layer.asset)){
      const frame=Math.round(layer.start*30);
      const approaching=jumps.find(j=>j>frame&&j-frame<=2);
      if(approaching){
        const pivot=400+layer.x;
        assert(Math.abs(pivot-foot(frame).x)<Math.abs(pivot-foot(approaching).x),file+' 到位前远端起刃 '+layer.name);
      }
    }
    assert(layer.size<=650&&Math.abs(layer.x)<=400&&Math.abs(layer.y)<=300,layer.name);
    for(const v of [layer.scaleX,layer.scaleY])assert(v>=.25&&v<=2.5,layer.name);
    if(layer.asset==='vg-ego-loop')assert.equal(layer.side,'center','回旋残光应留在出刀点');
    if(layer.asset==='vg-ego-veil')assert(layer.behind,'压暗层不能盖住人物');
    assert(byId.has(layer.asset),file+' '+layer.asset);
    assert(layer.start>=0&&layer.duration>0&&layer.start+layer.duration<=duration+1e-5,layer.name);
    expected.delete(layer.asset);
  }
  console.log(file,duration+' 秒',layers.length+' 层',hits.length+' 段');
}
assert.equal(expected.size,0,'未使用的新增特效 '+[...expected].join('、'));
console.log('校验通过',poses.length+' 个姿势',Object.keys(defs).length+' 组特效',frames+' 帧');
