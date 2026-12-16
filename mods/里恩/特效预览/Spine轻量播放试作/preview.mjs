// 仅本机读取。复用仓库完整版编辑器的页面和播放器，不开放写音轨、挂载或上传。
import {createServer} from 'node:http';
import {readFileSync,existsSync,createReadStream} from 'node:fs';
import {createHash} from 'node:crypto';
import {spawn} from 'node:child_process';
import {join,resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {home,source,read} from './read.mjs';
import {unpack} from './play.mjs';

const editor=resolve(home,'../../../../tools/vfx-editor');
const {authorPage}=await import(pathToFileURL(join(editor,'author.mjs')));
const trial=join(home,'戴面具准备.rvfx'),stats=read(join(home,'体积与逐帧校验.json'));
const sha=file=>createHash('sha256').update(readFileSync(file)).digest('hex');
if(sha(trial)!==stats.packageSha256)throw Error('轻量包与校验记录不一致');
const original=existsSync(source)&&sha(source)===stats.reference;
const refText=original?'包括原版和试作，可在同一帧切换。':'原分镜已更新或不存在，仅打开试作。';
const html=authorPage(readFileSync(join(editor,'index.html'),'utf8'),{
  reason:'本次对照不改游戏和音轨。保存工程会导出标准逐帧版。',groups:new Map()
}).replace('人格解体 · 人物特效编辑器','里恩 · Spine 播放对照')
 .replace('人物特效编辑器','里恩 · 戴面具准备')
 .replace('特效预览。暂停后可拖动当前图层。','戴面具准备原版与试作对照')
 .replace('<div class="actions">','<span class="summary">54.26 MB → 40.53 MB　节省 25.3%</span><div class="actions">')
 .replace('<div class="transport">','<div class="frames"><button id="prev-step" disabled>上一帧</button><output id="now-frame"></output><button id="next-step" disabled>下一帧</button><small>准备 1–124 帧　冲步 125–133 帧</small></div><div class="transport">')
 .replace('<a class="button" href="/live">游戏预制体</a>','')
 .replace('<div class="skill-picker">','<div class="skill-picker" hidden>')
 .replace('<div class="actors">','<div class="actors" hidden>')
 .replace('<div class="preview">','<div class="preview"><div class="trial"><button id="original" '+(original?'':'hidden')+' disabled>原版</button><button id="light" disabled>Spine 试作</button><button id="cut" disabled>冲步前一帧</button><span id="compare">准备中…</span></div>');
const css='\n[hidden]{display:none!important} .trial{display:flex;align-items:center;gap:8px;padding:10px;flex-wrap:wrap} .trial span{font-size:13px;color:#bfdbd2} .trial button[aria-pressed=true]{background:#afe0ce;color:#0c302b} #review{display:none}';
const compareCSS=`
main{width:min(802px,100% - 24px);margin:12px auto}
h1{font-size:22px} header{margin-bottom:10px}
.workspace{display:block}
header .actions,aside,.preview section,footer{display:none}
#scene{pointer-events:none}
.summary,.frames small{color:var(--muted);font-size:13px}
.frames{display:flex;align-items:center;flex-wrap:wrap;gap:10px;padding:10px 12px 0}
.frames output{min-width:90px;text-align:center;font-variant-numeric:tabular-nums}
.frames small,.trial span{margin-left:auto}
.frames button{padding:4px 10px}
`;
const modules=['app.mjs','style.css','audio.mjs','animation.mjs','scene.mjs','lucio-preview.mjs','zip.mjs'];
const start=performance.now();
console.log(refText+' 分批还原 248 帧，首次打开请稍候。');
const project=await unpack(trial,n=>{if(n%64===0||n===248)console.log(n+'/248');});
console.log('还原及校验耗时 '+((performance.now()-start)/1000).toFixed(2)+' 秒。');
const server=createServer((req,res)=>{
  const port=server.address().port;
  if(req.headers.host!=='127.0.0.1:'+port||req.method!=='GET'||req.headers['sec-fetch-site']==='cross-site')
    return res.writeHead(403).end();
  const file=req.url.split('?')[0].slice(1);
  const send=(body,mime='application/json')=>{
    res.writeHead(200,{'Content-Type':mime+'; charset=utf-8','Cache-Control':'no-store',
      'Content-Security-Policy':"default-src 'self'; img-src 'self' data: blob:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; object-src 'none'; base-uri 'none'"});
    res.end(body);
  };
  if(!file)return send(html,'text/html');
  if(file==='catalog')return send('{"assets":[],"notes":[],"loading":false}');
  if(file==='sounds')return send('[]');
  if(file==='trial')return send(JSON.stringify(project));
  if(file==='original'&&original){
    res.writeHead(200,{'Content-Type':'application/json','Cache-Control':'no-store'});
    return createReadStream(source).on('error',()=>res.destroy()).pipe(res);
  }
  if(!modules.includes(file))return res.writeHead(404).end();
  let text=readFileSync(join(editor,file),'utf8');
  if(file==='app.mjs')text+='\n'+readFileSync(join(home,'controls.mjs'),'utf8');
  if(file==='style.css')return send(text+css+compareCSS,'text/css');
  send(text,'text/javascript');
});
server.listen(0,'127.0.0.1',()=>{
  const url='http://127.0.0.1:'+server.address().port+'/';
  console.log(url+'  关闭此窗口会停止本次预览。');
  if(!process.argv.includes('--no-browser'))spawn('rundll32.exe',['url.dll,FileProtocolHandler',url],{stdio:'ignore',windowsHide:true}).on('error',()=>console.log('请打开上方地址'));
});
