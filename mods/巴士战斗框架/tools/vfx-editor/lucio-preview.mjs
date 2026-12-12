import {clamp} from './animation.mjs';

export const lucioReferenceFps=30;
export const lucioPlaybackRate=1.25;
// 旧版导出工程以原速保存姿势时间（秒）；缺少倍率时沿用该时基。
export const lucioRate=show=>show?.playbackRate===lucioPlaybackRate?lucioPlaybackRate:1;
export const lucioFramesPerSecond=show=>lucioReferenceFps*lucioRate(show);
export const lucioHeight=148;
const radians=Math.PI/180;
const lerp=(a,b,t)=>a+(b-a)*t;
const smooth=value=>{const t=clamp(value);return t*t*(3-2*t);};
const palette={blade:.68,companion:.56,wind:.56,wake:.52,shot:.48};
const effects=['blade','companion','wind','wake','shot','aim','impact','parry','flare','streak','hit_line'];
export const lucioEffectIds=effects.map(key=>'lucio-fx-'+key);
const gold='#ffde8a',pink='#ffe6de',blue='#75c9ff',red='#ff7563';
const groupLayouts={diagonal:[.54,.32],row:[.54,0],column:[0,.32]};
export const lucioGroupLayout=value=>value===true?'diagonal':Object.hasOwn(groupLayouts,value)?value:'';

function gatheredTargets(origins,center,formation){
  const offsets=origins.map(point=>({x:center.x-point.x,y:center.y-point.y}));
  const finalAmount=formation?.gather.at(-1);
  if(origins.length<2||!formation.minimumGap||finalAmount<=0)return offsets;
  for(const [axis,minimum] of [['x',formation.minimumGap[0]],['y',formation.minimumGap[1]]]){
    if(!Number.isFinite(minimum)||minimum<=0)continue;
    const order=origins.map((point,index)=>({index,original:point[axis],slot:[1,0,2][index]}))
      .sort((a,b)=>a.original-b.original||a.slot-b.slot||a.index-b.index);
    const final=order.map(entry=>(entry.original-center[axis])*(1-finalAmount));
    const separated=[...final];
    for(let i=1;i<separated.length;i++)separated[i]=Math.max(final[i],separated[i-1]+minimum*lucioHeight);
    const mean=separated.reduce((sum,value)=>sum+value,0)/separated.length;
    order.forEach(({index},i)=>{offsets[index][axis]+=(separated[i]-mean-final[i])/finalAmount;});
  }
  return offsets;
}

export function readLucioTimeline(show){
  if(!show||!/^88530[1-6]$/.test(show.id)||!Number.isInteger(show.length)||show.length<1||show.length>1800)return null;
  const time=entry=>Array.isArray(entry)&&Number.isInteger(entry[0])&&entry[0]>=0&&entry[0]<=show.length;
  const number=value=>Number.isFinite(value)&&Math.abs(value)<=1000;
  const reaction=show.reaction;
  const formation=show.formation;
  return {id:show.id,length:show.length,playbackRate:lucioRate(show),goldEcho:show.goldEcho===true,blueEcho:show.blueEcho===true,
    reaction:reaction&&[reaction.push,reaction.lift,reaction.outFrames,reaction.durationFrames].every(number)&&
      reaction.outFrames>0&&reaction.durationFrames>reaction.outFrames?reaction:undefined,
    formation:Number(show.id)===885304&&show.contacts?.length===4&&Array.isArray(formation?.gather)&&formation.gather.length===3&&
      formation.gather.every(value=>number(value)&&value>=0&&value<1)&&
      number(formation.gatherFrames)&&formation.gatherFrames>0&&number(formation.returnFrames)&&formation.returnFrames>0?formation:undefined,
    previewGroup:lucioGroupLayout(show.previewGroup),
    movement:(Array.isArray(show.movement)?show.movement:[]).slice(0,180)
      .filter(entry=>time(entry)&&number(entry[1])&&entry.slice(2,4).every(number)).map(entry=>entry.slice(0,4)),
    effects:(Array.isArray(show.effects)?show.effects:[]).slice(0,180)
      .filter(entry=>time(entry)&&typeof entry[1]==='string'&&entry.slice(2).every(number)).map(entry=>entry.slice(0,10)),
    contacts:(Array.isArray(show.contacts)?show.contacts:[]).slice(0,32)
      .filter(entry=>time(entry)&&number(entry[1])&&number(entry[2])).map(entry=>entry.slice(0,3))};
}

export function lucioMotion(project,positions,sourceWidth,targetWidth){
  const h=lucioHeight, start=positions.left.feet;
  const fps=lucioFramesPerSecond(project.lucio);
  const foe=project.rightModel?positions.right.feet:start;
  const {reaction,formation,previewGroup,contacts}=project.lucio;
  const layout=groupLayouts[lucioGroupLayout(previewGroup)];
  const origins=project.rightModel&&layout&&formation&&contacts.length===4
    ? [0,-1,1].map(spot=>({x:foe.x+spot*layout[0]*h,y:foe.y+spot*layout[1]*h})) : [foe];
  const offsets=gatheredTargets(origins,foe,formation);
  const spacing=clamp((sourceWidth+targetWidth)*.38,.42*h,.86*h);
  const direction=Math.sign(foe.x-start.x)||1;
  const distance=Math.abs(foe.x-start.x);
  const approach=Number(project.lucio.id)===885306?distance+Math.min(.6*h,distance/2):Math.max(0,distance-spacing);
  const moves=project.lucio.movement;
  const key=([,p,extra=0,through=0])=>({x:start.x+direction*(p*approach+extra*h+through*spacing),y:lerp(start.y,foe.y,clamp(p))});
  const sourceAt = frame => {
    const index=moves.findIndex((entry,i)=>i>0&&entry[0]>=frame);
    if(index<0)return moves.length?key(moves.at(-1)):start;
    const prior=moves[index-1],next=moves[index],t=smooth((frame-prior[0])/Math.max(1,next[0]-prior[0]));
    const a=key(prior),b=key(next);
    return {x:lerp(a.x,b.x,t),y:lerp(a.y,b.y,t)};
  };
  const facingAt = frame => {
    const cues=[project.actors.left,...project.actors.left.cues];
    const cue=cues.findLast(entry=>entry.at<=frame/fps+1e-8);
    return (cue?.flip??project.actors.left.flip)?direction:-direction;
  };
  const {push,lift,outFrames,durationFrames}=reaction??{push:.18,lift:.045,outFrames:3,durationFrames:10};
  const targetAt = (frame,index=0) => {
    const origin=origins[index];
    const contact=contacts.findLast(entry=>entry[0]<=frame);
    let gather=0;
    if(origins.length>1){
      let prior=0;
      for(const [i,amount] of formation.gather.entries()){
        const at=contacts[i][0];
        if(frame<at)break;
        gather=lerp(prior,amount,smooth((frame-at)/formation.gatherFrames));
        prior=amount;
      }
      const release=contacts.at(-1)[0]+durationFrames;
      gather*=1-smooth((frame-release)/formation.returnFrames);
    }
    const delta=offsets[index];
    const feet={x:origin.x+delta.x*gather,y:origin.y+delta.y*gather};
    if(!contact||frame>=contact[0]+durationFrames)return feet;
    const [at,strength]=contact,age=frame-at;
    const t=clamp(age/outFrames);
    const wobble=age<=outFrames?1-(1-t)**3:1-smooth((age-outFrames)/(durationFrames-outFrames));
    const side=targetAt(at-1e-6,index).x-sourceAt(at).x;
    const direction=Math.abs(side)<.001?facingAt(at):Math.sign(side);
    return {x:feet.x+direction*push*h*strength*wobble,y:feet.y-lift*h*strength*Math.sin(Math.PI*t)};
  };
  const targetsAt=frame=>origins.map((_,index)=>targetAt(frame,index));
  return {sourceAt,targetAt,targetsAt,facingAt,direction};
}

const colored=new WeakMap();
export function paintedSprite(image, tint, reduction=0, silhouette=false){
  if(!tint&&!reduction)return image;
  let versions=colored.get(image);
  if(!versions)colored.set(image,versions=new Map());
  const identity=[tint,reduction,silhouette].join('/');
  if(versions.has(identity))return versions.get(identity);
  const canvas=document.createElement('canvas');
  canvas.width=image.width;canvas.height=image.height;
  const ctx=canvas.getContext('2d');
  ctx.drawImage(image,0,0);
  if(reduction||tint){
    const pixels=ctx.getImageData(0,0,image.width,image.height), rgba=pixels.data;
    const rgb=tint&&[1,3,5].map(index=>parseInt(tint.slice(index,index+2),16));
    // 与 LucioPalette.SoftenRed 共用同一色偏阈值和透明度曲线。
    for(let i=0;i<rgba.length;i+=4){
      if(!rgba[i+3])continue;
      const r=rgba[i],g=rgba[i+1],b=rgba[i+2];
      if(reduction){
        const amount=smooth(((r-g)/Math.max(r,59)-.18)/.40);
        rgba[i+1]=Math.floor(lerp(g,Math.max(r*.74,g),amount*.70));
        rgba[i+2]=Math.floor(lerp(b,Math.max(r*.70,b),amount*.70));
        rgba[i+3]=Math.floor(rgba[i+3]*(1-reduction*amount));
      }
      if(rgb)for(let channel=0;channel<3;channel++)
        rgba[i+channel]=silhouette?rgb[channel]:rgba[i+channel]*rgb[channel]/255;
    }
    ctx.putImageData(pixels,0,0);
  }
  versions.set(identity,canvas);
  return canvas;
}

export function drawLucioEchoes(context,project,time,motion,drawPose){
  if(!motion||!project.rightModel||Number(project.lucio.id)===885306)return;
  const fps=lucioFramesPerSecond(project.lucio);
  const end=Math.min(Math.floor(time*fps+1e-6),project.lucio.length);
  if(time*fps>=project.lucio.length)return;
  const cues=[project.actors.left,...project.actors.left.cues];
  const tint=project.lucio.blueEcho?'#82c2ff':project.lucio.goldEcho?'#ffc569':red;
  const poseAt=frame=>cues.findLast(cue=>cue.at<=frame/fps+1e-8);
  let moving=0;
  for(let frame=1;frame<=end;frame++){
    const prior=poseAt(frame-1),current=poseAt(frame);
    if(!prior||!current)continue;
    const a=motion.sourceAt(frame-1),b=motion.sourceAt(frame);
    moving=Math.hypot(a.x-b.x,a.y-b.y)>lucioHeight*.0001?moving+1:0;
    const switched=prior.action!==current.action;
    if(!switched&&moving<5)continue;
    moving=0;
    if(switched&&prior.action==='lucio_pose_idle')continue;
    const phase=(time*fps-frame)/lucioReferenceFps/(switched?.13:.30);
    if(phase>=1)continue;
    context.save();
    context.globalAlpha=switched?.44*(1-phase)**2:.36*(1-phase);
    drawPose(switched?frame-1:frame,switched?a:b,tint);
    context.restore();
  }
}

export function drawLucioEffects(ctx,project,time,motion,assetFor,imageFor){
  if(!motion)return;
  const referenceTime=time*lucioRate(project.lucio);
  if(referenceTime>=project.lucio.length/lucioReferenceFps)return;
  const h=lucioHeight, layers=[];
  let age,face;
  const shift=(point,x,y)=>({x:point.x+x*h*face,y:point.y-y*h});
  const pointBetween=(a,b,t)=>({x:lerp(a.x,b.x,t),y:lerp(a.y,b.y,t)});
  function sprite(key,p,w,ht,angle,order,{delay=0,speed=1,duration,opacity=1,tint,fade=1,mirror=false,reverse=false,drift,follow,flash=false}={}){
    const art=assetFor('lucio-fx-'+key);
    if(!art||speed<=0)return;
    const elapsed=age-delay, length=duration??art.frames.length/lucioReferenceFps/speed;
    if(elapsed<0||elapsed>=length)return;
    const phase=elapsed/length;
    const image=imageFor(art.frames[Math.min(art.frames.length-1,Math.floor(phase*art.frames.length))]);
    if(!image)return;
    const travel=drift?(flash?phase:smooth(elapsed/drift.time)):0;
    const center=drift?shift(p,drift.x*travel,drift.y*travel):{...p};
    if(follow){
      const catchup=smooth(age/follow.duration);
      center.x+=follow.x*catchup;
      center.y+=follow.y*catchup;
    }
    const zoom=flash?.73+Math.sqrt(phase)*.43:1;
    const alpha=opacity*(flash?(1-phase)**2:fade<1?1-smooth((phase-fade)/(1-fade)):1);
    const rotation=-(angle+(drift?.turn??0)*travel)*face*radians;
    const flip=(face<0)!==mirror?-1:1;
    layers.push({order,draw(){
      ctx.save();ctx.translate(center.x,center.y);ctx.rotate(rotation);ctx.scale(flip,reverse?-1:1);
      ctx.globalAlpha=clamp(alpha);
      const x=w*h*zoom,y=ht*h*zoom;
      ctx.drawImage(paintedSprite(image,tint,palette[key]),-x/2,-y/2,x,y);
      ctx.restore();
    }});
  }
  const flash=(key,p,w,ht,angle,duration,order,tint,delay=0,drift)=>
    sprite(key,p,w,ht,angle,order,{duration,flash:true,tint,delay,drift});
  function arc(p,w,ht,angle,length,radius,duration,delay,order,tint,opacity){
    const t=(age-delay)/duration;
    if(t<0||t>=1)return;
    const direction=face;
    layers.push({order,draw(){
      ctx.save();ctx.translate(p.x,p.y);ctx.scale(direction,1);ctx.globalAlpha=opacity*(1-t);
      ctx.strokeStyle=tint;ctx.lineWidth=h*lerp(.032,.009,t);
      ctx.beginPath();const span=h*radius*Math.sqrt(.17+.83*t);
      ctx.ellipse(0,0,w*span,ht*span,0,-angle*radians,(-angle+length)*radians,length<0);
      ctx.stroke();ctx.restore();
    }});
  }
  const ring=(point,amount,delay,lifetime)=>arc(point,.76,1,0,360,.65*amount,lifetime,delay,5,gold,.85);
  function streak(point,angle,length,amount,delay,duration,opacity){
    const t=(age-delay)/duration;
    if(t<0||t>=1)return;
    sprite('hit_line',point,length*lerp(.59,1,smooth(t*5.3)),amount*lerp(.048,.012,t),angle,7,
      {delay,duration,opacity:opacity*(1-smooth((t-.43)/.57))});
  }
  for(const cue of project.lucio.effects){
    const [frame,type,amount,bladeWidth,bladeHeight,style=0,speed=1]=cue;
    age=referenceTime-frame/lucioReferenceFps;
    if(age<0)break;
    face=motion.facingAt(frame);
    const feet=motion.sourceAt(frame);
    const target=shift(motion.targetAt(frame),0,.49);
    const blade=shift(feet,.22,.45);
    switch(type){
      case 'blade': {
        if(!(bladeWidth>0&&bladeHeight>0&&speed>0))break;
        const contact=project.lucio.contacts.find(entry=>entry[0]>=frame&&entry[0]<=frame+3);
        let follow;
        if(contact&&contact[0]>frame){
          const land=motion.sourceAt(contact[0]);
          follow={x:land.x-feet.x,y:land.y-feet.y,duration:(contact[0]-frame)/lucioReferenceFps};
        }
        const shape={speed,mirror:style===2,reverse:style===1,follow};
        sprite('blade',blade,4.35*bladeWidth,4.35*bladeHeight,amount,3,{...shape,fade:.53,
          drift:{x:.20,y:style===1?-.06:.10,turn:style===1?-12:11,time:.19/speed}});
        sprite('companion',shift(blade,-.11,0),4.35*bladeWidth*1.12,4.35*bladeHeight*.75,amount-12,4,
          {...shape,speed:speed*.96,delay:.073/speed,opacity:.29,tint:pink,fade:.45,
            drift:{x:.34,y:.13,turn:13,time:.27/speed}});
        break;
      }
      case 'burst': {
        const start=shift(feet,.02,.26);
        flash('flare',start,.91*amount,.75*amount,28,.12,5,gold,0,{x:.11,y:0,time:.12});
        sprite('aim',start,1.13*amount,.94*amount,-14,4,{speed:1.7,tint:gold});
        break;
      }
      case 'charge':
        for(let step=0;step<3;step++){
          const delay=step*.022,start=shift(feet,.08+step*.09,.28+step*.07);
          flash('flare',start,(.48+step*.11)*amount,.84*amount,64,.12,5,gold,delay,{x:.06,y:0,time:.12});
          arc(start,1,.67,45+35*step,333,(.23+step*.04)*amount,.14,delay,5,gold,1);
        }
        break;
      case 'wind': {
        const trail=shift(blade,-.47,0);
        sprite('wind',trail,2.56*amount,1.24*amount,-22,2,{speed:1.52,opacity:.85,tint:pink});
        sprite('wind',shift(trail,-.21,0),2.10*amount,1.08*amount,19,1,{delay:.055,speed:1.55,opacity:.40,tint:pink});
        arc(shift(trail,-.30,0),1,.67,28,138,.91*amount,.23,0,2,pink,.54);
        arc(shift(trail,0,-.09),1,.67,329,-141,.94*amount,.19,.026,2,pink,.58);
        break;
      }
      case 'thrust': {
        const tip=shift(blade,.40,.13), dx=target.x-tip.x, dy=tip.y-target.y;
        const sign=Math.sign(dx)||face, angle=Math.atan2(dy,Math.max(.22*h,Math.abs(dx)))*sign*face/radians;
        sprite('shot',shift(pointBetween(tip,target,.60),.26*sign*face,0),
          Math.max(1.70,Math.hypot(dx,dy)/h+1.77)*amount*1.06,.43*amount,angle,6,
          {speed:1.26,mirror:sign!==face});
        flash('streak',pointBetween(tip,target,.70),1.55*amount,.14*amount,4,.10,6,gold);
        sprite('wake',pointBetween(tip,target,.55),2.16*amount,.51*amount,0,4,{delay:.038,speed:1.4,tint:pink,opacity:.8});
        break;
      }
      case 'ring':
        ring(target,.70*amount,0,.41);ring(target,.44*amount,.035,.34);break;
      case 'glint':
        flash('flare',shift(blade,0,.11),.85*amount,.35*amount,3,.11,6,gold);break;
      case 'counter':
        sprite('parry',shift(blade,.19,0),1.07*amount,.96*amount,-12,5,{speed:1.46,tint:blue});break;
      case 'guard': {
        const crossing=shift(feet,.29,.69);
        sprite('parry',crossing,1.29*amount,1.16*amount,15,5,{speed:1.05,tint:gold});
        flash('flare',crossing,.89*amount,.54*amount,-19,.14,6);break;
      }
      case 'cross': {
        const angle=bladeWidth??15;
        flash('streak',target,2.54*amount,.084*amount,angle+88,.16,7,gold);
        flash('streak',target,1.85*amount,.060*amount,angle,.13,7,pink,.015);
        streak(target,angle+88,2.54*amount,.64*amount,.045,.24,.46);
        sprite('impact',target,.78*amount,.61*amount,angle,7,{delay:.025,speed:1.55,opacity:.65,tint:gold});break;
      }
    }
  }
  for(const [frame,amount,angle] of project.lucio.contacts){
    age=referenceTime-frame/lucioReferenceFps;
    if(age<0)break;
    face=motion.facingAt(frame);
    for(const feet of motion.targetsAt(frame)){
      const target=shift(feet,0,.49);
      flash('streak',target,2.58*amount,.125*amount,angle+90,.114,8,gold);
      streak(target,angle+90,2.42*amount,amount,0,.32,.62);
      streak(target,angle,1.54*amount,.65*amount,.025,.26,.43);
      sprite('impact',target,1.98*amount,1.60*amount,angle,8,{speed:1.13});
    }
  }
  for(const layer of layers.sort((a,b)=>a.order-b.order))layer.draw();
}
