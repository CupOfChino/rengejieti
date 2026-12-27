'use strict';
const $=id=>document.getElementById(id);
const people=[
 {id:'guide',name:'维导',forms:[['guide','常态'],['ego','血之洗礼']]},
 {id:'valenna',name:'瓦伦希娜',forms:[['valenna','战斗待机']]},
 {id:'rien',name:'里恩',forms:[['masked','戴面具'],['open','摘面具']]}
];
const params=[['x','水平',-.5,.5],['y','垂直',-.5,.5],['w','宽度',.01,.62],['h','高度',.01,.62]];
const defaults={x:0,y:0,w:.35,h:.35,link:true},clamp=(x,a,b)=>Math.max(a,Math.min(b,x)),fmt=x=>Number(x).toFixed(2);
const localKey='shin-stage.v1';
let saved={};
try{saved=JSON.parse(localStorage.getItem(localKey)||'{}')||{}}catch{}
const settings=people.map(p=>{
 const d={...defaults,form:p.forms[0][0]},v=saved[p.id];
 if(!v)return d;
 for(let [key,,lo,hi] of params)if(Number.isFinite(v[key]))d[key]=clamp(v[key],lo,hi);
 if(p.forms.some(f=>f[0]===v.form))d.form=v.form;
 d.link=v.link!==false;return d
});
let compare=false,wide=false;
function save(){
 try{
  localStorage.setItem(localKey,JSON.stringify(Object.fromEntries(people.map((p,i)=>[p.id,settings[i]]))));
  $('saved').textContent='已记住预览数值　·　复制参数后发给我即可'
 }catch{$('saved').textContent='当前浏览器未保存，请复制参数后再关闭'}
}
function fill(el){el.style.setProperty('--p',100*(+el.value-(+el.min))/(+el.max-(+el.min))+'%')}
function sync(i){
 const d=settings[i];
 for(let [k]of params){
  let a=$(k+i),b=$(k+i+'n');a.value=d[k];fill(a);
  if(b!==document.activeElement)b.value=fmt(d[k]);
 }
 $('link'+i).checked=d.link;
 document.querySelectorAll('#p'+i+' [data-preset]').forEach(b=>b.setAttribute('aria-pressed',d.w===+b.dataset.preset&&d.h===+b.dataset.preset));
}
function mode(flag){
 compare=flag;$('compare').setAttribute('aria-pressed',flag);
 $('compare').textContent=flag?'返回调整':'对照默认';$('baseline').hidden=!flag
}
function edit(i){
 mode(false);sync(i);save();requestDraw()
}
for(const [i,p] of people.entries()){
 let box=document.createElement('article');
 box.id='p'+i;
 const forms=p.forms.length===1?'<span class="badge">'+p.forms[0][1]+'</span>':'<select id="form'+i+'" aria-label="'+p.name+'形态">'+p.forms.map(([v,n])=>'<option value="'+v+'">'+n+'</option>').join('')+'</select>';
 box.innerHTML='<div class="top"><h2>'+p.name+'</h2>'+forms+'<button id="reset'+i+'" title="重置这一位的心光">重置</button></div>'+
 params.map(([k,name,lo,hi])=>{
  let attr=' aria-label="'+p.name+name+'" min="'+lo+'" max="'+hi+'" step="0.01"';
  return '<div class="row"><label for="'+k+i+'">'+name+'</label><input type="range" id="'+k+i+'"'+attr+'><input type="number" id="'+k+i+'n"'+attr+'></div>'
 }).join('')+'<div class="presets">'+[.25,.30,.35].map(x=>'<button aria-pressed="false" data-preset="'+x+'" title="宽高同时设为 '+fmt(x)+'">'+fmt(x)+'</button>').join('')+'<label class="check"><input id="link'+i+'" type="checkbox">宽高联动</label></div>';
 $('cards').append(box);
 let d=settings[i];
 if($('form'+i)){
  $('form'+i).value=d.form;
  $('form'+i).onchange=e=>{d.form=e.target.value;edit(i)}
 }
 for(const [k,,lo,hi]of params){
  const a=$(k+i),b=$(k+i+'n');
  const assign=v=>{
   if(!Number.isFinite(v))return;
   d[k]=+fmt(clamp(v,lo,hi));
   if(d.link&&(k==='h'||k==='w'))d.h=d.w=d[k];
   edit(i)
  };
  a.oninput=()=>assign(a.valueAsNumber);
  b.oninput=()=>{if(b.value!==''&&b.valueAsNumber>=lo&&b.valueAsNumber<=hi)assign(b.valueAsNumber)};
  b.onchange=()=>{assign(b.valueAsNumber);b.value=fmt(d[k])};
  b.onblur=()=>{b.value=fmt(d[k])};
  b.onkeydown=e=>{if(e.key==='Enter')b.blur()}
 }
 $('link'+i).onchange=e=>{d.link=e.target.checked;if(d.link)d.h=d.w;edit(i)};
 $('reset'+i).onclick=()=>{Object.assign(d,defaults);edit(i)};
 for(let e of box.querySelectorAll('[data-preset]'))e.onclick=()=>{d.w=d.h=+e.dataset.preset;edit(i)};
 sync(i)
}
function summary(){
 return '心光比例 · 水平向右、垂直向上为正\n'+people.map((p,i)=>{
  const d=settings[i],form=p.forms.find(v=>v[0]===d.form)[1];
  return p.name+'（'+form+'）　水平 '+fmt(d.x)+'　垂直 '+fmt(d.y)+'　宽 '+fmt(d.w)+'　高 '+fmt(d.h)
 }).join('\n')
}
async function copyText(){
 if(compare){mode(false);requestDraw()}
 const area=$('summary');area.value=summary();
 if(!$('result').open)$('result').showModal();
 area.focus();area.select();
 let ok=false;
 try{ok=document.execCommand('copy')}catch{}
 if(!ok)try{await navigator.clipboard.writeText(area.value);ok=true}catch{}
 $('copyTitle').textContent=ok?'三人参数已复制':'按 Ctrl + C 复制下方参数';
}
$('copy').onclick=$('copyAgain').onclick=copyText;
$('close').onclick=()=>$('result').close();
$('compare').onclick=()=>{mode(!compare);requestDraw()};
$('wide').onclick=()=>{wide=!wide;scene='';$('wide').setAttribute('aria-pressed',wide);requestDraw()};

// 与自定义心的实验页共用压缩帧，先以半浮点预乘值合成，再转为屏幕颜色。
const stage=$('stage'),ctx=stage.getContext('2d',{alpha:false}),W=stage.width/3,H=stage.height;
const canvas=document.createElement('canvas');canvas.width=W;canvas.height=H;
const paint=canvas.getContext('2d',{willReadFrequently:true});
const images=new Map(),cache=new Map(),lut=new Float32Array(65536);
for(let i=0;i<32768;i++){
 const exp=i>>10,mant=i&1023;
 lut[i]=exp?(1+mant/1024)*2**(exp-15):mant*2**-24
}
function loadImage(key,src){
    const im=new Image();
    images.set(key,im);
    im.src=src;
    return im.decode();
}
async function decode(n){
    const compressed=typeof Uint8Array.fromBase64==='function'?Uint8Array.fromBase64(frames[n]):
        Uint8Array.from(atob(frames[n]),c=>c.charCodeAt(0));
    const stream=new Blob([compressed]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
    const words=new Uint16Array(await new Response(stream).arrayBuffer());
    const split=148*218*4;
    if(words.length!==split+62*144*4)throw Error('帧长度异常');
    const rgba=new Float32Array(words.length);
    for(let i=0;i<words.length;i++)rgba[i]=lut[words[i]];
    return [rgba.subarray(0,split),rgba.subarray(split)];
}
function frame(n){
    if(!cache.has(n)){
        if(cache.size>=8)cache.delete(cache.keys().next().value);
        cache.set(n,decode(n));
    }
    return cache.get(n);
}

const work=new Float32Array(W*H*3),image=ctx.createImageData(W,H);
for(let j=3;j<image.data.length;j+=4)image.data[j]=255;
function layer(p,w,h,cx,cy,kx,ky){
    const x0=cx-w*kx/2, y0=cy+h*ky/2;
    const start=Math.max(0,Math.ceil(x0+kx/2-.5)),end=Math.min(W,Math.ceil(x0+(w-.5)*kx-.5));
    for(let y=Math.max(0,Math.ceil(y0-(h-.5)*ky-.5));y<Math.min(H,Math.ceil(y0-ky/2-.5));y++){
        const v=(y0-y-.5)/ky-.5, row=Math.floor(v), fy=v-row;
        if(row<0||row>=h-1)continue;
        for(let x=start;x<end;x++){
            const u=(x+.5-x0)/kx-.5,col=Math.floor(u),fx=u-col;
            if(col<0||col>=w-1)continue;
            const k=4*(row*w+col), l=k+w*4, dst=3*(y*W+x);
            const a=(1-fx)*(1-fy), b=fx*(1-fy), c=(1-fx)*fy, d=fx*fy;
            const keep=1-(a*p[k+3]+b*p[k+7]+c*p[l+3]+d*p[l+7]);
            for(let j=0;j<3;j++)work[dst+j]=a*p[k+j]+b*p[k+j+4]+c*p[l+j]+d*p[l+j+4]+keep*work[dst+j];
        }
    }
}
function overSprite(p){
    for(let k=0,j=0;k<p.length;k+=4,j+=3){
        if(!p[k+3])continue;
        const a=p[k+3]/255;
        for(let c=0;c<3;c++)work[j+c]=p[k+c]/255*a+(1-a)*work[j+c];
    }
}

const fx=W/2;let fy=H-58;
let scene='',back=[],poseKeys=[],bodies=[];
function backdrop(){
 const next=$('scene').value;if(next===scene)return;
 scene=next;back.length=0;
 const roof=images.get('roof');
 for(let i=0;i<3;i++){
  paint.fillStyle=scene==='dark'?'#030406':scene==='light'?'#d8d3cb':'#6e7176';paint.fillRect(0,0,W,H);
  if(scene==='roof'){
   const s=Math.max(W*3/roof.width,H/roof.height);
   paint.drawImage(roof,-i*W+(W*3-roof.width*s)/2,(H-roof.height*s)*.45,roof.width*s,roof.height*s);
   const v=paint.createLinearGradient(0,0,0,H);
   v.addColorStop(0,'#080c13a1');v.addColorStop(.47,'#12172233');v.addColorStop(.8,'#090b100a');v.addColorStop(1,'#060912ad');
   paint.fillStyle=v;paint.fillRect(0,0,W,H)
  }
  if(scene==='grid'){
   paint.fillStyle='#555960';for(let y=0;y<H;y+=20)for(let x=y%40?0:20;x<W;x+=40)paint.fillRect(x,y,20,20)
  }
  if(scene!=='grid'){
   paint.save();paint.translate(fx,fy);paint.scale(wide ? .45 : 1,wide ? .065 : .14);
   let fade=paint.createRadialGradient(0,0,0,0,0,98);
   fade.addColorStop(0,'#04050aa1');fade.addColorStop(1,'#04050a00');
   paint.fillStyle=fade;paint.fillRect(-100,-100,200,200);paint.restore()
  }
  let bg=paint.getImageData(0,0,W,H).data,floats=new Float32Array(work.length);
  for(let k=0,j=0;k<bg.length;k+=4,j+=3){floats[j]=bg[k]/255;floats[j+1]=bg[k+1]/255;floats[j+2]=bg[k+2]/255}
  back.push(floats)
 }
}
function actor(i,t,ppu){
 let id=settings[i].form,frame=id==='ego'?Math.floor(t*30+1e-5):Math.floor(t*8+1e-5)%24;
 let key=id+'/'+frame+'/'+ppu;if(key===poseKeys[i])return bodies[i];
 poseKeys[i]=key;paint.clearRect(0,0,W,H);paint.save();paint.translate(fx,fy);
 if(id==='ego'){
  const a=images.get('ego'),f=Math.floor(t*21+1e-5)%82,r=t/2.8%1,b=r<.42?r/.42:(1-r)/.58;
  const k=ppu*.86/474,breath=1+.019*b*b*(3-2*b);
  const u=f<70?2+f%10*196:2+(f-70)%6*196,v=f<70?2+Math.floor(f/10)*196:2+(7+Math.floor((f-70)/6))*196;
  paint.scale(k,k*breath);
  paint.drawImage(a,1178,1374,527,459,-248,-455,527,459);
  paint.drawImage(a,u,v,192,192,-280,-311,352,352)
 }else{
  const im=images.get(id+frame),k=ppu/550;
  const [x,y]=id==='guide'?[94,474]:id==='valenna'?[199,473]:[im.width/2,im.height];
  paint.scale(id==='valenna'?-k:k,k);paint.drawImage(im,-x,-y)
 }
 paint.restore();return bodies[i]=paint.getImageData(0,0,W,H).data
}
function render(n,t,[rear,front]){
 const ppu=wide?122:294;fy=wide?H-72:H-58;
 backdrop();
 for(let i=0;i<3;i++){
  const d=compare?defaults:settings[i],x=fx+ppu*d.x,y=fy-ppu*d.y,kx=d.w*ppu/48,ky=d.h*ppu/48;
  work.set(back[i]);
  if($('rear').checked)layer(rear,148,218,x,y-107*ky,kx,ky);
  overSprite(actor(i,t,ppu));
  if($('front').checked)layer(front,62,144,x+2*kx,y-81*ky,kx,ky);
  const out=image.data;
  for(let k=0,j=0;k<out.length;k+=4,j+=3){out[k]=255*work[j];out[k+1]=255*work[j+1];out[k+2]=255*work[j+2]}
  ctx.putImageData(image,i*W,0);
  if($('guides').checked){
   ctx.save();ctx.translate(i*W,0);ctx.lineWidth=1.5;ctx.setLineDash([6,5]);
   ctx.strokeStyle='#89e8ff';ctx.beginPath();ctx.moveTo(0,fy);ctx.lineTo(W,fy);ctx.moveTo(fx,0);ctx.lineTo(fx,H);ctx.stroke();
   ctx.strokeStyle='#ffd78a';ctx.setLineDash([]);ctx.beginPath();ctx.arc(x,y,6,0,2*Math.PI);
   ctx.moveTo(x-13,y);ctx.lineTo(x+13,y);ctx.moveTo(x,y-13);ctx.lineTo(x,y+13);ctx.stroke();ctx.restore()
  }
 }
 $('seek').value=n;fill($('seek'));$('frame').textContent=String(n).padStart(3,'0')+' / 179';
 stage.dataset.frame=n
}
let ready=false,playing=true,at=0,stamp=0,last=-1,busy=false,queued=false;
function tick(){const f=Math.floor(at*30+.00001);return f<180||!$('loop').checked?f%180:67+(f-180)%113}
function source(n){return $('loop').checked&&n>=170?n+10:n}
function fail(error){play(false);$('status').textContent='请核对自定义心本机数据和战斗帧文件。'+error.message;console.error(error)}
async function requestDraw(){
 if(!ready)return;
 if(busy){queued=true;return}
 busy=true;
 try{
  do{
   queued=false;
   const n=tick(),t=at;last=n;
   const data=await frame(source(n));
   if(!queued){render(n,t,data);$('status').textContent=''}
  }while(queued);
  if(playing)frame(source(last===179?($('loop').checked?67:0):last+1)).catch(fail)
 }catch(e){fail(e)}finally{busy=false}
}
function animate(now){
 if(ready&&playing&&stamp&&!document.hidden&&!$('result').open){
  at+=(now-stamp)*.001*+$('speed').value;
  if(last!==tick()&&!busy)requestDraw()
 }
 stamp=now;requestAnimationFrame(animate)
}
function play(b){playing=b;stamp=0;$('play').textContent=b?'Ⅱ 暂停':'▶ 播放'}
function seek(n){play(false);at=((n+180)%180)/30;return requestDraw()}
$('play').onclick=stage.onclick=()=>play(!playing);
$('prev').onclick=()=>seek(tick()-1);
$('next').onclick=()=>seek(tick()+1);
$('restart').onclick=()=>{at=0;play(true);requestDraw()};
$('seek').oninput=e=>seek(+e.target.value);
$('loop').onchange=()=>{at=Math.max(0,last)/30;requestDraw()};
for(let k of ['rear','front','guides','scene'])$(k).onchange=requestDraw;
document.onvisibilitychange=()=>stamp=0;
document.onkeydown=e=>{
 if($('result').open||e.target.matches('input,select,textarea')||e.altKey||e.metaKey||e.ctrlKey)return;
 if(e.code==='Space')play(!playing);
 else if(e.code==='ArrowLeft'||e.code==='ArrowRight')seek(tick()+(e.code==='ArrowRight'?1:-1));
 else return;
 e.preventDefault()
};
(async()=>{
 const jobs=[loadImage('roof',assets.roof),loadImage('ego',fighters.ego)];
 for(let k of ['guide','valenna','masked','open'])fighters[k].forEach((img,j)=>jobs.push(loadImage(k+j,img)));
 await Promise.all(jobs);
 ready=true;await requestDraw();requestAnimationFrame(animate)
})().catch(fail);
