import {anchors, anchorLabels, width, height, drawLayer, frameAt, previewDuration, pose} from './animation.mjs';
import {lucioFramesPerSecond, lucioHeight, lucioMotion, drawLucioEchoes, drawLucioEffects} from './lucio-preview.mjs';

export const sides = ['left','right'];
export const sideLabel = {left:'左侧',right:'右侧',center:'画面中央'};
export const actionLabel = {hidden:'离开画面',idle:'待机',battle_idle:'战斗待机',sp_idle:'特殊待机',guard:'架势',
  attack:'攻击',shoot:'射击',cast:'施法',hurt:'受击',gethit:'受击（命中）',dodge:'闪避',death:'倒地',
  walk:'行走',move:'移动',run:'奔跑',prayer:'祈祷',windup:'起手',strike:'出招',aim:'瞄准',
  valenna_draw:'握柄起手',valenna_dash:'近身',valenna_rise:'挑斩',valenna_crosscut:'横斩',
  valenna_cut_crosscut:'切割攻击·首斩',
  valenna_cut_approach:'切割攻击·握柄后近身',
  valenna_rabbit_sweep:'解兔·低身扫斩',valenna_deer_sweep:'解鹿·低位收尾',
  valenna_elephant_sweep:'解象·横扫收势',valenna_finish_thrust:'处置·立身突刺',
  valenna_orbit:'旋斩',valenna_thrust:'突刺',valenna_guard:'预知拦击',valenna_muzzle:'枪刃',
  valenna_point_recoil:'尖端打击·后仰突刺',valenna_cut_recover:'切割攻击·挑斩收势',
  valenna_thrust_recover:'突刺·撤刃回握',valenna_deer_recover:'解鹿·扫斩收势',
  valenna_finish_recover:'处置·收枪',
  valenna_volley:'枪刃连闪',valenna_recover:'收招',valenna_finish_draw:'处置·背身起手',
  valenna_finish_turn:'处置·旋身起斩',valenna_finish_sweep:'处置·连斩',valenna_finish_low:'处置·低位扫斩',
  valenna_finish_volley:'处置·开火',
  valenna_cut_rise:'挑斩',valenna_thrust_brace:'蓄势',valenna_point_pass:'穿身末刺',
  valenna_rabbit_open:'起刀',valenna_rabbit_brace:'回身蓄势',valenna_rabbit_pass:'穿身收刀',
  valenna_deer_open:'起刀',valenna_deer_first_sweep:'首轮横斩',valenna_deer_raise:'提刀',
  valenna_deer_spin:'转刀',valenna_bullet_thrust:'起手突刺',valenna_bullet_double:'连续突刺',
  valenna_bullet_recoil:'后仰回撤',valenna_bullet_shot:'枪刃直闪',valenna_bullet_pass:'穿身长刺',
  valenna_dive_recover:'撤刃回位',valenna_elephant_prepare:'近身架势',valenna_elephant_thrust:'突刺',
  valenna_elephant_volley:'枪刃连闪',valenna_elephant_first_sweep:'回身横斩',valenna_elephant_spin:'转刀',
  valenna_elephant_hold:'末斩收势',valenna_finish_turn_slash:'回身斩',valenna_finish_raise:'提刀',
  valenna_finish_spin:'回旋斩',valenna_finish_brace:'回身举铳',valenna_finish_insert:'平剑刺入',
  valenna_finish_pin:'抵住蓄光',valenna_prescience_dodge:'预知闪避'};
for(const id of [885121,885124,885125,885126,885127,885128])actionLabel['valenna_draw_'+id]='眼、鞘起光';
Object.assign(actionLabel,{lucio_pose_idle:'站姿',lucio_pose_move:'冲步',lucio_pose_gud:'架刀',lucio_duel_ready:'解鹿蓄势'});

export const modelFor = (project,side) => side==='right' ? project.rightModel : project.model;
Object.assign(actionLabel,{
  vg_run:'冲步',vg_pull:'屈臂收剑',vg_thrust:'直刺',vg_sting:'贯刺残影',vg_stab:'短刺',vg_point:'平举剑尖',
  vg_reverse:'反手压剑',vg_trail:'回身挑刃',vg_recoil:'反手收势',vg_draw:'垂剑',vg_set:'横持蓄势',
  vg_break:'折刃回切',vg_high:'高举短剑',vg_edge:'斜向斩',vg_waist:'收至腰侧',vg_lift:'扬刃',
  vg_lunge:'踏步穿刺',vg_rush:'突刺前冲',vg_brace:'俯身蓄力',vg_wind:'起脚',vg_boot:'踢击定势',
  vg_heel:'踢出',vg_raise:'举剑过顶',vg_sink:'压身回斩',vg_dive:'下沉突进'
});
export const actorClip = (model, action) => Object.hasOwn(model?.clips??{},action) ? model.clips[action] : model;
export const actorCues = actor => [actor,...(actor.cues??[])];

export function readCameraKeys(keys) {
  if (!Array.isArray(keys) || !keys.length || keys.length > 600) return [];
  const clean = [];
  for (const key of keys) {
    if (!key || ![key.at,key.zoom,key.x,key.y].every(Number.isFinite) ||
        key.at < 0 || key.at > 60 || key.zoom < .25 || key.zoom > 4 ||
        Math.abs(key.x) > width*4 || Math.abs(key.y) > height*4 ||
        (clean.length && key.at <= clean.at(-1).at)) return [];
    const {at,zoom,x,y,focus}=key;
    if(focus!==undefined&&(!Number.isFinite(focus)||focus<0||focus>1))return [];
    clean.push(focus===undefined?{at,zoom,x,y}:{at,zoom,x,y,focus});
  }
  return clean;
}

function cameraAt(keys, time) {
  const after = keys.findIndex(key => key.at >= time);
  if (after === -1) return keys.at(-1);
  if (after === 0) return keys[0];
  const a = keys[after-1], b = keys[after];
  let t = (time-a.at)/(b.at-a.at);
  if(a.focus!==undefined&&b.focus!==undefined){
    t=t*t*(3-2*t);
    return {zoom:a.zoom+(b.zoom-a.zoom)*t,x:0,y:0,focus:a.focus+(b.focus-a.focus)*t};
  }
  return {zoom:a.zoom+(b.zoom-a.zoom)*t,x:a.x+(b.x-a.x)*t,y:a.y+(b.y-a.y)*t};
}

function frameSkill(context,project,key,time,positions,layouts,extraTargets){
  const side=layouts.left||!layouts.right?'left':'right';
  const other=side==='left'?'right':'left';
  const source=positions[side].body;
  let target=positions[other].body;
  if(extraTargets.length){
    const group=[positions[other].feet,...extraTargets];
    target={
      x:group.reduce((sum,feet)=>sum+feet.x,0)/group.length,
      y:group.reduce((sum,feet)=>sum+feet.y,0)/group.length-lucioHeight*.49
    };
  }else{
    const shadow=project.layers.find(layer=>layer.name==='靶点投影'&&time>=layer.start&&time<layer.start+layer.duration);
    if(shadow){
      const foot=pose(shadow,time,positions[shadow.side??'center']);
      if(foot)target={x:foot.x,y:foot.y-(anchors.feet.y-anchors.body.y)};
    }
  }
  const zoom=extraTargets.length?Math.min(key.zoom,1.28):key.zoom;
  const pan=Math.min((zoom-1)/.26,1)*.84;
  const x=source.x+(target.x-source.x)*key.focus;
  const y=source.y+(target.y-source.y)*key.focus;
  const dx=width*.5-x,dy=height*.5-y;
  context.transform(zoom,0,0,zoom,(1-zoom)*width*.5+zoom*pan*dx,(1-zoom)*height*.5+zoom*pan*dy);
}

export function readFracture(value) {
  if(!value)return undefined;
  const {start,peak,end,from,to,slide,gap}=value;
  const isPoint=point=>Array.isArray(point)&&point.length===2&&point.every(Number.isFinite)&&
    Math.abs(point[0])<=width*4&&Math.abs(point[1])<=height*4;
  if(![start,peak,end,slide,gap].every(Number.isFinite)||start<0||start>=peak||peak>=end||end>60||
     Math.abs(slide)>96||gap<0||gap>96||!isPoint(from)||!isPoint(to)||
     Math.hypot(to[0]-from[0],to[1]-from[1])<.01)return undefined;
  return {start,peak,end,from:from.slice(),to:to.slice(),slide,gap};
}

let fractureBuffer;
function clipFractureViewport(context,viewport,x,y){
  const ax=viewport.a*width,ay=viewport.b*width;
  const bx=viewport.c*height,by=viewport.d*height;
  context.beginPath();
  context.moveTo(x,y);
  context.lineTo(x+ax,y+ay);
  context.lineTo(x+ax+bx,y+ay+by);
  context.lineTo(x+bx,y+by);
  context.closePath();
  context.clip();
}

function fractureHalf(context,bitmap,left,top,x,y,alongX,alongY,dx,dy,side){
  x+=dx;y+=dy;
  const acrossX=-alongY*side,acrossY=alongX*side;
  context.save();
  context.beginPath();
  context.moveTo(x-alongX,y-alongY);
  context.lineTo(x+alongX,y+alongY);
  context.lineTo(x+alongX+acrossX,y+alongY+acrossY);
  context.lineTo(x-alongX+acrossX,y-alongY+acrossY);
  context.closePath();
  context.clip();
  context.drawImage(bitmap,left+dx,top+dy);
  context.restore();
}

function drawFracture(context,fracture,time,viewport){
  const {start,peak,end,from,to,slide,gap}=fracture;
  const part=time<=peak?(time-start)/(peak-start):(end-time)/(end-peak);
  const strength=part*part*(3-2*part)*.5;
  const transform=context.getTransform();
  const wx=to[0]-from[0],wy=to[1]-from[1];
  const length=Math.hypot(wx,wy);
  const x=transform.a*from[0]+transform.c*from[1]+transform.e;
  const y=transform.b*from[0]+transform.d*from[1]+transform.f;
  const tx=transform.a*wx+transform.c*wy,ty=transform.b*wx+transform.d*wy;
  const dx=strength*(tx*slide+(transform.c*wx-transform.a*wy)*gap)/length;
  const dy=strength*(ty*slide+(transform.d*wx-transform.b*wy)*gap)/length;
  if(Math.hypot(dx,dy)<.12)return;

  const canvas=context.canvas;
  const ax=viewport.a*width,ay=viewport.b*width,bx=viewport.c*height,by=viewport.d*height;
  const left=Math.max(0,Math.floor(viewport.e+Math.min(0,ax)+Math.min(0,bx)));
  const top=Math.max(0,Math.floor(viewport.f+Math.min(0,ay)+Math.min(0,by)));
  const right=Math.min(canvas.width,Math.ceil(viewport.e+Math.max(0,ax)+Math.max(0,bx)));
  const bottom=Math.min(canvas.height,Math.ceil(viewport.f+Math.max(0,ay)+Math.max(0,by)));
  const w=right-left,h=bottom-top;
  if(w<=0||h<=0)return;
  fractureBuffer??=canvas.ownerDocument.createElement('canvas').getContext('2d');
  const bitmap=fractureBuffer.canvas;
  if(bitmap.width!==w||bitmap.height!==h){
    bitmap.width=w;
    bitmap.height=h;
  }
  fractureBuffer.clearRect(0,0,w,h);
  fractureBuffer.save();
  clipFractureViewport(fractureBuffer,viewport,viewport.e-left,viewport.f-top);
  fractureBuffer.drawImage(canvas,left,top,w,h,0,0,w,h);
  fractureBuffer.restore();

  const extent=(Math.hypot(canvas.width,canvas.height)+Math.hypot(x,y)+Math.hypot(dx,dy)+2)/Math.hypot(tx,ty);
  const alongX=tx*extent,alongY=ty*extent;
  context.save();
  context.setTransform(1,0,0,1,0,0);
  clipFractureViewport(context,viewport,viewport.e,viewport.f);
  context.globalCompositeOperation='source-over';
  context.imageSmoothingEnabled=false;
  if(gap>0){
    context.fillStyle='#0b0810';
    context.beginPath();
    context.moveTo(x-alongX-dx,y-alongY-dy);
    context.lineTo(x+alongX-dx,y+alongY-dy);
    context.lineTo(x+alongX+dx,y+alongY+dy);
    context.lineTo(x-alongX+dx,y-alongY+dy);
    context.closePath();
    context.fill();
  }
  fractureHalf(context,bitmap,left,top,x,y,alongX,alongY,-dx,-dy,-1);
  fractureHalf(context,bitmap,left,top,x,y,alongX,alongY,dx,dy,1);
  context.restore();
}

export function clipDuration(clip) {
  if(!clip?.frames?.length)return 0;
  return clip.times?.length===clip.frames.length ? clip.times.reduce((sum,hold)=>sum+hold,0) :
    clip.frames.length/(clip.fps||10);
}

export function stageAnchors(project, side) {
  if(side!=='left'&&side!=='right')return anchors;
  const dx=(side==='right' ? 156 : (project.rightModel ? -156 : 0))+(project.actors[side].offsetX??0);
  const rise=project.actors[side].rise;
  return Object.fromEntries(Object.entries(anchors).map(([name,point])=>
    [name,{x:point.x+dx,y:point.y-rise}]));
}

export function sceneDuration(project, assetFor) {
  const fractureEnd=project.stage?.fracture?.end??0;
  if(project.lucio)return Math.max(fractureEnd,project.lucio.length/lucioFramesPerSecond(project.lucio),...project.layers.map(layer=>layer.start+layer.duration));
  let length=Math.max(project.duration??0,project.targetSteps?.at(-1)?.at??0,fractureEnd,previewDuration(project,assetFor(project.model)));
  for(const side of sides){
    const model=assetFor(modelFor(project,side));
    if(!model)continue;
    const actor=project.actors[side];
    const cues=actorCues(actor).slice().sort((a,b)=>a.at-b.at);
    for(const [index,cue] of cues.entries()){
      if(cue===actor&&cue.action==='idle')continue;
      const resting=cue.action==='idle'||cue.action==='hidden'||(cue!==actor&&cue.action==='battle_idle');
      const duration=resting?0:cue.hold??clipDuration(actorClip(model,cue.action));
      length=Math.max(length,Math.min(cue.at+duration,cues[index+1]?.at??Infinity));
    }
    if(!project.layers.length&&actor.action==='idle')length=Math.max(length,clipDuration(model));
  }
  return length;
}

export function actorPoseAt(actor,time) {
  let cue=actor, at=actor.action==='idle'?0:actor.at;
  for(const next of actor.cues??[]){
    if(next.at<=time+1e-8&&(at>time||next.at>=at)){cue=next;at=next.at;}
  }
  if(cue.hold!==undefined&&time-at>=cue.hold)return {...actor,action:'idle',at:0};
  return {...cue,at};
}

export function actorFrame(model, actor, time, idleTime, pose=actorPoseAt(actor,time)) {
  if(!model)return null;
  const {action,at}=pose;
  if(action==='hidden')return null;
  const clip=actorClip(model,action);
  const elapsed=time-at;
  if(action==='idle'||clip===model||elapsed<0)return frameAt(model,idleTime);
  if(clip.loop!==false||elapsed<clipDuration(clip)||action==='death')return frameAt(clip,elapsed);
  return frameAt(model,idleTime);
}

export function sampleTimes(project, time, length) {
  const points=[0,time,length,...(project.hits??[])];
  for(const side of sides){
    if(!modelFor(project,side))continue;
    for(const cue of actorCues(project.actors[side]))
      if(cue.action!=='idle')points.push(cue.at,cue.at+.14);
  }
  for(const layer of project.layers.slice(0,3))points.push(layer.start+layer.duration*.25);
  for(const [frame] of project.lucio?.contacts??[])points.push(frame/lucioFramesPerSecond(project.lucio));
  for(const t of [.25,.5,.75])if(points.length<8)points.push(length*t);
  const unique=[...new Set(points.map(t=>Math.round(Math.min(length,Math.max(0,t))*100)/100))].sort((a,b)=>a-b);
  if(unique.length<=8)return unique;
  return unique.filter((_,index)=>Array.from({length:8},(_,i)=>Math.round(i*(unique.length-1)/7)).includes(index));
}

// 框架轨道的坐标以双方脚点为基准。与 CombatClip.Sample 共用时间容差。
export function busStep(steps,t) {
  let a={at:0,x:0,y:0,reach:0,face:1};
  for(const b of steps) {
    if(b.at<=t+.00001){a=b;continue;}
    const u=b.snap?0:Math.max(0,Math.min(1,(t-a.at)/(b.at-a.at)));
    const f=u*u*(3-2*u);
    const between=k=>a[k]+(b[k]-a[k])*f;
    return {...a,reach:(a.reach??0)+((b.reach??0)-(a.reach??0))*f,x:between('x'),y:between('y')};
  }
  return a;
}

export function scenePlacements(project,time,idleTime,{assetFor,layoutActor}) {
  const positions=Object.fromEntries([...sides,'center'].map(side=>[side,stageAnchors(project,side)]));
  const layouts={};
  let motion;
  const step=!project.lucio && project.steps?.length ? busStep(project.steps,time) : null;
  if(step){
    const dx=(positions.right.feet.x-positions.left.feet.x)*step.reach+step.x;
    for(const point of Object.values(positions.left)){point.x+=dx;point.y-=step.y;}
  }
  // 先按起始站位解算出招方，随后单独移动目标，避免击退把攻击者一起带走。
  if(!project.lucio && project.targetSteps?.length){
    const target=busStep(project.targetSteps,time);
    for(const p of Object.values(positions.right)){p.x+=target.x;p.y-=target.y;}
  }
  if(project.lucio){
    const models=sides.map(side=>assetFor(modelFor(project,side)));
    const standing=sides.map((side,i)=>layoutActor?.(models[i],{...project.actors[side],action:'idle',cues:[]},positions[side].feet,0,0));
    motion=lucioMotion(project,positions,standing[0]?.w??lucioHeight*.83,standing[1]?.w??lucioHeight*.83);
    const frame=Math.min(project.lucio.length,time*lucioFramesPerSecond(project.lucio)+1e-7);
    const feet=[motion.sourceAt(frame),motion.targetAt(frame)];
    for(const [i,side] of sides.entries()){
      const point=feet[i];
      positions[side]={feet:point,body:{x:point.x,y:point.y-lucioHeight*.49},head:{x:point.x,y:point.y-lucioHeight}};
    }
  }
  if(layoutActor)for(const side of sides){
    const model=modelFor(project,side);
    if(!model)continue;
    const flip=motion?(side==='left'?motion.facingAt(time*lucioFramesPerSecond(project.lucio))>0:
      project.actors[side].flip!==(motion.direction<0)):undefined;
    let actor=project.actors[side];
    if(side==='left'&&step?.action)actor={...actor,action:step.action,at:step.at,cues:[]};
    const facing=side==='left'&&step ? actor.flip!==(step.face<0) : flip;
    const layout=layoutActor(assetFor(model),actor,positions[side].feet,time,idleTime,facing);
    layouts[side]=layout;
    if(layout)Object.assign(positions[side],layout.points);
  }
  return {positions,layouts,motion};
}

let previousCaption='',captionLines=[],captionHalfWidth=0;
function drawCaption(context,text,head){
  const lineHeight=18,limit=248;
  context.save();
  context.font='bold 15px "Microsoft YaHei", sans-serif';
  if(previousCaption!==text){
    previousCaption=text;
    captionLines=[];
    for(const paragraph of text.split(/\r?\n/)){
      let line='';
      for(const char of paragraph){
        if(line&&context.measureText(line+char).width>limit){captionLines.push(line);line='';}
        line+=char;
      }
      captionLines.push(line);
    }
    captionHalfWidth=Math.max(...captionLines.map(line=>context.measureText(line).width))/2;
  }
  const x=Math.max(captionHalfWidth+5,Math.min(width-captionHalfWidth-5,head.x));
  const top=Math.max(5,head.y-12-captionLines.length*lineHeight);
  context.textAlign='center';context.textBaseline='top';context.lineJoin='round';
  context.lineWidth=3;context.strokeStyle='#342719';context.fillStyle='#ffe2a0';
  captionLines.forEach((line,i)=>{
    context.strokeText(line,x,top+i*lineHeight);context.fillText(line,x,top+i*lineHeight);
  });
  context.restore();
}

export function drawScene(context,project,time,idleTime,{assetFor,imageFor,drawActor,layoutActor,guides=false,caption=''}) {
  const fracture=project.stage?.fracture;
  const viewport=fracture&&time>fracture.start&&time<fracture.end?context.getTransform():null;
  context.fillStyle=project.stage?.background??'#17201e';
  context.fillRect(0,0,width,height);
  const camera=project.stage?.camera;
  const moving=camera?.enabled!==false && camera?.keys?.length;
  const characters=sides.filter(side=>modelFor(project,side));
  const {positions,layouts,motion}=scenePlacements(project,time,idleTime,{assetFor,layoutActor});
  const frame=motion?time*lucioFramesPerSecond(project.lucio):0;
  const extraTargets=motion?.targetsAt(frame).slice(1)??[];
  if(moving){
    const key=cameraAt(camera.keys,time);
    context.save();
    if(key.focus===undefined)context.transform(key.zoom,0,0,key.zoom,key.x,key.y);
    else if(key.zoom>1)frameSkill(context,project,key,time,positions,layouts,extraTargets);
  }
  const guidesFor=characters.length ? characters : ['center'];
  if(project.stage?.grid!==false){
    context.strokeStyle='#22312c';
    context.beginPath();
    for(let x=0;x<width;x+=40){context.moveTo(x+.5,0);context.lineTo(x+.5,height);}
    for(let y=0;y<height;y+=40){context.moveTo(0,y+.5);context.lineTo(width,y+.5);}
    context.stroke();
    context.strokeStyle='#526b60';
    context.beginPath();
    if(!project.rightModel){context.moveTo(0,positions[guidesFor[0]].feet.y+.5);context.lineTo(width,positions[guidesFor[0]].feet.y+.5);}
    else for(const side of characters){
      const {x,y}=positions[side].feet;
      context.moveTo(x-110,y+.5);context.lineTo(x+110,y+.5);
    }
    context.stroke();
  }
  const paintLayer=layer=>{
    const asset=assetFor(layer.asset);
    const origin=positions[layer.side??'center'];
    if(asset?.grounded&&layer.side==='right'&&project.targetSteps?.length){
      const ground=stageAnchors(project,'right').feet.y;
      drawLayer(context,layer,time,asset,imageFor,{...origin,feet:{x:origin.feet.x,y:ground}});
    }else drawLayer(context,layer,time,asset,imageFor,origin);
  };
  for(const layer of project.layers)if(layer.behind)paintLayer(layer);
  if(motion){
    for(const [side,feet] of [...characters.map(side=>[side,positions[side].feet]),...extraTargets.map(feet=>['right',feet])]){
      context.fillStyle=side==='right'?'#221a20a0':'#231b2370';
      context.beginPath();context.ellipse(feet.x,feet.y,31,5,0,0,2*Math.PI);context.fill();
    }
    drawLucioEchoes(context,project,time,motion,(frame,feet,tint)=>{
      const model=assetFor(project.model),actor=project.actors.left;
      const t=frame/lucioFramesPerSecond(project.lucio);
      const flip=motion.facingAt(frame)>0;
      drawActor(context,model,actor,feet,t,t,layoutActor(model,actor,feet,t,t,flip),tint);
    });
  }
  const actors=characters.map(side=>({side,feet:positions[side].feet,layout:layouts[side]}));
  for(const feet of extraTargets){
    const actor=project.actors.right, model=assetFor(project.rightModel);
    actors.push({side:'right',feet,layout:layoutActor(model,actor,feet,time,idleTime,actor.flip!==(motion.direction<0))});
  }
  for(const {side,feet,layout} of actors.sort((a,b)=>a.feet.y-b.feet.y))
    drawActor(context,assetFor(modelFor(project,side)),project.actors[side],feet,time,idleTime,layout);
  drawLucioEffects(context,project,time,motion,assetFor,imageFor);
  for(const layer of project.layers)if(!layer.behind)paintLayer(layer);
  if(viewport)drawFracture(context,fracture,time,viewport);
  if(caption){
    const speaker=sides.find(side=>layouts[side]);
    if(speaker){
      const eye=layouts[speaker].points.eye;
      drawCaption(context,caption,eye?{x:eye.x,y:eye.y-12}:positions[speaker].head);
    }
  }
  if(guides){
    context.fillStyle='#accab9';
    context.font='12px "Microsoft YaHei", sans-serif';
    for(const side of guidesFor)for(const [key,{x,y}] of Object.entries(positions[side])){
      context.fillRect(x-3,y,7,1);context.fillRect(x,y-3,1,7);
      context.fillText(anchorLabels[key],x+9,y-7);
    }
  }
  if(moving)context.restore();
}
