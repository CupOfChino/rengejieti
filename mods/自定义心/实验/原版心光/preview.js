// 和 ShinSequence 相同的两块 RGBAHalf。仅解压当前帧和临近帧，双击 HTML 即可离线播放。
'use strict';
const $ = id => document.getElementById(id);
const stage = $('stage'), W = stage.width, H = stage.height, PPU = 360;
const ctx = stage.getContext('2d', {alpha:false, willReadFrequently:true});
const lens = $('detail').getContext('2d'), image = ctx.createImageData(W,H);
const pad = document.createElement('canvas');
pad.width = W; pad.height = H;
const paint = pad.getContext('2d', {willReadFrequently:true});
const images = new Map(), cache = new Map(), lut = new Float32Array(65536);
for(let i=0;i<32768;i++){
    const exp=i>>10, mant=i&1023;
    lut[i]=exp?(1+mant/1024)*2**(exp-15):mant*2**-24;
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
let scene='', background, bodyPixels, poseKey='', oldKey='', oldPixels;
function backdrop(){
    if(scene===$('scene').value)return;
    scene=$('scene').value;
    paint.fillStyle=scene==='light'?'#d1cbc1':scene==='grid'?'#626467':'#000';
    paint.fillRect(0,0,W,H);
    if(scene==='roof'){
        const im=images.get('roof'), s=H/im.height;
        paint.drawImage(im,(W-im.width*s)/2,0,im.width*s,H);
    }
    if(scene==='grid'){
        paint.fillStyle='#44464a';
        for(let y=0;y<H;y+=18)for(let x=y%36?0:18;x<W;x+=36)paint.fillRect(x,y,18,18);
    }
    background=paint.getImageData(0,0,W,H).data;
}
const footX=W/2, footY=H*.817;
function actor(seconds){
    const who=assets[$('role').value];
    const pose=who.poses.find(p=>p.end>(seconds%3)*who.rate)||who.poses[0];
    if(poseKey===pose.file)return;
    poseKey=pose.file;
    const im=images.get(pose.file), k=PPU/550;
    paint.clearRect(0,0,W,H);
    paint.drawImage(im,footX-pose.x*k,footY-pose.y*k,im.width*k,im.height*k);
    bodyPixels=paint.getImageData(0,0,W,H).data;
}
function legacy(seconds,x,y,sx,sy){
    const index=Math.floor(seconds*10)%20;
    const key=[index,x,y,sx,sy].join('/');
    if(oldKey===key)return;
    oldKey=key;
    paint.clearRect(0,0,W,H);
    const im=images.get(index),w=im.width*PPU*sx/100,h=im.height*PPU*sy/100;
    paint.drawImage(im,x-w/2,y-.41*PPU-h/2,w,h);
    oldPixels=paint.getImageData(0,0,W,H).data;
}
// 比对透明 PNG 的反预乘、截断与 8 位量化损失，原始数据保持只读。
function asPng(src){
    const dst=new Float32Array(src.length);
    for(let i=0;i<src.length;i+=4){
        const a=src[i+3];
        if(a<=0)continue;
        const alpha=dst[i+3]=Math.round(a*255)/255;
        for(let c=0;c<3;c++)dst[i+c]=Math.round(Math.min(1,src[i+c]/a)*255)*alpha/255;
    }
    return dst;
}
// 先在浮点预乘值上做双线性插值，和角色合成后才转屏幕字节。纹理原点在左下。
const work=new Float32Array(W*H*3);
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
function render(n,seconds,[rear,front]){
    const mode=$('mode').value, old=mode==='old', hasBody=$('body').checked;
    const x=footX+PPU*+$('x').value, y=footY-PPU*+$('y').value;
    const sx=+$('sx').value,sy=+$('sy').value,kx=sx*PPU/48,ky=sy*PPU/48;
    for(const e of document.querySelectorAll('.sliders input'))e.nextElementSibling.value=(+e.value).toFixed(2);
    backdrop(); actor(seconds);
    if(mode==='png'){rear=asPng(rear);front=asPng(front)}
    for(let k=0,j=0;k<background.length;k+=4,j+=3){
        work[j]=background[k]/255; work[j+1]=background[k+1]/255; work[j+2]=background[k+2]/255;
    }
    if($('back').checked){
        if(old){legacy(seconds,x,y,sx,sy);overSprite(oldPixels)}
        else layer(rear,148,218,x,y-107*ky,kx,ky);
    }
    if(hasBody)overSprite(bodyPixels);
    $('front').disabled=old;
    const showFront=!old&&$('front').checked;
    if(showFront)layer(front,62,144,x+2*kx,y-81*ky,kx,ky);
    const out=image.data;
    for(let k=0,j=0;k<out.length;k+=4,j+=3){
        out[k]=255*work[j];out[k+1]=255*work[j+1];out[k+2]=255*work[j+2];out[k+3]=255;
    }
    ctx.putImageData(image,0,0);
    // 优先找落在角色实色区域的微粒。放大镜只采样最终画面，不额外画火花。
    let px=footX, py=footY-.42*PPU, best=0, hit=false;
    if(!old)for(let j=0;j<front.length;j+=4){
        if(!front[j+3])continue;
        const u=Math.floor(x+(j/4%62-28.5)*kx),v=Math.floor(y-(Math.floor(j/248)+9.5)*ky);
        if(u<0||u>=W||v<0||v>=H)continue;
        const overlap=hasBody&&bodyPixels[4*(v*W+u)+3]>220;
        const score=front[j]*(overlap?1000:1);
        if(score>best){best=score;px=u;py=v;hit=overlap}
    }
    lens.putImageData(ctx.getImageData(px-17,py-17,34,34),0,0);
    $('detailTitle').textContent=old?'旧版心焰':best?'微粒放大':'局部放大';
    $('info').textContent=old?'旧版为单层':!best?'此帧没有微粒':!showFront?'前景已隐藏':hit?'火星经过角色身前':'火星落在轮廓外';
    $('tag').textContent=$('role').selectedOptions[0].text+'　/　'+$('mode').selectedOptions[0].text;
    $('number').textContent=String(n).padStart(4,'0');
    $('time').textContent=(n/30).toFixed(2)+' / 6.00 s';
    $('seek').value=n;
    stage.dataset.frame=n;
    stage.dataset.hit=hit?'1':'0';
}
let playing=true, at=0, stamp=0, target=-1, revision=0, ready=false;
function index(){
    const ticks=Math.floor(at*30+1e-6);
    return ticks<180||!$('loop').checked?ticks%180:67+(ticks-180)%113;
}
function source(n){return $('loop').checked&&n>=170?n+10:n}
function fail(e){
    playing=false;
    $('status').textContent='预览读取失败，请检查本机数据与浏览器版本。'+e.message;
    console.error(e);
}
async function draw(){
    if(!ready)return;
    const token=++revision, n=target=index(), t=at;
    try{
        const data=await frame(source(n));
        if(token!==revision)return;
        render(n,t,data);
        $('status').textContent='';
        if(playing)frame(source(n===179?($('loop').checked?67:0):n+1)).catch(fail);
    }catch(e){fail(e)}
}
function animate(now){
    if(playing&&stamp&&!document.hidden){
        at+=(now-stamp)*.001*+$('speed').value;
        if(index()!==target)draw();
    }
    stamp=now;
    requestAnimationFrame(animate);
}
function play(flag){
    playing=flag;
    stamp=0;
    $('play').textContent=flag?'暂停':'播放';
}
function jump(n){play(false);at=((n+180)%180)/30;return draw()}
function change(){draw()}
$('play').onclick=stage.onclick=()=>play(!playing);
$('restart').onclick=()=>{at=0;play(true);draw()};
$('prev').onclick=()=>jump(index()-1);
$('next').onclick=()=>jump(index()+1);
$('seek').oninput=()=>jump(+$('seek').value);
$('loop').onchange=()=>{
    const wasPlaying=playing;
    jump(target).then(()=>play(wasPlaying));
};
$('reset').onclick=()=>{
    for(const e of document.querySelectorAll('.sliders input'))e.value=e.defaultValue;
    draw();
};
$('focus').onclick=()=>{
    $('body').checked=$('front').checked=true;
    $('mode').value='hdr';
    for(const e of document.querySelectorAll('.sliders input'))e.value=e.defaultValue;
    jump(84);
};
for(const e of document.querySelectorAll('aside input,aside select'))e.oninput=change;
document.onvisibilitychange=()=>{stamp=0};
document.onkeydown=e=>{
    if(e.target.matches('select, .sliders input')||e.altKey||e.ctrlKey||e.metaKey)return;
    if(e.code==='Space')play(!playing);
    else if(e.key==='ArrowLeft'||e.key==='ArrowRight')jump(index()+(e.key==='ArrowRight'?1:-1));
    else return;
    e.preventDefault();
};
(async()=>{
    const jobs=[loadImage('roof',assets.roof)];
    for(const who of [assets.rien,assets.val])
        for(const [key,src]of Object.entries(who.images))jobs.push(loadImage(key,src));
    assets.old.forEach((src,i)=>jobs.push(loadImage(i,src)));
    await Promise.all(jobs);
    ready=true;
    await draw();
    requestAnimationFrame(animate);
})().catch(fail);
