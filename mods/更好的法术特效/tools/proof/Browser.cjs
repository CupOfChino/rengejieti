// 只开离线的 Chrome，使用匿名管道进行剧场回归检查。
const {spawn}=require('node:child_process'),path=require('node:path'),fs=require('node:fs'),os=require('node:os'),{pathToFileURL}=require('node:url');
const root=path.resolve(__dirname,'../..'),temp=path.join(root,'temp/full/browsercheck');
const exe=process.argv[2]||'C:/Program Files/Google/Chrome/Application/chrome.exe';
const url=pathToFileURL(path.join(root,'特效预览/全量验收/法术剧场.html')).href;
fs.mkdirSync(temp,{recursive:true});
const browser=spawn(exe,['--headless=new','--disable-gpu','--disable-background-networking','--disable-extensions','--no-first-run','--no-default-browser-check','--remote-debugging-pipe','--user-data-dir='+path.join(temp,'browser'),'--window-size=1350,900','about:blank'],{windowsHide:true,stdio:['ignore','ignore','ignore','pipe','pipe']});
os.setPriority(browser.pid,os.constants.priority.PRIORITY_BELOW_NORMAL);
let serial=0,sessionId,pending=new Map(),remain='',errors=[];
browser.stdio[4].setEncoding('utf8');
browser.stdio[4].on('data',chunk=>{
 const frames=(remain+chunk).split('\0');remain=frames.pop();
 for(const frame of frames){
  if(!frame)continue;
  const msg=JSON.parse(frame);
  if(msg.id){pending.get(msg.id)?.(msg);pending.delete(msg.id)}
  if(msg.method==='Runtime.exceptionThrown')errors.push(msg.params.exceptionDetails.exception?.description);
 }
});
async function call(method,params={}){
 const id=++serial,result=new Promise(resolve=>pending.set(id,resolve));
 browser.stdio[3].write(JSON.stringify({id,method,sessionId,params})+'\0');
 const m=await result;
 if(m.error)throw Error(m.error.message);return m.result;
}
async function test(expression){
 const m=await call('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
 if(m.exceptionDetails)throw Error(m.exceptionDetails.exception?.description);
 return m.result.value;
}
async function shot(file){
 const jpeg=await call('Page.captureScreenshot',{format:'jpeg',quality:92});
 fs.writeFileSync(path.join(temp,file+'.jpg'),Buffer.from(jpeg.data,'base64'));
}
const delay=ms=>new Promise(r=>setTimeout(r,ms));
async function main(){
 const t=(await call('Target.getTargets')).targetInfos.find(x=>x.type==='page');
 sessionId=(await call('Target.attachToTarget',{targetId:t.targetId,flatten:true})).sessionId;
 await call('Runtime.enable');await call('Page.enable');await call('Page.navigate',{url});
 for(let i=0;i<240;i++){
  await delay(220);
  if(await test("document.body?.dataset.ready==='true'"))break;
 }
 if(!await test("document.body.dataset.ready==='true'"))throw Error(await test("document.getElementById('status')?.textContent"));
 const run=fn=>test('('+fn.toString()+')()');
 await run(()=>{
  const el=id=>document.getElementById(id);
  window.ui={
   el,tap:id=>el(id).click(),value:()=>+el('seek').value,
   go:n=>{el('seek').value=n;el('seek').dispatchEvent(new Event('input'))},
   choose:(id,mobile=false)=>{
    if(mobile){el('choose').value=id;el('choose').dispatchEvent(new Event('change'))}
    else document.querySelector('nav button[data-id="'+id+'"]').click();
   },
   expect:(ok,msg)=>{if(!ok)throw Error(msg+' / '+el('name').textContent)},
   until:async fn=>{
    for(let j=0;j<200;j++){
     if(fn())return;
     await new Promise(resolve=>setTimeout(resolve,45));
    }
    throw Error('等待超时 '+fn.toString()+' / '+el('name').textContent);
   },
   ready:()=>el('strip').dataset.ready==='true',
   visible:()=>{
    const v=document.querySelector('nav').getBoundingClientRect();
    const r=document.querySelector('nav button[aria-pressed=true]').getBoundingClientRect();
    return r.top>=v.top-1&&r.bottom<=v.bottom+1;
   },
   hash:c=>{
    const d=c.getContext('2d').getImageData(0,0,c.width,c.height).data;
    let a=2166136261;
    for(let k=0;k<d.length;k+=4)a=Math.imul(a^(d[k]*65536+d[k+1]*256+d[k+2]),16777619);
    return a;
   }
  };
  return true;
 });
 const all=await run(async()=>{
  const {el,tap,value,go,choose,expect,until,ready,visible,hash}=window.ui;
  expect(Spells.length===37&&Auras.length===33,'法术或状态数目不符');
  expect(el('choose').options.length===37,'法术下拉数目');
  const same=[];
  for(const s of Spells){
   choose(s.id);await until(()=>value()>0);
   expect(visible()&&el('name').textContent===s.name,'法术导航');
   tap('hit');expect(value()===s.hit&&el('hold').textContent,'命中定位');
   tap('prev');expect(value()===s.hit-1,'上一帧');tap('next');expect(value()===s.hit,'下一帧');
   tap('eight');await until(ready);
   const cells=Array.from(el('strip').querySelectorAll('canvas'));
   expect(cells.length===8,'格数');
   const n=new Set(cells.map(hash)).size;
   expect(n>1,'命中八格完全静止');
   if(n<8)same.push([s.name,n]);
   el('strip').children[7].click();expect(value()===s.hit+5,'末格定位');
   tap('beats');
  }
  const current=Spells.at(-1);
  tap('eight');tap('flip');expect(value()===current.hit-2,'八格起点');
  await until(()=>el('flip').getAttribute('aria-pressed')==='false');
  expect(value()===current.hit+5,'八格终点');
  tap('beats');el('rates').children[0].click();tap('focus');
  await until(()=>value()>current.hit-19);
  expect(value()<=current.hit+35&&el('rates').children[0].getAttribute('aria-pressed')==='true','命中慢放');
  tap('focus');el('rates').children[2].click();
  go(current.total-1);tap('play');await until(()=>+el('choose').value===Spells[0].id);
  tap('loop');go(Spells[0].total-1);tap('play');await until(()=>value()<20);
  expect(+el('choose').value===Spells[0].id,'法术单招循环');
  tap('loop');choose(3203);tap('hit');await until(ready);
  return {count:Spells.length,duplicates:same};
 });
 console.log('法术连播与定位通过，附缩略图重复统计',JSON.stringify(all));
 await shot('spells');
 const statuses=await run(async()=>{
  const {el,tap,value,go,choose,expect,until,visible,ready,hash}=window.ui;
  tap('auras');expect(el('choose').options.length===33,'状态下拉数目');
  expect(['hit','eight','focus'].every(k=>el(k).hidden)&&!el('zoom').hidden,'状态面板应隐藏命中');
  for(const a of Auras){
   choose(a.id);go(44);
   expect(visible()&&el('name').textContent===a.name,'状态导航');
   expect(!el('hold').textContent&&!document.querySelector('.tick'),'状态不应显示命中');
   expect(el('layers').hidden===(a.status!==1059),'层数可见性');
   await new Promise(resolve=>requestAnimationFrame(resolve));
  }
  const rock=Auras.find(a=>a.status===1059);
  choose(rock.id);go(44);
  const canvas=el('view'),near=hash(canvas);
  tap('zoom');expect(near!==hash(canvas),'切换全景');
  tap('zoom');expect(near===hash(canvas),'切回近景出现残影');
  const set=n=>{el('layers').value=n;el('layers').dispatchEvent(new Event('change'))};
  set(6);expect(near!==hash(canvas),'石阵减层');
  set(36);expect(near===hash(canvas),'石阵恢复');
  go(119);tap('play');await until(()=>value()<40);
  expect(+el('choose').value===rock.id,'状态默认循环');
  tap('loop');go(119);tap('play');await until(()=>+el('choose').value!==rock.id);
  tap('loop');tap('spells');expect(+el('choose').value===3203,'恢复法术选择');
  tap('auras');choose(rock.id);go(44);await until(ready);
  return Auras.length;
 });
 console.log('状态循环、镜头与层数通过',statuses);
 await shot('states');
 for(const [width,height] of [[1366,768],[1024,768],[390,844],[320,640]]){
  await call('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:width<700});
  const size=await run(async()=>{
   const {el,tap,go,choose,expect,until,ready}=window.ui;
   if(innerWidth<700){
    choose(2000+1057,true);go(44);expect(el('name').textContent.includes('月亮'),'状态下拉');
    tap('spells');
    for(const id of [15,120,130,32,3201,3202,3203,1]){
     choose(id,true);tap('hit');
     const s=Spells.find(x=>x.id===id);
     expect(el('name').textContent===s.name&&+el('seek').value===s.hit,'法术下拉');
    }
    tap('auras');choose(3059,true);go(44);await until(ready);
   }
   return [document.documentElement.scrollWidth,innerWidth,el('view').offsetHeight];
  });
  if(size[0]>size[1]||size[2]<100)throw Error('尺寸异常 '+size.join('/'));
  console.log(width,height,size);
  if(width===390)await shot('mobile');
 }
 if(errors.length)throw Error(errors.join('\n'));
}
main().catch(e=>{console.error(e);process.exitCode=1}).finally(async()=>{sessionId=undefined;await call('Browser.close')});
