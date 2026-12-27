// 从本地已校对分镜导出透明帧。运行 node mods/里恩/tools/bake.mjs，仅在显式重建演出时使用。
import fs from 'node:fs/promises';
import {createHash} from 'node:crypto';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawn} from 'node:child_process';
import {setTimeout as wait} from 'node:timers/promises';
const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const editor=path.resolve(root,'../../tools/vfx-editor');
const read=async f=>JSON.parse((await fs.readFile(f,'utf8')).replace(/^\uFEFF/,''));
const src=await read(path.join(root,'resource/weapon-actions.json'));
const model=(await read(path.join(root,src.roleModel))).Data.value.AnimationList;
const dir=path.join(root,'Assets/Resources/Texture/RoleModel/里恩武器动作预览');
const feet=await read(path.join(dir,'pose-pivots.json'));
// 原版 1347 / 1348 同姿势对照。分镜的位移、命中和望锚点共用。
const forms=await read(path.join(root,'tools/pose-forms.json'));
await fs.mkdir(path.join(root,'temp'),{recursive:true});
const posesOnly=process.argv.includes('--poses');
const smokeOnly=process.argv.includes('--smoke');
const readyOnly=smokeOnly||process.argv.includes('--ready');
const fxOnly=process.argv.includes('--fx-only');
if(fxOnly&&(posesOnly||readyOnly||process.argv.includes('--long-poses')))throw Error('--fx-only 单独使用或配合 --clips');
const parent=path.join(root,'temp',...(posesOnly?['可直接删除']:[]),...(readyOnly?['Furioso就绪核对']:[]));
await fs.mkdir(parent,{recursive:true});
const out=await fs.mkdtemp(path.join(parent,'里恩分层-'));
console.log('输出',out);
const installed=path.join(root,'resource/战斗/演出');
const previous=await read(path.join(installed,'sequence.json'));
const rebuild=process.argv.includes('--full')||posesOnly;
const poses=path.join(out,'poses');
await fs.mkdir(poses);
const saved=new Set();
const pick=['hatchet_low_sweep','awl_level_thrust','bastard_sword_overhead','rapier_masked_barrage','hammer_masked_sweep','greatsword_masked_cleave','lance_unmasked_thrust','whip_unmasked_sweep','scythe_unmasked_space_cut','shared_weapon_ink_handoff','mask_transition','furioso_crescendo_unmasked_prep','furioso_replica_masked_prep','hatchet_reverse_arc','side_cut','upper','knee_press_cleave','same_side_reel','overhead_reap','cross_reel','double_lance','scythe_repeat_draw','hammer','high_cast_drop','cross_thrust','guard_sweep','crossing_low_cut','scythe_first_draw','reverse_cast'];
const jobs=Object.assign({},src.specialActions,...Object.values(src.weapons).map(w=>w.actions));
// 下标同时是音轨编号，已有分镜不挪位。相同武器的换位分支与主动作共用抽取权重。
pick.push('overhead_chain','backcut','sword_onehand_settle','rapier_two_thrusts','crossing_cleave',
 'awl_level_thrust.unmasked_crossing','hammer.masked_clash_crossing','lance_unmasked_thrust.unmasked_crossing',
 'scythe_unmasked_space_cut.masked','overhead_reap.masked_clash_crossing','scythe_first_draw.unmasked_reference_take');
for(const [key,a] of Object.entries(jobs))
 for(const [variant,clip] of Object.entries(a.variants??{}))jobs[key+'.'+variant]=clip;
// 原片没有独立靶闪时取已标记的出刃帧，不为过靶或残像追加伤害。
const eventHit={backcut:'blade','hammer.masked_clash_crossing':'overhead','overhead_reap.masked_clash_crossing':'sweep'};
// 仅在换位或收力时转动人物。保留原片的背身上抡、甩链、穿身惯性和原地点残影。
const turnBody={
 hammer_masked_sweep:[11,33],whip_unmasked_sweep:[34,35],side_cut:[1,9],
 // 低斩和越身斩本身就朝冲刺方向。抵消原工程收尾换向，只翻本体，残影仍留在原位。
 // 大剑越身后另起一刀。第二刀沿用原片转向，和落点侧刀弧一致。
 cross_thrust:[24,38],backcut:[38,39],rapier_two_thrusts:[49,62]
};
const selected=process.argv.find(x=>x.startsWith('--clips='))?.slice(8).split(',').map(Number);
const wideOnly=process.argv.includes('--long-poses');
const wideIds=new Set([7,8,17,18,19,21,23,27,29,37,38,39]);
if(wideOnly&&(readyOnly||selected||rebuild))throw Error('单独使用 --long-poses');
if(selected?.some(i=>!pick[i])||selected&&readyOnly)throw Error('分镜编号错误');
const js=(await fs.readFile(path.join(editor,'animation.mjs'),'utf8')).replace(/^export /gm,'');
// 高采样原稿按战斗身高约 258 像素制作。pack_film.py 只在导出成品时按层缩到 2/3。
function filmWidth(id,zoom=1){
 const thrust=[1,6,24,34,36].includes(id);
 return 20*Math.ceil(56*zoom*(thrust?1.16:1));
}
async function bake(data,frames,side,count,other,images,paired,primary,ready=false,attack=null,wide=false,originalPose=primary,width=360,effectsOnly=false){
 const cache=new Map(),drawing=document.createElement('canvas');
 // 同一张透明帧上下分别存后景和前景。人物按姿势单独导出，两套共用同一条特效时间轴。
 // 横扫的第三排是独立靶闪。主弧连同墨迹随人移动，靶闪仍钉在命中处。
 const separate=attack?.sweep;
 drawing.width=width;drawing.height=width*3/5*(separate?3:paired?2:1);
 const body=document.createElement('canvas'),people=[];
 // 人物和特效分别采样。更换特效分辨率不能移动人物和脚点。
 const resolution=4;
 body.width=(wide?672:480)*resolution;body.height=(wide?336:288)*resolution;
 const tile=document.createElement('canvas');
 const trim=()=>{
  const w=body.width,h=body.height,pixels=person.getImageData(0,0,w,h).data;
  let x=w,y=h,r=-1,b=-1;
  for(let j=0,k=3;j<h;j++)for(let i=0;i<w;i++,k+=4)if(pixels[k]){
   if(i<x)x=i;if(i>r)r=i;if(j<y)y=j;b=j;
  }
  if(r<0)x=y=r=b=0;
  x=Math.max(0,x-2);y=Math.max(0,y-2);
  tile.width=Math.min(w,r+3)-x;tile.height=Math.min(h,b+3)-y;
  tile.getContext('2d').drawImage(body,-x,-y);
  return [tile.toDataURL().split(',')[1],x,y];
 };
 const person=body.getContext('2d',{willReadFrequently:true});
 const ctx=drawing.getContext('2d');
 const imported=new Map(data.imported.map(a=>[a.id,a]));
 const origin=(key)=>{
   let a=data.actors[key];
   return {x:400+(key==='left'?-156:156)+(a?.offsetX||0),y:369-(a?.rise||0)};
 };
 const points=({x,y})=>({feet:{x,y},body:{x,y:y-93},head:{x,y:y-184}});
 const pos={left:points(origin('left')),right:points(origin('right')),center:points({x:400,y:369})};
 const layers=data.layers.filter(l=>imported.has(l.asset)&&!/(?:shadow-guide|-target|-upper-lifted)$/.test(l.asset));
 const img=async u=>{if(!cache.has(u)){const a=new Image();a.src=u;await a.decode();cache.set(u,a);}return cache.get(u)};
 // 沿用第八批 flex 的链身位移，只改变鞭链，握柄和人物不动。
 const actorAt=async actor=>{
  const input=await img(actor.src);
  // 低挥两态原画的头都朝空手一侧。沿衣领转头，手、斧、脚点和望的锚点不动。
  if(actor.lookForward){
   const pose=document.createElement('canvas'),g=pose.getContext('2d');
   pose.width=input.width;pose.height=input.height;
   const neck=actor.pivot.eye.x-2,collar=115;
   g.drawImage(input,0,collar,input.width,input.height-collar,0,collar,input.width,input.height-collar);
   g.translate(neck*2,0);g.scale(-1,1);
   g.drawImage(input,0,0,input.width,collar,0,0,input.width,collar);
   return pose;
  }
  if(!actor.chain)return input;
  const sheet=document.createElement('canvas');
  sheet.width=input.width;sheet.height=input.height+192;
  const g=sheet.getContext('2d'),fall=actor.chain==='fall',t=actor.age/13;
  const bend=x=>{
   const p=Math.max(0,Math.min(1,fall?(900-x)/870:(x-363)/1070)),u=p*p*(3-2*p);
   return u*Math.pow(1-t,1.55)*((fall?-69:-48)+36*Math.sin((t*1.65-u*.70)*2*Math.PI));
  };
  for(let x=0;x<input.width;x+=12){
   const w=Math.min(12,input.width-x),h=bend(x);
   g.setTransform(1,(bend(x+w)-h)/w,0,1,x,96+h);
   g.drawImage(input,x,0,w,input.height,0,0,w,input.height);
  }
  return sheet;
 };
 const show=[],track=[],spots=new Map();
 // 仅延长末击散开的墨和滴落，闪光、刃口、人物、判定与声音仍走原时间。
 // 有些原片的远端已经被镜头截去。只在特效画布的最外缘过渡到透明。
 const fade=[];
 if(ready||attack){
  for(const [w,h] of [[800,0],[0,480]]){
   const g=ctx.createLinearGradient(0,0,w,h);
   const width=ready ? .12 : .075;
   for(const [at,a] of [[0,0],[width*.33,.23],[width*.7,.79],[width,1]]){
    const color='rgba(0,0,0,'+a+')';
    g.addColorStop(at,color);g.addColorStop(1-at,color);
   }
   fade.push(g);
  }
 }
 // 以原片第一次靶心闪光为放大中心。取景超出靶身的挑刺沿用身体锚点。
 const center=pos[other].body;
 const burst=layers.find(l=>/^import-film-[0-9]+-aura$/.test(l.asset));
 const hit=burst&&pose(burst,burst.start,pos[burst.side]);
 const shift=attack&&hit&&Math.abs(hit.y-center.y)<93 ? 1-1/attack.zoom : 0;
 const extra=attack?.inkFrames??0;
 const settle=attack?Math.max(attack.lastHit+1,count-14):count;
 const ink=/(?:ink(?:-|$)|wet$|drops$|-web$|-spray$|-rain$|-drips$|-gravity-|-charcoal$|-brush-streaks$|-polish-break$)/;
 // 两种形态共用 Spine 05。六条轨各自正放，分散接缝，避免整团烟在同一刻换回首帧。
 // 仅在烘焙时做预乘混合。背烟的 121..123 已在为冲步消散，不能混回待机。
 const loop=109,smoke=[];
 if(ready){
  const delays={mist:33,floor:87,rear:57,back:3,front:71,dust:16};
  for(const [id,delay] of Object.entries(delays)){
   const parts=layers.filter(l=>l.asset.includes('-'+id+'-'));
   if(parts.length!==2)throw Error('墨焰分轨缺失 '+id);
   smoke.push({parts,delay,span:id==='back'?12:15});
  }
 }
 const blend=ready?document.createElement('canvas'):null;
 if(ready){blend.width=drawing.width;blend.height=drawing.width*3/5;}
 async function drawSmoke(frame,back){
  for(const {parts,delay,span} of smoke){
   if(parts[0].behind!==back)continue;
   const i=(frame+loop-delay)%loop;
   const paint=async (g,sample,weight)=>{
    const t=sample/30,l=parts.find(part=>pose(part,t,pos[part.side]));
    if(!l)throw Error('墨焰缺帧 '+sample);
    const a=imported.get(l.asset);
    await img(frameAt(a,(t-l.start)*(l.playbackRate??1)));
    drawLayer(g,{...l,opacity:l.opacity*weight},t,a,key=>cache.get(key),pos[l.side]);
   };
   if(i>=span){await paint(ctx,i,1);continue;}
   const g=blend.getContext('2d');
   g.resetTransform();g.clearRect(0,0,blend.width,blend.height);
   g.scale(blend.width/800,blend.height/480);
   g.globalCompositeOperation='lighter';
   const w=.5-.5*Math.cos(Math.PI*(i+.5)/span);
   await paint(g,loop+i,1-w);
   await paint(g,i,w);
   ctx.drawImage(blend,0,0,800,480);
  }
 }
 // 锤子低扫 D 版。墨浪裁片相对银面左上角原为 (-2,-27)，再向右 6、向上 31 露出破墨。
 function hammerInk(face,wave){
  if(!wave||face.width!==494||face.height!==156||wave.width!==510||wave.height!==248)
   throw Error('锤子银面或墨浪裁片已改变，需重新对齐');
  const plate=document.createElement('canvas'),w=plate.width=face.width,h=plate.height=face.height;
  const g=plate.getContext('2d',{willReadFrequently:true});
  g.drawImage(face,0,0);const silver=g.getImageData(0,0,w,h).data;
  g.clearRect(0,0,w,h);g.drawImage(wave,4,-58);
  const d=g.getImageData(0,0,w,h),v=d.data;
  // 只在发亮的银面内露出墨浪。沿轮廓走的飞白固定在这一刀上，逐帧跟着刃面收拢。
  const sin=Math.sin,clamp01=x=>Math.max(0,Math.min(1,x));
  const ease=x=>clamp01(x)**2*(3-2*clamp01(x));
  for(let x=0;x<w;x++){
   let y0=0,y1=h-1;
   while(y0<h&&silver[(y0*w+x)*4+3]<55)y0++;
   while(y1>y0&&silver[(y1*w+x)*4+3]<55)y1--;
   const H=y1-y0,u=x/w;
   const lift=.036*sin(19*u+1)+.018*sin(31*u)+.007*sin(93*u);
   const cap=.32+lift+.10*Math.sin(u*Math.PI);
   const fray=.013*sin(.18*x)+.009*sin(.61*x)+.003*sin(1.33*x);
   const tongue=(a,b)=>u>a&&u<b?sin((u-a)/(b-a)*Math.PI):0;
   const flow=ease((u-.02)/.16)*ease((1-u)/.10);
   for(let y=0;y<h;y++){
    const j=4*(x+y*w),z=(y-y0)/Math.max(1,H);
    if(z<0||z>1||H<4){v[j+3]=0;continue}
    const tip=(p,t)=>ease((t-Math.abs(z-p)+.01)/.022);
    const texture=v[j+3]/255;
    const fringe=fray+.042*(texture-.7);
    const dry=Math.max(.85*tip(cap-.065+fringe,.012+.022*tongue(.3,.85)),.72*tip(.21+lift*.6,.014)*tongue(.09,.55));
    const top=ease((cap+fringe-z)/.05)*(1-dry);
    const strand=tip(cap+.043+fringe*.4,.012+.014*tongue(.22,.68))*tongue(.06,.91);
    const tail=tip(.76+.042*sin(11*u+2)+fringe,.024)*tongue(.24,.95);
    const opacity=flow*Math.max(top,.85*strand,.80*tail)*(.52+.48*texture);
    v[j]=8+v[j]*.5;v[j+1]=12+v[j+1]*.55;v[j+2]=28+v[j+2]*.6;
    v[j+3]=Math.round(silver[j+3]*opacity);
   }
  }
  g.putImageData(d,0,0);return plate;
 }
 const hammer=separate&&imported.has('import-hm2-face');
 // 原分镜已把脚影、换手聚墨和握柄烘在前后景。它们要留在演员身上。
 const attached=/(?:-shadow-|-feet$|-foot$|-gather|-waist|-coil-|-winding-|-guard(?:-|$)|-reload(?:-|$)|-double_lance-first(?:-front|-peel)?$|-haft$|-handle$|-chain$|-polish-link-|-sc-wheel-|-sc-charge$)/;
 for(let f=0;f<count+extra;f++){
  const actor=frames[f];
  const p=pos[side],foot=p.feet;
  const sprite=actor?.src?await actorAt(actor):null;
  const scale=actor?.scale||1;
  if(sprite)for(const [key,v] of Object.entries(actor.pivot))if(v?.x!=null)p[key]={x:foot.x+(v.x-actor.pivot.x)*scale*actor.face,y:foot.y+(v.y-actor.pivot.y)*scale};
  // 从原姿势的 alpha 轮廓取握柄外侧最长的连续细线。只读像素，避免把墨迹识别为武器。
  if(!effectsOnly&&sprite && p.eye && !spots.has(actor.name+actor.face)){
   const test=document.createElement('canvas');test.width=600;test.height=500;
   const view=test.getContext('2d');
   view.translate(300,200);view.scale(actor.face*scale,scale);
   view.drawImage(sprite,-actor.pivot.eye.x,-actor.pivot.eye.y);
   const raw=view.getImageData(0,0,600,500).data;
   const on=(x,y)=>x>0&&x<599&&y>0&&y<499&&raw[4*(Math.round(y)*600+Math.round(x))+3]>75;
   let best=25,line=[];
   for(let origin=12;origin<=94;origin+=6)for(let deg=0;deg<360;deg+=2){
     const rad=Math.PI*deg/180,dx=Math.cos(rad),dy=Math.sin(rad);
     let score=0,b=0,e=0,holes=0;
     for(let j=32;j<260;j+=2){
       let x=300+dx*j,y=200+origin+dy*j;
       if(on(x,y)||on(x-dy*2,y+dx*2)||on(x+dy*2,y-dx*2)){
        if(!b)b=j;
        e=j;holes=0;
        const broad=on(x-dy*11,y+dx*11)&&on(x+dy*11,y-dx*11);
        score+=broad?.18:1;
       }else if(++holes>5){score=0;b=0;e=0;}
       if(e>92&&score>best){
        const d=Math.round((b+e)*.54);
        best=score;line=[Math.round(p.eye.x+d*dx),Math.round(p.eye.y+origin+d*dy),deg];
       }
     }
   }
   spots.set(actor.name+actor.face,[Math.round(p.eye.x),Math.round(p.eye.y),...line]);
  }
  if(f<count){
   const path=sprite?(spots.get(actor.name+actor.face)??[]):[];
   track.push(actor?.turn&&path.length===5?[path[0],path[1],2*path[0]-path[2],path[3],(540-path[4])%360]:path);
  }
  const begin=(g,h)=>{
   g.setTransform(1,0,0,1,0,0);g.clearRect(0,0,g.canvas.width,h);
   const ratio=g===ctx?drawing.width/800:.6;
   g.scale(ratio,ratio);
  };
  if(primary)begin(ctx,drawing.height);
  if(paired){begin(person,body.height);person.scale(resolution,resolution);}
  // 这三层含有具体形态的人物。用本次出手的角色轨取影，不能烘进共用特效。
  const trailPose=async (sample,alpha,shift=0)=>{
   const ghost=frames[sample];
   if(!ghost?.src)return;
   person.save();
   person.translate(foot.x+shift,foot.y);person.scale(ghost.face*ghost.scale,ghost.scale);
   person.globalAlpha=alpha;
   person.drawImage(await img(ghost.src),-ghost.pivot.x,-ghost.pivot.y);
   person.restore();
  };
  if(paired&&f<count){
   if(imported.has('import-rien-b2-backcut-echo')){
    for(const [sample,birth,life,shift] of [[14,17,19,3],[16,18,13,81]]){
     if(f>=birth&&f<birth+life)await trailPose(sample,.26*(1-(f-birth)/life)**1.15,shift);
    }
   }
   if(imported.has('import-rien-b6-crossing_cleave-ghost')&&f>=20&&f<28)
    await trailPose(19,.30*(1-(f-20)/8)**1.3,11);
  }
  let hammerWave;
  for(const row of separate?[0,1,2]:[0,1]){
   const back=row===0;
   const y=paired?row*480:0;
   ctx.save();ctx.translate(0,y);ctx.beginPath();ctx.rect(0,0,800,480);ctx.clip();
   if(row===1&&sprite){
    const g=paired?person:ctx;
    g.save();
    // 长柄随人平移，眼部固定在 (336,160)。画面边缘不截断身后鞭梢或头顶镰刃。
    if(wide)g.translate(560-p.eye.x,160/.6-p.eye.y);
    if(actor.turn){g.translate(2*p.eye.x,0);g.scale(-1,1);}
    g.translate(foot.x,foot.y);g.scale(actor.face*scale,scale);
    g.globalAlpha=actor.opacity??1;
    g.drawImage(sprite,-actor.pivot.x,-actor.pivot.y);g.restore();
   }
   // 从前后层都在平稳上升的画面起播。
   if(ready&&f<loop)await drawSmoke(f+8,back);
   else for(const l of layers){
    if(/-backcut-(echo|fade)$|-crossing_cleave-ghost$/.test(l.asset))continue;
    // 刺剑的残像包含角色，归到人物轨。另一套也从自身前两帧和前四帧取影。
    const echo=l.asset==='import-rien-b4-cross_thrust-echo';
    const spark=separate&&/-(?:hit0|ray0|chips0|impact|film-\d+-(?:aura|rays|chips))$/.test(l.asset);
    if((!primary&&!echo)||row!==(spark?2:l.behind?0:1))continue;
    const trail=extra && ink.test(l.asset) && (l.start+l.duration)*30>settle;
    if(f>=count&&!trail)continue;
    const t=(trail&&f>settle?settle+(f-settle)*(count-settle)/(count+extra-settle):f)/30;
    if(!pose(l,t,pos[l.side]))continue;
    if(echo&&!originalPose){
     for(const lag of [2,4]){
      const prev=frames[Math.max(14,f-lag)];
      if(!prev||Math.abs(prev.pivot.x-actor.pivot.x)*scale<23)continue;
      const ghost=await img(prev.src);
      person.save();person.translate(foot.x,foot.y);person.scale(prev.face*scale,scale);
      person.globalAlpha=lag===2?.22:.13;
      person.drawImage(ghost,-prev.pivot.x,-prev.pivot.y);person.restore();
     }
     continue;
    }
    const a=imported.get(l.asset),u=frameAt(a,(t-l.start)*(l.playbackRate??1));
    if(u)await img(u);
    if(attack&&!echo){
     ctx.save();
     if(attached.test(l.asset)){
      ctx.translate(center.x,center.y);ctx.scale(1/attack.zoom,1/attack.zoom);ctx.translate(-center.x,-center.y);
     }else{
      if(shift)ctx.translate((center.x-hit.x)*shift,(center.y-hit.y)*shift);
      // 手斧 0、锤子 4 由穿身 40、41 复用。只给锤子下方主弧和随刃墨迹再收细两成。
      if(separate&&!spark&&!l.asset.includes('-gravity-')){
       const axis=hit?.y??center.y;
       const thickness=hammer&&l.asset!=='import-hm-edge-high' ? .8 : 1;
       ctx.translate(0,axis);ctx.scale(1,2/3*thickness);ctx.translate(0,-axis);
      }
     }
    }
    // 仅处理刃面。靶闪、持握、碎墨和留场尾迹保留原曝光。
    let paint=l;
    if(f===14&&l.asset.includes('-backcut-')&&!l.asset.endsWith('-prepare'))
     paint={...l,opacity:l.opacity*.38};
    if(attack?.bladeHits&&!echo&&!trail&&!attached.test(l.asset)&&!/-carry-/.test(l.asset)){
     const dark=/(?:-ink(?:-(?:front|back))?|-charcoal|-brush-streaks|stroke\d+ink|(?:scoop|return|repeat)ink|-pen)$/.test(l.asset);
     const edge=/(?:-edge(?:-.*)?|-steel(?:-.*)?|-crest|-etch|-filament|-silver|-glint|-shine(?:-.*)?|-slip|-rim|-facet|-crescent|-needle\d*|-metal|-blades|-ocean|-light|-blue|stroke\d+(?:blue|white)|(?:scoop|return|repeat)(?:steel|glint|slip)|-wave)$/.test(l.asset);
     if(dark||edge){
      let pulse=0;
      for(const hit of attack.bladeHits){
       const v=Math.max(0,1-Math.abs(f-hit)/(f<hit?2.6:4.6));
       pulse=Math.max(pulse,v*v*(3-2*v));
      }
      ctx.filter='brightness('+(dark?1-.75*pulse:.64+1.05*pulse)+') contrast('+(1+(dark?.3:.15)*pulse)+')';
      paint={...l,opacity:Math.min(1,l.opacity*(dark?.60+.65*pulse:.36+.74*pulse))};
     }
    }
    drawLayer(echo?person:ctx,paint,t,a,key=>cache.get(key),pos[l.side]);
    if(hammer&&l.asset==='import-hm2-sweep-ink')hammerWave=cache.get(u);
    // 与亮银面一起收尖，独立白锋和靶闪仍画在最上面。第 19 帧起完全交还原有墨尾。
    if(hammer&&l.asset==='import-hm2-face'&&f>=11&&f<19){
     const ink=hammerInk(cache.get(u),hammerWave);
     const opacity=.75*ease(clamp((f-10)/3))*(1-ease(clamp((f-15)/4)));
     drawLayer(ctx,{...paint,opacity},t,a,()=>ink,pos[l.side]);
    }
    if(attack&&!echo)ctx.restore();
   }
   if(fade.length){
    ctx.globalCompositeOperation='destination-in';
    for(const edge of fade){ctx.fillStyle=edge;ctx.fillRect(0,0,800,480);}
   }
   ctx.restore();
  }
  if(primary)show.push(drawing.toDataURL().split(',')[1]);
  if(f<count&&paired&&!ready&&!effectsOnly)people.push(trim());
  cache.clear();
 }
 return {show,track,people};
}
// CDP 只连接本次新建的后台浏览器，页面为 about:blank。
async function browserExecutable(){
  const roots=[process.env['ProgramFiles(x86)'],process.env.ProgramFiles].filter(Boolean);
  const candidates=[process.env.VFX_BROWSER,
    ...roots.map(root=>path.join(root,'Google','Chrome','Application','chrome.exe')),
    ...roots.map(root=>path.join(root,'Microsoft','Edge','Application','msedge.exe'))];
  for(const candidate of candidates.filter(Boolean))
    if((await fs.stat(candidate).catch(()=>null))?.isFile())return candidate;
  throw new Error('找不到 Edge 或 Chrome。可以用 VFX_BROWSER 指定浏览器程序。');
}

async function connect(url){
  const socket=new WebSocket(url);
  await new Promise((resolve,reject)=>{
    socket.addEventListener('open',resolve,{once:true});
    socket.addEventListener('error',()=>reject(new Error('无法连接无窗口浏览器')),{once:true});
  });
  let next=0;
  const pending=new Map();
  socket.addEventListener('close',()=>{
    for(const callback of pending.values()){
      clearTimeout(callback.timer);
      callback.reject(new Error('无窗口浏览器已断开'));
    }
    pending.clear();
  });
  socket.addEventListener('message',event=>{
    const message=JSON.parse(event.data);
    const callback=pending.get(message.id);
    if(!callback)return;
    pending.delete(message.id);
    clearTimeout(callback.timer);
    if(message.error)callback.reject(new Error(message.error.message));
    else callback.resolve(message.result);
  });
  const call=(method,params={})=>new Promise((resolve,reject)=>{
    const id=++next;
    const timer=setTimeout(()=>{pending.delete(id);reject(new Error(method+' 超时'));},360000);
    pending.set(id,{resolve,reject,timer});
    socket.send(JSON.stringify({id,method,params}));
  });
  const evaluate=async expression=>{
    const result=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
    if(result.exceptionDetails)throw new Error(result.exceptionDetails.exception?.description??'页面执行失败');
    return result.result.value;
  };
  return {socket,call,evaluate};
}

async function stop(child){
  if(!child||child.exitCode!==null||child.signalCode!==null)return;
  const finished=new Promise(resolve=>child.once('exit',resolve));
  child.kill();
  await Promise.race([finished,wait(2800)]);
}


// 准备墨焰供待机和正式出手共用。人物、投影和冲步单独留在原分镜。
async function exportFrames(args){
 const input=JSON.stringify(args);
 await client.evaluate("window.payload=''");
 for(let i=0;i<input.length;i+=900000)await client.evaluate('window.payload+='+JSON.stringify(input.slice(i,i+900000))+';0');
  // 大分镜分批回传，避免一次把整段图片和 JSON 复制到两个进程里。
  const result=await client.evaluate('(async()=>{'+js+'\nconst args=JSON.parse(window.payload);window.payload="";for(const item of args[1])if(item)item.src=args[5][item.name];const {show,track,people}=await ('+bake.toString()+')(...args);window.film=show;return {count:show.length,track,people}})()');
  result.show=[];
  while(result.show.length<result.count)result.show.push(...await client.evaluate('window.film.splice(0,4)'));
  return result;
}
async function writeFrames(filename,frames){
 const file=await fs.open(path.join(out,filename),'wx');
 let bytes=0;
 try{
  for(const frame of frames){
   const b=Buffer.from(frame,'base64'),size=Buffer.alloc(4);
   size.writeInt32LE(b.length);
   await file.writeFile(size);await file.writeFile(b);
   bytes+=size.length+b.length;
  }
 }finally{await file.close();}
 console.log(filename,frames.length,bytes);
}
const profile=await fs.mkdtemp(path.join(out,'chrome-'));
let client,chrome;
try{
 chrome=spawn(await browserExecutable(),['--headless=new','--disable-gpu','--disable-background-networking','--no-first-run','--no-default-browser-check','--remote-debugging-port=0','--user-data-dir='+profile,'about:blank'],{stdio:'ignore',windowsHide:true});
 let port;
 for(let i=0;!port&&i<120;i++){await wait(200);port=(await fs.readFile(path.join(profile,'DevToolsActivePort'),'utf8').catch(()=>'')).split('\n')[0];}
 if(!port)throw Error('Chrome 未启动');
 const tabs=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json();
 client=await connect(tabs.find(p=>p.type==='page').webSocketDebuggerUrl);
 const manifest=[];
 for(const [ix,key]of pick.entries()){
  const wide=wideIds.has(ix);
  if(wideOnly&&!wide){manifest.push(previous[ix]);continue;}
  if(posesOnly&&(ix===11||ix===12)){manifest.push(previous[ix]);continue;}
  if(readyOnly&&ix!==11&&ix!==12)continue;
  if(smokeOnly&&ix!==12)continue;
  if(selected&&!selected.includes(ix)){
   if(previous[ix]?.key!==key)throw Error('未生成 '+key);
   manifest.push(previous[ix]);continue;
  }
  const a=jobs[key],side=a.actorSide??'left',other=side==='left'?'right':'left';
  const count=a.frames[1]-a.frames[0],filename=String(ix)+'.bin';
  const transition=ix===10;
  const paired=ix<10||ix>12;
  const original=a.variant==='unmasked'?'open':'mask';
  const alt=original==='mask'?'open':'mask';
  const d=await read(path.join(root,a.project));
  // 挑刺原片的地面靶在 323，空中靶在 387，人物在 478。实战保留敌人的横坐标，
  // 把人物和刃光一起移近。补偿刃面 1.5 倍放大，亮芯落在浮空目标胸前。
  if(key==='upper'){
   const shiftX=387-(244+d.actors.left.offsetX);
   for(const l of d.layers){
    if(l.side!=='center')continue;
    l.x-=shiftX;
    if(l.asset==='import-shadow-rien')l.x=478-shiftX-400;
    else if(!l.asset.includes('-coil-'))l.y-=32;
   }
  }
  // 长枪气层和前后半环由 RienLance 按实际枪尖绘制。底片只留聚墨、飞滴和独立靶闪。
  if([6,20,36].includes(ix)){
   const oldTrail=/^import-(?:ln-(?:charcoal|steel|ocean|edge-point|ring|edge-pressure|edge-after)|rien-b4-double_lance-(?:first|second)-(?:fan|ink|blue|light|pressure[01])|b7-(?:lance-(?:ink|blue|light)|pressure[01]))$/;
   d.layers=d.layers.filter(l=>!oldTrail.test(l.asset));
   for(const l of d.layers)if(/-(?:ink|lance)-wake$/.test(l.asset))l.opacity*=.35;
  }
  // 踏步平刺 42 与短刺 1 共用底片。只压低靶闪，保留刀锋和挑刺本身的尺度。
  if([1,3,6,15,20,24,32,34,36].includes(ix)){
   const impact=/-(?:film-\d+-(?:aura|rays|chips)|impacts?|hit\d*(?:-\w+)?|ray\d*|scatter|foil-chips\d+|rp-splinters)$/;
   const sparks=d.layers.filter(l=>impact.test(l.asset));
   if(!sparks.some(l=>l.asset.endsWith('-rays')))throw Error('缺少突刺靶闪 '+key);
   for(const l of sparks){
    l.size*=.53;
    l.opacity*=.68;
    l.behind=true;
   }
   // 先画靶闪和刃光，人物之后再覆墨。起手聚墨仍按原工程分前后，残像属于人物轨。
   const spine=/-(?:ink|stroke\d+ink|charcoal|brush-streaks)$/;
   const spray=/-(?:ink-fringe|ink-wake|foil-wake|lance-wake|gravity-\d+|drops|drips|depart|lip)$/;
   const attached=/(?:-shadow-|-feet$|-coil-|-winding-|-gather|-waist-|-guard(?:-|$)|-reload(?:-|$)|-double_lance-first(?:-front|-peel)?$|-crossing_awl-(?:front|back)$|-echo$)/;
   for(const l of d.layers){
    if(attached.test(l.asset))continue;
    // 整片墨底半透，让刃面透过墨色。飞墨、碎丝和滴落保留各自原有的透明度。
    const body=spine.test(l.asset);
    l.behind=!(body||spray.test(l.asset));
    if(body)l.opacity*=.56;
   }
   d.layers=[...sparks,...d.layers.filter(l=>!impact.test(l.asset))];
  }
  // 回扫只调整第二刀的墨线和锋光。横向以刃根为支点向外展开，保留靶闪中心。
  if(ix===17)for(const l of d.layers){
   if(!l.asset.includes('-scythe-return-'))continue;
   l.x=(l.x+55)*1.18-55+28;
   l.scaleX=(l.scaleX??1)*1.18;
   l.y+=14;
  }
  // 回斩第一帧出刃时人还在靶前。刀弧从人物这侧划过去，命中帧和音轨保持不变。
  if(ix===30)for(const l of d.layers){
   if(!/-backcut-(?:ink|steel|crest|wake|paint|flakes)$/.test(l.asset))continue;
   l.start-=2/30;
   l.x+=128;
   l.y+=10;
  }
  if(ix===8||ix===37){
   // 断空只用运行时的单道白刃。保留前导挥墨、穿身墨环和墨滴，去掉原工程的银弧、靶闪和第二条切线。
   const ink=/^import-(?:shadow-rien|sc-(?:wheel-back|wheel-front|ink|rear-ink|pass-(?:ink|line|travelling-rim|wet-drops))|rien-b6-masked_space_cut-(?:wheel-[01]|body-[01]|pass-[01]|residue)|rien-gravity-\d+|film-\d+-lip)$/;
   d.layers=d.layers.filter(l=>ink.test(l.asset));
   d.imported=d.imported.filter(a=>ink.test(a.id));
  }
  const prep=ix===11||ix===12;
  if(prep){
   const length=ix===11?36:count;
   const layers=d.layers.filter(l=>l.start<length/30&&!/(?:-feet|-target|-stand|-step)$/.test(l.asset)&&l.asset.startsWith('import-'));
   const imported=d.imported.filter(a=>layers.some(l=>l.asset===a.id));
   // 两个准备动作都剔除待机墨焰。共用底片只从 12 导出，保留原版 360×216 双层画幅。
   if(ix===12){
    const output=await exportFrames([{actors:d.actors,layers,imported},[],side,length,other,{},true,true,true]);
    await writeFrames('ready-mask.frames',output.show);
    if(smokeOnly)continue;
   }
   d.layers=d.layers.filter(l=>!layers.includes(l));
   d.imported=d.imported.filter(a=>!imported.includes(a));
  }
  const act=d.actors[side],target=d.actors[other];
  const x=k=>400+(k==='left'?-156:156)+(d.actors[k]?.offsetX??0);
  const centered=ix>=9&&ix<=12;
  const onset=a.contacts[0]?.frame??a.events?.find(e=>e.id===eventHit[key])?.frame??-1;
  manifest.push({key,filename,count,hit:onset,left:side==='left',x:ix===12?400:x(centered?side:other),y:ix===12?369:369-((centered?act:target)?.rise??0),actor:ix===12?400:x(side)});
  const meta=manifest.at(-1),prev=previous[ix];
  if(wide)meta.wide=true;
  if(meta.hit>=0){
   meta.zoom=/^(?:awl|hammer)(?:_|\.|$)/.test(key)?2:1.5;
   meta.inkFrames=8; // 40 帧/秒，额外 0.2 秒留给墨迹
  }
  // 换面只有一条从戴到摘的角色轨，另存前后景，避免人物换成特效材质。
  const reuse=transition&&!fxOnly&&!rebuild&&prev?.key===key&&prev.count===count&&prev.mask?.length===count&&prev.track?.length===count;
  if(reuse){
   meta.mask=prev.mask;meta.maskOffset=prev.maskOffset;
   meta.track=prev.track;
   for(const id of new Set(meta.mask)){
    if(!/^[0-9a-f]{20}\.png$/.test(id))throw Error('转场人物索引错误');
    if(saved.has(id))continue;
    await fs.copyFile(path.join(installed,'poses',id),path.join(poses,id));
    saved.add(id);
   }
   await fs.copyFile(path.join(installed,filename),path.join(out,filename));
  }
  for(const variant of (paired&&!fxOnly?[original,alt]:[original])){
  const primary=variant===original;
  if(primary&&reuse)continue;
  const frames=[],images={};
  for(let i=0;i<count;i++){
    const t=i/30;let pose=act;
    for(const c of act.cues??[])if(c.at<=t+.00001&&c.at>=pose.at)pose=c;
    let frame=null;
    // 越身回斩第 36、37 帧原工程用导入的淡影代替人物，改由当前形态的同一张收势图淡出。
    if(key==='backcut'&&pose.action==='hidden'){
     frames.push({...frames[35],opacity:i===36?.4:.24});continue;
    }
    if(ix!==12&&pose.action!=='hidden'){
      const clip=model.find(c=>c.Key===pose.action);if(!clip)throw Error(key+' '+pose.action);
      let n=Math.floor((t-pose.at)/clip.IntervalTime+.001);
      const list=clip.SpriteDatas;
      let name;
      for(const entry of list){name=entry.AnimSprite.Key+'.png';n-=entry.ShowCount;if(n<0)break;}
      const pivot=feet[name];if(!pivot)throw Error(name);
      const row=forms[name];
      if(paired&&row?.base!==original)throw Error('缺少同态切图 '+key+' '+name);
      const file=primary?path.join(dir,name):path.join(root,'resource/sd',row[variant]);
      images[name]??='data:image/png;base64,'+(await fs.readFile(file)).toString('base64');
      frame={name,pivot,face:(pose.flip??act.flip)?-1:1,scale:184/feet[feet.referenceIdle].y};
      if(ix===0&&i>=10)frame.lookForward=true;
      if(turnBody[key]&&i>=turnBody[key][0]&&i<turnBody[key][1])frame.turn=true;
      if(!primary){
        const pad=row.pad??0;
        frame.pivot={...pivot,x:pivot.x-pad,eye:{...pivot.eye,x:pivot.eye.x-pad}};
        frame.opacity=row.opacity;
        if(row.chain){frame.chain=row.chain;frame.age=Number(name.split('_').at(-2));}
      }
    }
    frames.push(frame);
  }
  // 换人不重复传输整条特效素材。
  const project=primary&&!posesOnly?d:{actors:d.actors,layers:d.layers.filter(l=>l.asset==='import-rien-b4-cross_thrust-echo'),imported:d.imported.flatMap(a=>a.id==='import-rien-b4-cross_thrust-echo'?[a]:/-backcut-echo$|-crossing_cleave-ghost$/.test(a.id)?[{id:a.id}]:[])};
  // 原片帧号。突刺在运行时另有蓄力和穿越停顿，不能直接使用播放帧号。
  const bladeHits={1:[16],2:[15],3:[17,19,24],5:[33],6:[14],7:[11,19],15:[5,10,14],16:[17],17:[9,18],19:[11,15,18],20:[2,43],21:[15],23:[7,18],24:[19],27:[13,16],29:[7,35],32:[17,32],34:[14],36:[10],39:[10,22]};
  const attack=primary&&meta.hit>=0?{sweep:ix===0||ix===4,zoom:meta.zoom,inkFrames:meta.inkFrames,lastHit:a.contacts.at(-1)?.frame??meta.hit,bladeHits:bladeHits[ix]}:null;
  const output=await exportFrames([wideOnly?{actors:d.actors,layers:[],imported:[]}:project,
    frames,side,count,other,images,paired||transition,primary&&!wideOnly&&!posesOnly,false,wideOnly||posesOnly?null:attack,wide,primary,filmWidth(ix,meta.zoom),fxOnly]);
  if(fxOnly){
   if(Object.keys(meta).some(k=>meta[k]!==prev[k])||output.show.length!==count+(prev.inkFrames??0))
    throw Error('动作或时序有变，请核对 '+key);
   manifest[ix]=prev;
   await writeFrames(filename,output.show);
   continue;
  }
  if(paired||transition){
    meta[variant]=[];
    const offsets=meta[variant+'Offset']=[];
    for(const [image,x,y] of output.people){
     offsets.push([x,y]);
      const raw=Buffer.from(image,'base64');
      const id=createHash('sha256').update(raw).digest('hex').slice(0,20)+'.png';
      if(!saved.has(id)){await fs.writeFile(path.join(poses,id),raw,{flag:'wx'});saved.add(id);}
      meta[variant].push(id);
    }
    if(meta[variant].length!==count)throw Error('人物轨长度错误 '+key);
  }
  if(!primary)continue;
  meta.track=output.track;
  if(wideOnly||posesOnly){
   if(prev.key!==key||meta.hit!==prev.hit||JSON.stringify(meta.track)!==JSON.stringify(prev.track))
    throw Error('原脚点或时序不一致 '+key);
    if(posesOnly)console.log('人物',ix,key);
   continue;
  }
  if(readyOnly&&JSON.stringify(meta)!==JSON.stringify(prev))throw Error('准备动作的时间或轨迹有变，请全量重建 '+key);
  await writeFrames(filename,output.show);
  }
 }
 await fs.writeFile(path.join(out,'sequence.json'),JSON.stringify(readyOnly?previous:manifest));
}finally{
 if(client){await client.call('Browser.close').catch(()=>{});client.socket.close();}
 await stop(chrome);
}
