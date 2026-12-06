import path from 'node:path';
import {readdir,readFile} from 'node:fs/promises';
import {createHash} from 'node:crypto';
import {blankProject} from './animation.mjs';
import {lucioFramesPerSecond,lucioReferenceFps,lucioPlaybackRate,lucioHeight} from './lucio-preview.mjs';
export {lucioFramesPerSecond};

export const lucioSkill = id => /^88530[1-6]$/.test(id);
const modelId = 'lucio-editor-model';
const targetId = 'lucio-editor-target';
const allyId = 'lucio-editor-ally';
const readJson = async file => JSON.parse((await readFile(file,'utf8')).replace(/^\uFEFF/,''));
const definitionAt = root => readJson(path.join(root,'resource','lucio-shows.json'));

export async function readLucioProject(root,id) {
  const {shows,reaction}=await definitionAt(root);
  const show=shows.find(entry=>String(entry.id)===id);
  if(!show)return null;
  const project=blankProject();
  project.name=show.name;
  project.model=modelId;
  project.rightModel=id==='885306'?allyId:targetId;
  project.lucio={...show,reaction,playbackRate:lucioPlaybackRate};
  const fps=lucioFramesPerSecond(project.lucio);
  project.stage={background:'#3c353a',grid:false};
  const [first,...rest]=show.poses.map(([frame,pose,facing])=>({
    at:frame/fps,action:'lucio_pose_'+pose,flip:(facing??(id==='885306'&&frame>0&&pose==='move'?-1:1))>0
  }));
  if(rest.at(-1)?.action!=='lucio_pose_idle')rest.push({at:show.length/fps,action:'lucio_pose_idle'});
  Object.assign(project.actors.left,first,{cues:rest,offsetX:project.rightModel?-34:0});
  Object.assign(project.actors.right,{flip:false,offsetX:-102,cues:show.contacts.map(([frame],index)=>({
    at:frame/fps,action:'hurt',hold:(Math.min(10,(show.contacts[index+1]?.[0]??Infinity)-frame))/fps
  }))});
  return project;
}

export async function lucioMaterials(root) {
  const {poses}=await definitionAt(root);
  const texture=path.join(root,'Project_Depersonal','Assets','Resources','Texture');
  const source=path.join(texture,'Charator','lucio_partner_model');
  const target=path.join(texture,'Charator','valenna_test_model');
  const effects=path.join(texture,'Effect');
  const sourceLabel='boss战 瓦伦希娜 · 卢西奥分镜';
  const media=new Map(),assets=[];
  const url = file => {
    const id=createHash('sha256').update(file).digest('hex').slice(0,20);
    media.set(id,file);
    return '/media/'+id;
  };
  const pngs=async folder=>(await readdir(folder)).filter(file=>file.endsWith('.png')).sort()
    .map(file=>url(path.join(folder,file)));
  const motion = filename => ({frames:[url(filename)],fps:lucioReferenceFps,loop:true});
  const feet={};
  const clips=Object.fromEntries(Object.entries(poses).map(([pose,[x,y]])=>{
    const key='lucio_pose_'+pose;
    const clip=motion(path.join(source,key+'.png'));
    feet[clip.frames[0]]={x,y};
    return [key,clip];
  }));
  const config=await readJson(path.join(texture,'..','Config','Game','RoleModel','lucio_partner_model.txt'));
  for(const [key,pose] of [['idle','idle'],['lucio_duel_ready','skill3_3']]){
    const clip=config.Data.value.AnimationList.find(entry=>entry.Key===key);
    if(!clip?.SpriteDatas?.length)continue;
    const [x,y]=poses[pose];
    const frames=clip.SpriteDatas.map(frame=>{
      const image=url(path.join(source,frame.AnimSprite.Key+'.png'));
      feet[image]={x,y};
      return image;
    });
    const times=clip.SpriteDatas.map(frame=>frame.ShowCount*clip.IntervalTime);
    clips[key]={frames,times,loop:clip.IsLoop};
  }
  clips.lucio_pose_idle=clips.idle??clips.lucio_pose_idle;
  assets.push({kind:'model',id:modelId,label:'卢西奥（分镜）',source:sourceLabel,...clips.lucio_pose_idle,
    clips,feet,pixelScale:lucioHeight/(.81*550)});

  const idleFile='valenna_pose_idle.png',hurtFile='valenna_pose_hurt.png';
  const idle=motion(path.join(target,idleFile)), hurt=motion(path.join(target,hurtFile));
  const pivots=await readJson(path.join(target,'pose-pivots.json'));
  const bystander={kind:'model',source:sourceLabel,...idle,clips:{hurt},
    feet:{[idle.frames[0]]:pivots[idleFile],[hurt.frames[0]]:pivots[hurtFile]},heightScale:lucioHeight/184};
  assets.push({...bystander,id:targetId,label:'受击靶（分镜）',tint:'#7e6d79'},
    {...bystander,id:allyId,label:'受保护的同伴（分镜）'});

  const sequence = name => pngs(path.join(effects,name,'idle'));
  const peak=await sequence('valenna_peak_sweep');
  const [base,...extra]=await Promise.all([sequence('valenna_arc_preview'),...[
    'valenna_companion_sweep','valenna_cutting_wind','valenna_gun_wake','valenna_shot',
    'valenna_aim_charge','valenna_impact_fx','valenna_parry_fx'
  ].map(sequence)]);
  const sheets=Object.fromEntries(['blade','companion','wind','wake','shot','aim','impact','parry']
    .map((key,index)=>[key,[peak.concat(base.slice(peak.length)),...extra][index]]));
  const labels={blade:'流动刃面',companion:'错时副刃',wind:'前冲剑风',wake:'平剑余线',shot:'剑尖刺线',
    aim:'起步金丝',impact:'命中星屑',parry:'格挡光',flare:'闪光',streak:'亮线',hit_line:'切痕'};
  for(const [key,label] of Object.entries(labels)){
    const frames=sheets[key]??[url(path.join(effects,'valenna_vfx','valenna_'+key+'.png'))];
    assets.push({id:'lucio-fx-'+key,kind:'effect',label,source:sourceLabel,frames,fps:lucioReferenceFps,loop:false});
  }
  return {assets,media};
}
