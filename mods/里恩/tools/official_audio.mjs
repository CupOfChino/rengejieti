// 从离线预览重建正式分镜音轨。node tools/official_audio.mjs [ffmpeg 路径]
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {spawnSync} from 'node:child_process';

const root = fileURLToPath(new URL('../', import.meta.url));
const preview = path.join(root, '特效预览/里恩-全武器官方高清');
const resources = path.join(root, 'resource');
const read = file => fs.readFileSync(file,'utf8').replace(/^\uFEFF/,'');
const html = read(path.join(preview,'index.html'));
const clips = JSON.parse(html.match(/^const clips=(.+?);const el=/m)[1]);
const lines = JSON.parse(read(path.join(resources,'voice-subtitles.json'))).lines;
const byId = new Map(lines.map(line => [line.id,line]));
const ffmpeg = process.argv[2] || process.env.FFMPEG || 'ffmpeg';
const cache = new Map(), tracks = {};
const extra = '04 战斗音效/官方原声';

function ff(input, args) {
    const job = spawnSync(ffmpeg, ['-v','error','-nostdin','-threads','1','-i','pipe:0',
        '-filter_threads','1','-threads','1',...args,'pipe:1'],
        {input, windowsHide:true, maxBuffer:8*1024*1024});
    if(job.error || job.status) throw job.error || Error(String(job.stderr));
    return job.stdout;
}
function energy(b, start=0, end=b.length) {
    let sum=0;
    for(let i=start;i<Math.min(b.length,end);i+=2) sum+=b.readInt16LE(i)**2;
    return sum;
}
function source(event) {
    const {id,name}=event;
    if(cache.has(id)) return cache.get(id);
    const js=read(path.join(preview,'图层',id+'.js')).trim();
    const [key,base64]=JSON.parse('['+js.slice('RIEN('.length,-2)+']');
    const wav=Buffer.from(base64,'base64');
    if(key!==id || wav.toString('ascii',36,40)!=='data' || wav.readUInt16LE(20)!==1 || wav.readUInt16LE(34)!==16)
        throw Error('采样格式不符 '+id);
    const pcm=wav.subarray(44), channels=wav.readUInt16LE(22), hz=wav.readUInt32LE(24);
    const line=byId.get(name);
    // 同名换手素材有三个变体，均与预览 a20 的波形不符。9 号换手仍用 886210。
    const local=!!line && name!=='indexfather_2_2-1';
    const file=local ? line.file : extra+'/'+name+'.ogg';
    const dest=path.join(resources,'sound',file);
    const existing=fs.existsSync(dest);
    if(local&&!existing) throw Error('缺失模组音源 '+file);
    const ogg=existing ? fs.readFileSync(dest) : ff(wav,['-c:a','libvorbis','-q:a','7','-f','ogg']);
    // 以 10 ms 的能量包络核对同名音源，逐条还原官方采样的响度。原文件保持不变。
    const decoded=ff(ogg,['-ac',String(channels),'-ar',String(hz),'-f','s16le']);
    const step=Math.round(hz/100)*channels*2;
    let similarity=0;
    for(let i=0;i<Math.min(pcm.length,decoded.length);i+=step)
        similarity+=Math.sqrt(energy(pcm,i,i+step)*energy(decoded,i,i+step));
    const a=energy(pcm), b=energy(decoded);
    if(!a || !b || similarity/Math.sqrt(a*b)<.975 || Math.abs(decoded.length-pcm.length)>5*step)
        throw Error('请复核音源 '+name);
    if(!existing) {
        fs.mkdirSync(path.dirname(dest),{recursive:true});
        fs.writeFileSync(dest,ogg,{flag:'wx'});
    }
    const result={file,volume:+Math.min(100,100*Math.sqrt(a/b)).toFixed(4)};
    if(line?.text) result.subtitle=line.text;
    cache.set(id,result);
    return result;
}
for(const m of Object.values(clips)) {
    tracks[m.key]=m.events.filter(e=>e.kind==='sfx'||e.kind==='voice')
        .map(e=>({at:e.t,...source(e),...(e.kind==='voice'?{voice:true}:{})}));
}
// 作为独立的短资源嵌入，由 Sound.Official 按原始秒数切片。
const output=path.join(resources,'战斗/演出/999.bin'), data=JSON.stringify(tracks);
if(!fs.existsSync(output)) fs.writeFileSync(output,data,{flag:'wx'});
else if(read(output)!==data) throw Error('请先归档已有音轨表 '+output);
console.log(Object.keys(tracks).length+' 段，'+Object.values(tracks).flat().length+' 条声音事件，'+cache.size+' 个音源');
