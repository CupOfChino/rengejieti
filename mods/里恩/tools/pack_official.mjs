// 用已验收的离线素材生成正式播放清单。只读输入，输出目录必须是新目录。
// node tools/pack_official.mjs <新目录> [里恩-全武器官方高清目录]
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {gunzipSync,deflateSync,crc32} from 'node:zlib';
import {createHash} from 'node:crypto';
import {strict as assert} from 'node:assert';
const root=fileURLToPath(new URL('../',import.meta.url));
const base=process.argv[3]||path.join(root,'特效预览/里恩-全武器官方高清');
const dest=process.argv[2];
assert(dest,'需要新输出目录');
const page=fs.readFileSync(path.join(base,'index.html'),'utf8');
const data=JSON.parse(page.split('const clips=')[1].split(';const el=')[0]);
function read(id){
  const s=fs.readFileSync(path.join(base,'图层',id+'.js'),'utf8').trim();
  assert(s.startsWith('RIEN("'+id+'",'));
  return JSON.parse(s.slice(s.indexOf(',')+1,s.lastIndexOf(')')));
}
fs.mkdirSync(dest);
let part=0,blocks=[],offset=0,total=0;
const seen=new Map();
function flush(){
  if(!offset)return;
  fs.writeFileSync(path.join(dest,'official-'+part+'.part'),Buffer.concat(blocks));
  part++;total+=offset;offset=0;blocks=[];
}
function put(b){
  const hash=createHash('sha256').update(b).digest('hex');
  if(seen.has(hash))return seen.get(hash);
  assert(b.length<=2097152,'单帧超过分块限制');
  if(offset+b.length>2097152)flush();
  const ref=[part,offset,b.length];seen.set(hash,ref);blocks.push(b);offset+=b.length;return ref;
}
function chunk(name,data){
  const a=Buffer.alloc(12+data.length);
  a.writeUInt32BE(data.length);a.write(name,4);data.copy(a,8);
  a.writeUInt32BE(crc32(a.subarray(4,-4)),a.length-4);return a;
}
// Unity 的 SpriteRenderer 只有一个颜色层。将预乘颜色与加色相加，再恢复直通 alpha。
// 使用原始 150 像素/单位采样和原透明边界，避免整屏图或把不同落点烘在一起。
function png(w,h,src){
  const stride=w*4+1,raw=Buffer.alloc(stride*h),count=src.readUInt32LE();
  assert.equal(src.length,src.readUInt32LE(4));
  let p=8;
  for(let j=0;j<count;j++){
    const start=src.readUInt32LE(p),end=start+src.readUInt32LE(p+4);p+=8;
    assert(end<=w*h);
    for(let u=start;u<end;u++,p+=7){
      const q=4*u+1+Math.floor(u/w);
      const a=src[p+3],r=Math.min(255,Math.round(src[p]*a/255)+src[p+4]),
            g=Math.min(255,Math.round(src[p+1]*a/255)+src[p+5]),
            b=Math.min(255,Math.round(src[p+2]*a/255)+src[p+6]);
      const opacity=Math.max(a,r,g,b);
      if(!opacity)continue;
      raw[q]=Math.round(255*r/opacity);raw[q+1]=Math.round(255*g/opacity);
      raw[q+2]=Math.round(255*b/opacity);raw[q+3]=opacity;
    }
  }
  assert.equal(p,src.length);
  const standard=deflateSync(raw,{level:6}),quick=deflateSync(raw,{level:3});
  const ih=Buffer.alloc(13);ih.writeUInt32BE(w);ih.writeUInt32BE(h,4);ih[8]=8;ih[9]=6;
  return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',ih),
    chunk('IDAT',standard.length<quick.length?standard:quick),chunk('IEND',Buffer.alloc(0))]);
}
// 取所有出招路径能播到的最远位置。末段保留收势，含同时用作中途段的 S3-3。
const finish={S1:2,S2:2,S3:3,S4:3,S5:2,S6:3,S7:2,S8:3,S9:3,S10:1};
const sheets={},moves={},need=new Map(),keepUntil=new Map(),poses=new Map();
const power={S1:.89,S2:.83,S3:.80,S4:.78,S5:.76,S6:1.01,S7:1.27,S8:1.36,S9:.86,S10:.80};
const body={1347:read('body1347'),1348:read('body1348')};
for(const m of Object.values(data)){
  if(!m.group.startsWith('S'))continue;
  const at=kind=>m.events.filter(e=>e.kind===kind),fx=at('fx'),hits=at('hit'),travel=at('move');
  const join=at('join')[0]?.t??m.end;
  assert(finish[m.group]&&Number.isInteger(m.number),m.key);
  const stop=m.number===finish[m.group]?m.end:join;
  const upper=m.group==='S4'&&m.number===1,thrust=m.group==='S4'&&m.number===2;
  const beats=[];
  for(const hit of hits){
    const count=hit.multi||1,cut=!!m.rift&&Math.abs(hit.t-m.rift)<.0001;
    const times=upper||thrust?fx.filter(e=>e.name.startsWith('Fx_Pierce')).map(e=>e.t)
       :Array.from({length:count},(_,i)=>hit.t+.1*i);
    for(const [i,t] of times.entries()){
      const weight=cut?1.04:upper?.125:thrust?[.50,.48,.49,.73][i]:count>1?(i===count-1?.43:.21):power[m.group]*(hits.length>1?.83:1);
      assert(Number.isFinite(weight));beats.push({t,weight,until:times.at(-1),multi:times.length>1,cut});
    }
  }
  beats.sort((a,b)=>a.t-b.t);
  assert(beats.length&&beats.at(-1).t<m.end,m.key);
  const layers=[];
  for(const e of fx){
    const core=!!m.rift&&e.name.startsWith('Fx_Hit_Ripper')&&Math.abs(e.t-m.rift)<.001;
    if((e.local&&!core)||e.t>=m.end)continue;
    const id=core?(m.form==='1347'?'mc3b1c63933':'m1877e19b4f'):e.id;
    if(!id)continue;
    const n=Math.max(0,Math.ceil(30*Math.min(e.duration,m.end-e.t)-.00001)-1);
    if(!n)continue;
    need.set(id,Math.max(need.get(id)||0,n));
    // 共用层按全部引用取最大值。给单精度边界留余量，且不超过原片帧数。
    const last=Math.max(0,Math.floor((Math.min(e.t+e.duration,stop)-e.t+.000002)*30));
    keepUntil.set(id,Math.max(keepUntil.get(id)||0,last));
    layers.push({t:e.t,end:e.t+e.duration,id,hit:e.name.startsWith('Fx_Hit'),dash:e.name==='Fx_Dash',ready:e.name==='Fx_Ready',core});
  }
  const art=[];
  for(const [lane,name] of ['body','Effect_01','Effect_02'].entries()){
    for(const seg of m.layers[name]||[]){
      const z=m.sprites[seg.sprite];if(!z)continue;
      const id='p'+z.form+'_'+seg.sprite;
      if(!poses.has(id))poses.set(id,[z.form,seg.sprite]);
      art.push({id,t:seg.t,end:seg.end,lane,px:z.pivot[0],py:z.pivot[1],ppu:z.ppu});
    }
  }
  const near=travel.findLast(e=>e.abs&&e.dist>0&&e.t<=hits[0].t+1e-6);
  moves[m.key]={end:m.end,join,rift:m.rift||0,upper,thrust,art,beats,layers,travel,first:hits[0].t,
    land:near?Math.max(hits[0].t,near.t+near.dur):0};
}
assert.equal(Object.keys(moves).length,56);
for(const [name,[form,id]] of poses){
  const b=Buffer.from(body[form][id],'base64');
  sheets[name]=[[...put(b),0,0,b.readUInt32BE(16),b.readUInt32BE(20)]];
}
flush();
let k=0;
for(const [id,limit] of need){
  const frames=read(id);
  assert(frames.length>=limit,id);
  const keep=Math.min(limit,keepUntil.get(id));
  assert(keep>0,id);
  sheets[id]=frames.slice(0,keep).map(([x,y,w,h,n,src])=>n?
    [...put(png(w,h,gunzipSync(Buffer.from(src,'base64')))),x,y,w,h]:[]);
  if(++k%10===0)console.log('特效层',k,need.size,'累计 MiB',Math.round(total/1048576));
}
flush();
fs.writeFileSync(path.join(dest,'official-index.part'),JSON.stringify({version:1,parts:part,moves,sheets}));
console.log('官方动作',Object.keys(moves).length,'姿势',poses.size,'特效',need.size,'独立图像',seen.size,'块',part,'体积 MiB',total/1048576);
