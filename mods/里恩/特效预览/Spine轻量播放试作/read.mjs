import {inflateSync} from 'node:zlib';
import {readFileSync} from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
export const home=path.dirname(fileURLToPath(import.meta.url));
export const base=path.resolve(home,'../Furioso-Replica 戴面具准备 Spine05');
export const source=path.join(base,'戴面具准备.vfx.json');
export const read=f=>JSON.parse(readFileSync(f,'utf8').replace(/^\uFEFF/,''));
export function png(buf){
  const width=buf.readUInt32BE(16),height=buf.readUInt32BE(20);
  if(buf.readUInt32BE(0)!==0x89504e47||buf.readUInt16BE(24)!==0x0806||buf[28]||width>1024||height>1024)
    throw Error('需要项目原生的非交错 RGBA8 PNG');
  const chunks=[];
  for(let p=8;p<buf.length;){
    const size=buf.readUInt32BE(p);
    if(buf.toString('ascii',p+4,p+8)==='IDAT')chunks.push(buf.subarray(p+8,p+8+size));
    p+=12+size;
  }
  const stride=width*4,raw=inflateSync(Buffer.concat(chunks),{maxOutputLength:height*(1+stride)});
  if(raw.length!==height*(1+stride))throw Error('PNG 尺寸异常');
  const data=new Uint8Array(stride*height);
  for(let y=0,s=0,p=0;y<height;y++){
    const op=raw[s++];
    if(op>4)throw Error('PNG 滤镜未知');
    for(let i=0;i<stride;i++,p++,s++){
      const a=i<4?0:data[p-4],b=y===0?0:data[p-stride],c=i<4||y===0?0:data[p-stride-4];
      let predictor;
      if(op===4){
        const pa=Math.abs(b-c),pb=Math.abs(a-c),pc=Math.abs(a+b-2*c);
        predictor=pa<=pb&&pa<=pc?a:pb<=pc?b:c;
      }else predictor=op===0?0:op===1?a:op===2?b:(a+b)>>1;
      data[p]=raw[s]+predictor;
    }
  }
  return {width,height,data};
}
export function loadRig(){
  const rig=read(process.env.RIEN_RIG||'D:/codexmcp/Furioso_AB_20261209/脚边修订05/B_关键帧/furioso.json');
  const images={};
  for(const slot of Object.values(rig.skins[0].attachments)){
    for(const [name,m] of Object.entries(slot)){
      if(m.type!=='mesh'||m.vertices.length!==m.uvs.length||!/^[\w-]+$/.test(name))throw Error('意外网格 '+name);
      if(images[name])continue;
      const {width,height,data}=png(readFileSync(path.join(base,'源工程','贴图',name+'.png')));
      const alpha=new Uint8Array(width*height);
      for(let p=0;p<alpha.length;p++){
        const i=4*p;
        if(data[i]!==255||data[i+1]!==255||data[i+2]!==255)throw Error('该版本的纹理不是白色遮罩 '+name);
        alpha[p]=data[i+3];
      }
      images[name]={width,height,alpha};
    }
  }
  return {rig,images};
}
