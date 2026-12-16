// 由 preview.mjs 在同一个模块作用域中载入，直接走本地编辑器的校验、播放和合成逻辑。
import {frameAt as sampleTrialFrame} from './animation.mjs';
async function startRienTrial(){
  const result=window.__trial={frames:0,changedPixels:0,changedFrames:[],done:false};
  const info=byId('compare'), names=['light','original'];
  const fetchProject=async name=>{
    const response=await fetch('/'+name);
    if(!response.ok)throw Error('无法打开 '+name);
    return response.json();
  };
  for(const id of ['new-project','open-project'])byId(id).hidden=true;
  openProject(await fetchProject('trial'));
  byId('guides').checked=false;
  byId('loop').checked=true;
  const light={next:project,imported:new Map(uploads)};
  const versions={light};
  let active='light', last=-1, busy=false;
  async function getReference(){
    if(versions.original)return versions.original;
    const original=validate(await fetchProject('original'));
    for(const [id,asset] of original.imported){
      const encoded=light.imported.get(id);
      if(!encoded||asset.frames.length!==encoded.frames.length)throw Error('原版素材已变动');
      if(asset.frames.every((src,i)=>src===encoded.frames[i]))original.imported.set(id,encoded);
      else if(!/^import-furioso-(floor|front)-/.test(id))throw Error('额外素材差异 '+id);
    }
    versions.original=original;
    return original;
  }
  function collect(at,version,urls){
    for(const layer of version.next.layers){
      if(at<layer.start||at>layer.start+layer.duration+1e-6)continue;
      const asset=version.imported.get(layer.asset);
      if(!asset)continue;
      const url=sampleTrialFrame(asset,(at-layer.start)*(layer.playbackRate??1));
      if(url)urls.add(url);
    }
  }
  function load(urls){
    if(images.size>210)for(const url of images.keys())if(!urls.has(url))images.delete(url);
    return Promise.all(Array.from(urls,imagePromise));
  }
  function warm(at,version){
    const urls=new Set();
    for(let i=-2;i<12;i++)collect(((at+i/30)+133/30)%(133/30),version,urls);
    collect(at,version,urls);
    return load(urls);
  }
  function label(){
    for(const id of names)byId(id).setAttribute('aria-pressed',String(active===id));
    info.textContent=(active==='light'?'Spine 试作 · 含像素补偿':'原版 · 逐帧贴图')+'　30 帧/秒 · 133 帧';
  }
  async function toggle(name){
    if(busy||active===name)return;
    busy=true;
    const resume=playing;
    seekTo(time);
    info.textContent='正在准备同帧对照…';
    try{
      const version=versions[name]??await getReference();
      await warm(time,version);
      for(const [id,asset] of version.imported)uploads.set(id,asset);
      active=name;
      last=-1;
      label();
      if(resume)byId('play').click();
    }catch(e){info.textContent=e.message;}
    finally{busy=false;}
  }
  await warm(0,light);
  const verify=new URLSearchParams(location.search).has('verify');
  if(verify){
    const original=await getReference();
    if(JSON.stringify(light.next)!==JSON.stringify(original.next))throw Error('原版和试作时间轴不一致');
    const targets=[original,light].map(version=>{
      const surface=document.createElement('canvas');
      surface.width=width;surface.height=height;
      const context=surface.getContext('2d',{willReadFrequently:true});
      return at=>{
        drawScene(context,version.next,at,at,{assetFor:id=>version.imported.get(id),imageFor:url=>{
          const image=imageFor(url);
          if(!image)throw Error('分镜图层尚未预载');
          return image;
        },drawActor,layoutActor});
        return new Uint32Array(context.getImageData(0,0,width,height).data.buffer);
      };
    });
    result.size=[width,height];
    result.minForeground=width*height;
    result.separateTracks=[...original.imported.keys()].filter(k=>original.imported.get(k)!==light.imported.get(k));
    for(let frame=0;frame<133;frame++){
      const at=(frame+.5)/30,urls=new Set();
      for(const version of [original,light])collect(at,version,urls);
      await load(urls);
      const [a,b]=targets.map(draw=>draw(at));
      let changed=0,foreground=0;
      for(let i=0;i<a.length;i++){
        if(a[i]!==b[i])changed++;
        if(a[i]!==a[0])foreground++;
      }
      result.minForeground=Math.min(result.minForeground,foreground);
      if(changed){result.changedFrames.push(frame+1);result.changedPixels+=changed;}
      result.frames++;
      if(frame%6===0)await new Promise(resolve=>setTimeout(resolve,2));
    }
    if(result.separateTracks.length!==4||result.changedPixels||!result.minForeground)throw Error('分镜核验未通过');
    await warm(0,light);
  }
  for(const name of names){
    byId(name).disabled=false;
    byId(name).onclick=()=>toggle(name);
  }
  byId('cut').disabled=false;
  byId('cut').onclick=()=>seekTo(123.5/30);
  const currentFrame=()=>Math.min(132,Math.floor(time*30));
  for(const [id,delta] of [['prev-step',-1],['next-step',1]]){
    byId(id).disabled=false;
    byId(id).onclick=()=>seekTo((Math.max(0,Math.min(132,currentFrame()+delta))+.5)/30);
  }
  function prepareNext(){
    const frame=currentFrame();
    if(last!==frame&&!busy){
      last=frame;
      byId('now-frame').value='第 '+(frame+1)+' 帧';
      warm(time,versions[active]).catch(e=>{info.textContent=e.message;});
    }
    requestAnimationFrame(prepareNext);
  }
  label();prepareNext();result.done=true;
}
startRienTrial().catch(error=>{
  window.__trial.error=error.message;
  byId('compare').textContent='读取失败 · '+error.message;
  console.error(error);
});
