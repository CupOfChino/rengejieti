import {lucioHeight} from './lucio-preview.mjs';
import path from 'node:path';
import {createHash} from 'node:crypto';
import {readFile} from 'node:fs/promises';

const files = new Map([
  ['885121','切割攻击'], ['885124','尖端打击'], ['885125','解兔'], ['885126','解鹿'],
  ['885127','我很乐意用这颗子弹将你洞穿'], ['885128','解象'], ['885129','处置'], ['885130','预知']
]);

export async function readSkillProject(directory,id) {
  if(!files.has(id))return null;
  const read = async name => JSON.parse((await readFile(path.join(directory,id+'-'+name+'.vfx.json'),'utf8')).replace(/^\uFEFF/,''));
  if(id!=='885129')return read(files.get(id));
  const [front,back]=await Promise.all([read('处置'),read('处置-回身开火')]);
  const left=front.actors.left, right=back.actors.right;
  const thrust=left.cues.find(cue=>cue.action==='valenna_finish_thrust');
  const recover=right.cues.find(cue=>cue.action==='valenna_finish_recover');
  if(!thrust||!recover)throw new Error('处置工程缺少穿身或收枪动作');
  // 与 StrikeProfiles 及 PlayExecutionFinish 对齐：突刺预备 4 帧、定姿 12 帧、回身前风 2 帧。
  const turn=thrust.at+(4+12+2)/30;
  const returned=turn+recover.at+0.33+0.10; // ReturnTime 与 ReturnAfterglow，与其余整招的回待机点一致。
  const imports=new Map((front.imported??[]).map(asset=>[asset.id,asset]));
  const backIds=new Map();
  for(const asset of back.imported??[]){
    const id='import-finale-'+asset.id.slice('import-'.length);
    imports.set(id,{...asset,id});
    backIds.set(asset.id,id);
  }
  const frontShadow=front.layers.find(layer=>layer.asset==='import-shadow');
  const backShadow=back.layers.find(layer=>layer.asset==='import-shadow');
  if(!frontShadow||!backShadow)throw new Error('处置工程缺少靶点');
  const alignShadow=frontShadow.x-backShadow.x-312; // 两个标准站位相距 312px。
  left.cues.push({at:turn,action:'hidden'},{at:returned,action:'battle_idle'});
  front.actors.right={...right,offsetX:alignShadow,action:'hidden',at:0,cues:[
    {at:turn,action:right.action},...right.cues.map(cue=>({...cue,at:turn+cue.at})),
    {at:returned,action:'hidden'}
  ]};
  for(const layer of front.layers){
    if(layer.start===0&&['import-shadow','import-hunt-glow','import-hunt-swords'].includes(layer.asset))
      layer.duration=turn;
  }
  front.layers.push(...back.layers.map(layer=>({...layer,start:turn+layer.start,asset:backIds.get(layer.asset)??layer.asset})));
  front.rightModel=back.rightModel;
  front.name='处置';
  front.imported=[...imports.values()];
  front.audioCues=[...(front.audioCues??[]),...(back.audioCues??[]).map(cue=>({...cue,at:turn+cue.at}))];
  return front;
}

// 仅维护仓库启用。分镜工程使用标准 steps、hits 和独立图层，作者配置不加载本地角色。
export const vergiliusSkill=id=>/^88540[1-5]$/.test(id);
export async function vergiliusMaterials(root){
  const directory=path.join(root,'resource','vfx','vergilius');
  const {poses,effects,mounts,idle}=JSON.parse(await readFile(path.join(directory,'materials.json'),'utf8'));
  const media=new Map(),assets=[];
  const source='boss战 瓦伦希娜 · 维吉里乌斯';
  const url=file=>{
    const hash=createHash('sha256').update(file).digest('hex').slice(0,20);
    media.set(hash,file);
    return '/media/'+hash;
  };
  const clips={},feet={};
  const valid=key=>/^[a-z][a-z0-9-]{0,32}$/.test(key);
  for(const [name,[x,y]] of Object.entries(poses)){
    if(!valid(name)||![x,y].every(Number.isFinite))throw Error('无效的维吉里乌斯姿势');
    const link=url(path.join(directory,'poses',name+'.png'));
    feet[link]={x,y,mount:mounts?.[name]};
    clips[name==='idle'?'idle':'vg_'+name]={frames:[link],fps:30,loop:true};
  }
  if(idle?.offsets?.length){
    const first=clips.idle.frames[0], pivot=feet[first];
    const frames=idle.offsets.map((shift,i)=>{
      if(i===0)return first;
      const frame=url(path.join(directory,'poses','idle-'+String(i).padStart(2,'0')+'.png'));
      const [bx,by,angle]=mounts.idle.blade;
      feet[frame]={...pivot,mount:{blade:[bx,by+shift,angle]}};
      return frame;
    });
    clips.idle={frames,fps:1/idle.interval,loop:true};
  }
  assets.push({id:'vergilius-editor-model',attachment:'vg-heart',restAfterSkill:true,kind:'model',label:'维吉里乌斯（常态）',source,
    // 沿用师徒分镜身高，以待机脚点决定全套动作的缩放。
    clips,feet,pixelScale:lucioHeight/poses.idle[1],...clips.idle});
  function sequence(key,label,count,fps,frame,loop=false){
    if(!valid(key)||!Number.isInteger(count)||count<1||count>96)throw Error('无效的维吉里乌斯图层');
    assets.push({id:'vg-'+key,kind:'effect',label,source,fps,loop,frames:Array.from({length:count},(_,i)=>url(frame(i)))});
  }
  for(const [key,[label,n,fps]] of Object.entries(effects)){
    sequence(key,label,n,fps,i=>path.join(directory,'fx',key+'-'+i+'.png'));
  }
  sequence('dagger','短刀 · 独立武器',1,1,()=>path.join(root,'resource','维吉里乌斯','维吉里乌斯短刀.png'));
  assets.find(a=>a.id==='vg-shadow').grounded=true;
  const heart=path.join(root,'..','自定义心','归档','旧版心焰','ExtraAnim');
  sequence('heart','心 · 金色辉光',20,18,i=>path.join(heart,'xin_glow_'+String(i+1).padStart(2,'0')+'.png'),true);
  return {media,assets};
}
