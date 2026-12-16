// 用一次原工程对照，生成无外部素材引用的试作包。Node 22.15+。
import {writeFileSync,readFileSync,statSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {join} from 'node:path';
import {deflateSync} from 'node:zlib';
import {home,source,read,png,loadRig} from './read.mjs';
import {prepareRig,W,H} from './mesh.mjs';
import {compare,restore} from './codec.mjs';

const project=read(source),{rig,images}=loadRig(),render=prepareRig(rig,images);
const sha=data=>createHash('sha256').update(data).digest('hex');
const packed=object=>deflateSync(Buffer.from(JSON.stringify(object)),{level:7});
const metrics={original:statSync(source).size,reference:sha(readFileSync(source)),frames:0,sourcePng:0,unchangedPng:0,
  correction:0,peak:0,changed:0,abs:0,exact:0};
const chunks=[];
let pos=0;
function add(bytes){
  const location=[pos,bytes.length];pos+=bytes.length;chunks.push(bytes);return location;
}
const joint=packed({rig,images:Object.fromEntries(Object.entries(images).map(([k,v])=>
  [k,{...v,alpha:Buffer.from(v.alpha).toString('base64')}]))});
metrics.rig=joint.length;
const bones=add(joint);
const done=new Set();
for(const item of project.imported){
  const layer=project.layers.find(l=>l.asset===item.id);
  const kind=/^import-furioso-(floor|front)-[12]$/.exec(item.id)?.[1];
  const offset=Math.round(layer.start*30);
  item.frames=item.frames.map((uri,j)=>{
    if(!uri.startsWith('data:image/png;base64,'))throw Error('出现非 PNG 帧');
    const file=Buffer.from(uri.slice(uri.indexOf(',')+1),'base64');
    const frame=offset+j;
    if(!kind||frame>=124){
      metrics.unchangedPng+=file.length;
      return add(file);
    }
    const key=kind+'-'+frame;
    if(done.has(key))throw Error('重复帧 '+key);
    done.add(key);
    const {data,width,height}=png(file);
    if(width!==W||height!==H)throw Error('坐标系不符 '+key);
    const raw=render(kind,frame);
    const {bytes,lo,span,peak,changed,abs}=compare(data,raw);
    metrics.frames++;metrics.peak=Math.max(metrics.peak,peak);
    metrics.changed+=changed;metrics.abs+=abs;
    metrics.sourcePng+=file.length;metrics.correction+=bytes.length;
    const restored=restore(raw,{lo,span,bytes});
    if(!Buffer.from(restored.buffer).equals(data))throw Error('逐像素校验失败 '+key);
    metrics.exact++;
    if(metrics.frames%32===0)console.log('验证帧数',metrics.frames);
    return {kind,frame,lo,span,fix:add(bytes),hash:sha(data)};
  });
}
if(done.size!==248)throw Error('前后轨未覆盖全部准备帧');
const header=packed({bones,project});
const prefix=Buffer.alloc(8);prefix.write('RS01');prefix.writeUInt32LE(header.length,4);
const bundle=Buffer.concat([prefix,header,...chunks]);
metrics.package=bundle.length;
metrics.sameContainerReference=metrics.sourcePng+metrics.unchangedPng;
metrics.runtime=['mesh.mjs','codec.mjs','play.mjs'].reduce((s,f)=>s+statSync(join(home,f)).size,0);
metrics.packageSha256=sha(bundle);
console.log(JSON.stringify(metrics));
const out=process.argv[2]||home;
writeFileSync(join(out,'戴面具准备.rvfx'),bundle,{flag:'wx'});
writeFileSync(join(out,'体积与逐帧校验.json'),JSON.stringify(metrics,null,2)+'\n',{flag:'wx'});
