import {deflateSync,inflateSync,crc32} from 'node:zlib';
import {W,H} from './mesh.mjs';

// 预测值和像素修正均为预乘 RGBA。只记录非空行，按通道压缩有符号差值。
const pixels=W*H;
export function compare(actual,pred){
  const delta=Buffer.alloc(pixels*4);
  let lo=pixels,hi=0,peak=0,changed=0,abs=0;
  for(let i=0;i<pixels;i++){
    const p=i*4,a=actual[p+3];
    if(!a&&!pred[p+3])continue;
    let diff=false;
    for(let c=0;c<4;c++){
      const target=c===3?a:Math.round(actual[p+c]*a/255);
      const err=target-pred[p+c];
      if(err){
        diff=true;
        peak=Math.max(peak,Math.abs(err));abs+=Math.abs(err);
        delta[i+c*pixels]=err;
        lo=Math.min(lo,i);hi=Math.max(hi,i+1);
      }
    }
    if(diff)changed++;
  }
  const span=Math.max(0,hi-lo);
  const parts=[0,1,2,3].map(c=>delta.subarray(c*pixels+lo,c*pixels+hi));
  const raw=Buffer.concat(parts);
  return {lo,span,bytes:deflateSync(raw,{level:5}),peak,changed,abs};
}
export function restore(buf,{lo,span,bytes}){
  const data=inflateSync(bytes,{maxOutputLength:4*pixels});
  if(data.length!==span*4||lo+span>pixels)throw Error('像素校正数据异常');
  for(let i=0;i<span;i++){
    const at=(i+lo)*4;
    for(let c=0;c<4;c++)buf[at+c]+=data[i+c*span];
  }
  for(let p=0;p<buf.length;p+=4){
    const a=buf[p+3];
    for(let c=0;c<3;c++)buf[p+c]=a?Math.min(255,Math.round(buf[p+c]*255/a)):0;
  }
  return buf;
}
function chunk(type,body){
  const header=Buffer.alloc(8),crc=Buffer.alloc(4);
  header.writeUInt32BE(body.length);header.write(type,4);
  crc.writeUInt32BE(crc32(body,crc32(header.subarray(4))));
  return Buffer.concat([header,body,crc]);
}
// 把运行时内存帧交给原版编辑器的 PNG 接口，不落盘。
export function encode(data){
  const stride=W*4;
  const scan=Buffer.alloc((stride+1)*H);
  for(let y=0;y<H;y++)scan.set(data.subarray(y*stride,(y+1)*stride),y*(stride+1)+1);
  const ihdr=Buffer.alloc(13);
  ihdr.writeUInt32BE(W);ihdr.writeUInt32BE(H,4);ihdr[8]=8;ihdr[9]=6;
  return Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',ihdr),
    chunk('IDAT',deflateSync(scan,{level:3})),chunk('IEND',Buffer.alloc(0))]);
}
