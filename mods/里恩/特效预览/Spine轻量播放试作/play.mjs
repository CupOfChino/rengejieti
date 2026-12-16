import {inflateSync} from 'node:zlib';
import {readFileSync} from 'node:fs';
import {createHash} from 'node:crypto';
import {setImmediate as yieldTurn} from 'node:timers/promises';
import {prepareRig} from './mesh.mjs';
import {restore,encode} from './codec.mjs';

// 只从轻量包读入。播放前分批还原，避免在原速预览和拖动播放头时同步计算网格。
export async function unpack(file,progress=()=>{}){
  const data=readFileSync(file);
  if(data.toString('ascii',0,4)!=='RS01')throw Error('版本错误');
  const start=8+data.readUInt32LE(4);
  const get=([offset,len])=>data.subarray(start+offset,start+offset+len);
  const meta=buf=>JSON.parse(inflateSync(buf,{maxOutputLength:8*1024**2}));
  const {bones,project}=meta(data.subarray(8,start));
  const {rig,images}=meta(get(bones));
  for(const tex of Object.values(images))tex.alpha=Buffer.from(tex.alpha,'base64');
  const render=prepareRig(rig,images);
  let n=0;
  for(const item of project.imported){
    for(let i=0;i<item.frames.length;i++){
      const part=item.frames[i];
      let bytes;
      if(Array.isArray(part))bytes=get(part);
      else{
        const raw=restore(render(part.kind,part.frame),{...part,bytes:get(part.fix)});
        if(createHash('sha256').update(raw).digest('hex')!==part.hash)
          throw Error('像素核对失败 '+part.kind+' '+part.frame);
        bytes=encode(raw);
        if(++n%8===0){progress(n);await yieldTurn();}
      }
      item.frames[i]='data:image/png;base64,'+bytes.toString('base64');
    }
  }
  if(n!==248)throw Error('前后轨帧数不符');
  return project;
}
