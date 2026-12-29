// 60 Hz 正片按景别写入，状态为相位连续的 30 Hz 小幅循环。
// 每帧独立 Deflate，索引允许按游戏事件定位与跳帧，不解压整场。
const fs=require('fs'),path=require('path'),os=require('os'),z=require('zlib');
const root=path.resolve(__dirname,'../..'),work=path.join(root,'temp/full');
const {createCanvas,loadImage}=require(path.join(work,'node_modules/@napi-rs/canvas'));
os.setPriority(0,os.constants.priority.PRIORITY_BELOW_NORMAL);
const files=['Stage','Pressure','Wither','Stellar','Eclipse','Malice','Vermilion','Nightmare','Veil','Ember','Tarot','Dirge','Sanctum','Omen','Auras'];
const script=files.filter(n=>fs.existsSync(path.join(__dirname,n+'.js'))).map(n=>fs.readFileSync(path.join(__dirname,n+'.js'),'utf8')).join('\n');
const {Sheet,Spells,createSpellStage}=new Function(script+'\nreturn {Sheet,Spells,createSpellStage}')();
const folder=path.join(root,'resource');
async function scene(live=false){
 // 独立游戏导出进程不读取剧场的角色和背景图片。
 const images=live?{hall:createCanvas(4,4),figures:createCanvas(4,2)}:
   {hall:await loadImage(path.join(root,'tools/hall.png')),figures:await loadImage(path.join(root,'tools/figures.png'))};
 return createSpellStage(images,createCanvas);
}
const variants=s=>s.status===1059?[1,2,3,4,5,6]:[0];
const serial=(s,k)=>k&&k<6?4100+k:s.id;
async function encode(draw,s,k){
 const id=serial(s,k),rate=s.status?30:60,n=s.status?60:s.total,w=s.status?320:832,h=s.status?320:468,depth=s.status?1:2;
 const base=path.join(folder,id+'.bfx'),header=Buffer.alloc(32+4*(n*depth+1));
 if(fs.existsSync(base))throw Error('请先备份移走 '+base);
 const fd=fs.openSync(base,'wx');
 const start=Date.now();let canvas,ctx,pos=header.length,seen=0,inks=0,total=0;
 header.write('BSV2');
 [id,w,h,n,s.status?0:s.hit,rate,depth].forEach((a,j)=>header.writeInt32LE(a,4+j*4));
 try{
   fs.writeSync(fd,header);
   for(let i=0;i<n;i++){
    if(i%8===0){canvas=ctx=null;await new Promise(r=>setImmediate(r));global.gc?.();await new Promise(r=>setImmediate(r));canvas=createCanvas(w,h);ctx=canvas.getContext('2d')}
    for(let l=0;l<depth;l++){
     const pass=depth===1?1:l===0?-1:1;
     draw(ctx,s.id,i*(60/rate),pass,k?k*6:36);
     const src=canvas.data();
     const pixels=new Uint32Array(src.buffer,src.byteOffset,w*h);
     let j=0;while(j<pixels.length&&pixels[j]===0)j++;
     header.writeInt32LE(pos,32+(i*depth+l)*4);
     if(j===pixels.length)continue;
     const raw=Buffer.from(src);
     // Skia 的 data() 使用预乘透明度，转为 Unity 精灵着色器需要的直通颜色。
     for(let u=4*j;u<raw.length;u+=4){
       const alpha=raw[u+3];
       if(!alpha||alpha===255)continue;
       const mul=255/alpha;
       raw[u]=Math.min(255,raw[u]*mul+.5);raw[u+1]=Math.min(255,raw[u+1]*mul+.5);raw[u+2]=Math.min(255,raw[u+2]*mul+.5);
     }
     const data=z.deflateRawSync(raw,{level:1});
     if(i===s.hit||i===0||i===n-1){
       if(!z.inflateRawSync(data).equals(raw))throw Error('压缩错误');
     }
     if(!s.status&&i>=s.hit-2&&i<=s.hit+5)seen|=1<<(i-s.hit+2);
     fs.writeSync(fd,data);pos+=data.length;inks++;total+=raw.length;
    }
   }
   if(!inks||(!s.status&&seen!==255))throw Error('命中缺画面 '+id+' '+seen);
   header.writeInt32LE(pos,32+n*depth*4);
   fs.writeSync(fd,header,0,header.length,0);
 }finally{fs.closeSync(fd)}
 console.log(id,s.name,(Date.now()-start)/1000+'s',n,'帧',inks,'层帧',Math.round(pos/1024)+' KiB',Math.round(process.memoryUsage().rss/1048576)+' MiB');
}
if(require.main===module)(async()=>{
 const draw=await scene(true),ids=process.argv.slice(2);
 if(!ids.length)throw Error('需指定编号或 spells / auras / all');
 const group=Sheet.filter(s=>ids.includes('all')||ids.includes(String(s.id))||ids.includes(s.status?'auras':'spells'));
 if(!group.length)throw Error('找不到指定演出');
 for(const s of group)for(const k of variants(s))await encode(draw,s,k);
})().catch(e=>{console.error(e);process.exitCode=1});
module.exports={files,script,createCanvas,scene,root,work,Sheet,Spells};
