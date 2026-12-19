// 维护入口。离线版的源模板放在本地编辑器旁，运行时不需要 Node。
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { createHash } from 'node:crypto';
import { Script } from 'node:vm';
const root = path.dirname(fileURLToPath(import.meta.url));
const mod = path.resolve(root, '../../mods/巴士战斗框架');
const output = path.join(mod, '特效编辑器.html');
const index = path.join(root, 'bus-sync.json');
const template = 'bus-edition.template.html';
const read = file => fs.readFileSync(file, 'utf8').replace(/^\uFEFF/,'').replace(/\r\n/g,'\n');
const hash = text => createHash('sha256').update(text).digest('hex');
const item = file => read(path.join(root,file));
const animation = item('animation.mjs').replace(/^export /gm, '');
const html = item(template).replace('__CORE__', ()=>animation);
const script = html.match(/<script>([\s\S]+?)<\/script>/)?.[1];
if (!script || !script.includes('function drawLayer(') || !script.includes('function sample(')) throw Error('编辑器模板缺少公共绘制或位移逻辑');
new Script(script);
const full = ['Agent自查指南.md','animation.mjs','app.mjs','audio.mjs','author.mjs','bridge.mjs','catalog.mjs',
  'check-scene.mjs','index.html','live.html','live.mjs','lucio-preview.mjs','lucio-projects.mjs',
  'reviews.mjs','scene.mjs','server.mjs','setup.mjs','setup-ui.mjs','skill-projects.mjs','style.css','zip.mjs','../打开特效编辑器.cmd'];
const unknown=fs.readdirSync(root).filter(f=>/\.(mjs|css|html)$/.test(f)&&!full.includes(f)&&![template,'sync-bus.mjs'].includes(f));
if(unknown.length)throw Error('请先核对并登记新模块 '+unknown.join('、'));
const keys = [template,...full];
const dest=name=>path.resolve(mod,'tools','vfx-editor',name);
const different=full.filter(k=>!fs.existsSync(dest(k))||read(dest(k))!==item(k));
const saved = fs.existsSync(index) ? JSON.parse(read(index)) : {};
const next = Object.fromEntries(keys.map(name=>[name,hash(item(name))]));
next.output = hash(html);
const old = fs.existsSync(output) ? read(output) : null;
const changed = keys.filter(k=>saved[k] !== next[k]);
const review = changed.filter(k=>![template,'animation.mjs'].includes(k));
function store(file, value) {
  fs.mkdirSync(path.dirname(file),{recursive:true});
  const before = fs.existsSync(file) ? fs.readFileSync(file) : null;
  if (before && read(file) === value) return;
  const dir = path.join(mod,'temp','编辑器同步');
  fs.mkdirSync(dir,{recursive:true});
  const backup=path.join(dir,path.basename(file)+'.'+process.pid+'.bak');
  if(before){
    fs.writeFileSync(backup,before,{flag:'wx'});
    if(!fs.readFileSync(backup).equals(before)) throw Error('备份校验失败');
  }
  try {
    fs.writeFileSync(file,value,'utf8');
    if(read(file)!==value) throw Error('写入校验失败');
  } catch (e) { if(before)fs.copyFileSync(backup,file);throw e; }
  if(before)fs.unlinkSync(backup);
}
if(process.argv.includes('--write')){
  if(old!==null && hash(old)!==next.output && (!saved.output||saved.output!==hash(old)))
    throw Error('模组版有独立修改，先把改动合并回本地模板，再同步。');
  if(review.length && saved.output && !process.argv.includes('--reviewed'))
    throw Error('请先核对完整版变动并移植适用功能，完成后用 --write --reviewed 记录。变动文件 '+review.join('、'));
  for(const k of different){
    if(fs.existsSync(dest(k)) && hash(read(dest(k)))!==saved[k])
      throw Error('完整版副本有独立修改，请先合并 '+k);
  }
  for(const k of different)store(dest(k),item(k));
  store(output,html);
  store(index,JSON.stringify(next,null,2)+'\n');
} else if(different.length || changed.length || old!==html || saved.output!==next.output) {
  console.error('编辑器尚未同步。检查 '+([...new Set([...different,...changed])].join('、')||'模组中的特效编辑器.html')+'，执行 node tools/vfx-editor/sync-bus.mjs --write');
  process.exitCode=1;
}
if(!process.exitCode)console.log('巴士战斗框架完整版和离线版均与本地源一致 '+next.output.slice(0,12));
