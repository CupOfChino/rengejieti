import path from 'node:path';
import fs from 'node:fs/promises';
import { randomUUID } from 'node:crypto';
import { locate, gameLayout } from './catalog.mjs';

export const directory = async p=>!!p && await fs.stat(p).then(s=>s.isDirectory(),()=>false);
export const inside=(base,file)=>{
  const rel=path.relative(base,file);
  return rel!=='..' && !rel.startsWith('..'+path.sep) && !path.isAbsolute(rel);
};
export async function protectedFolder(folder,workshop){
  const actual=await fs.realpath(folder).catch(()=>path.resolve(folder));
  for(const dir of [path.resolve(folder),actual]){
    if(/(?:^|\/)(?:workshop\/content|工坊待上传|pack\/items)(?:\/|$)/i.test(dir.split(path.sep).join('/')))return true;
    for(const w of workshop)if(inside(w,dir))return true;
  }
  return false;
}

// 写入前逐层检查。普通工程不能通过目录联接把音轨或配置重定向到其他订阅。
export async function checkTarget(root,target){
  if(!inside(root,target))throw Error('写入位置超出工作目录');
  let current=root;
  for(const name of path.relative(root,target).split(path.sep)){
    current=path.join(current,name);
    const stat=await fs.lstat(current).catch(e=>{if(e.code!=='ENOENT')throw e;});
    if(!stat)break;
    if(stat.isSymbolicLink())throw Error('写入路径包含目录联接或符号链接，请选择普通工作目录');
  }
}

// 仓库内仍可直接使用原来的角色分镜与测试宿主。发布包没有维护脚本，缺配置时只读。
export async function openEditor(repo, draft) {
  const requested = process.env.VFX_AUTHOR_CONFIG;
  const config = requested ? path.resolve(requested) : path.join(repo,'tools','作者配置.json');
  const source = draft ?? await fs.readFile(config,'utf8').catch(e=>{if(requested||e.code!=='ENOENT')throw e;return null;});
  const original = source===null && await fs.stat(path.join(repo,'tools','vfx-editor','sync-bus.mjs')).then(s=>s.isFile(),()=>false)
    && await fs.stat(path.join(repo,'mods','boss战 瓦伦希娜')).then(s=>s.isDirectory(),()=>false);
  if(original) return {
    paths:await locate(repo),temp:path.join(repo,'mods','可视化攻击目标','temp','特效编辑器缓存'),
    root:path.join(repo,'mods','boss战 瓦伦希娜'),author:false,skills:null
  };
  const data = source===null ? {} : JSON.parse(source.replace(/^\uFEFF/,''));
  const resolve = name=>name && typeof name==='string' ? path.resolve(path.dirname(config),name) : null;
  const detected=await locate(repo);
  const game=resolve(data.game) || detected.game;
  const project = resolve(data.mod);
  const validGame=await gameLayout(game);
  const validMod=project && await directory(project) && path.relative(repo,project)!=='' &&
    !(game && inside(game,project)) && !(await protectedFolder(project,detected.workshop));
  const temp=path.join(requested&&validMod?project:repo,'temp','特效编辑器缓存');
  const readonly=await protectedFolder(path.dirname(config),detected.workshop) ||
    (!requested && await fs.stat(path.resolve(repo,'../../tools/vfx-editor/sync-bus.mjs')).then(s=>s.isFile(),()=>false));
  const blocked=readonly?'请将整个 tools 文件夹复制到自己的工作目录，再从副本启动编辑器。':'';
  const root=validMod ? project : path.join(temp,'未选择角色');
  const skills = new Map(Object.entries(data.skills??{}));
  for(const [id,name] of skills) {
    if(!/^[1-9][0-9]{0,9}$/.test(id)||Number(id)>2147483647||typeof name!=='string'||!name.trim())
      throw Error('请检查 tools/作者配置.json 的技能编号和名称');
  }
  const paths = data.scanLibrary===true && !readonly ? {...detected} : {repo,workshop:[],local:null};
  paths.game=validGame ? game : null;
  paths.authorMod=validMod ? root : null;
  // 只给素材库追加作者点名的本地工程。分镜、音源和音轨读写仍限定在主工程。
  paths.assetMods=validMod && Array.isArray(data.assetMods)
    ? data.assetMods.map(resolve).filter(dir=>dir && dir!==root && dir!==game && dir!==repo) : [];
  paths.projectOnly=readonly||data.scanLibrary!==true;
  paths.sourceAssets=data.sourceAssets===true;
  paths.modelIds=data.modelIds??{};
  const previews=new Map();
  for(const [id,file] of Object.entries(data.previews??{})){
    const full=path.resolve(root,file);
    const relative=path.relative(root,full);
    if(!skills.has(id)||relative.startsWith('..')||path.isAbsolute(relative)||!file.endsWith('.vfx.json'))
      throw Error('分镜路径必须指向当前角色工程内的 .vfx.json 文件');
    previews.set(id,full);
  }
  const reason=blocked || (!validMod?'请在「工程设置」中选择自己的角色工程。':
    !validGame?'请在「工程设置」中指定游戏根目录，才能保存音轨。':
    !skills.size?'请在「工程设置」中勾选技能。':'');
  // 数字键会按编号排序。作者可以单独指定菜单分组和组内顺序，已有音轨编号保持不变。
  const groups=new Map(), remaining=new Set(skills.keys());
  for(const [label,ids] of Object.entries(data.skillGroups??{})){
    if(!label.trim()||!Array.isArray(ids)||!ids.length)throw Error('请检查技能分组 '+label);
    const keys=ids.map(String);
    for(const key of keys)if(!remaining.delete(key))throw Error('分组中的技能编号重复或不存在 '+key);
    groups.set(label,keys);
  }
  if(remaining.size){
    const fallback=data.role||'我的角色';
    groups.set(fallback,[...(groups.get(fallback)??[]),...remaining]);
  }
  return {author:true,root,temp,paths,skills,reason,previews,note:data.note,role:data.role,groups,
    config,source,data,detected,game,project,blocked,token:randomUUID()};
}

export function authorPage(html,editor) {
  const escape=text=>text.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
  const options=Array.from(editor.groups,([label,ids])=>
    '<optgroup label="'+escape(label).replaceAll('"','&quot;')+'">'+ids.map(id=>
      '<option value="'+id+'">'+escape(editor.skills.get(id))+'</option>').join('')+'</optgroup>').join('');
  const note=editor.reason || editor.note || '音轨保存到 '+editor.root+' 下的 resource/skill-audio。游戏中播放需要角色插件读取。';
  return html.replace('<div class="actions">','<div class="actions"><button type="button" id="author-settings">工程设置</button>')
    .replace('<h2>添加特效</h2>','<div class="between"><h2>添加特效</h2><button type="button" id="library-settings">素材库设置</button></div>')
    .replace(/<optgroup label="瓦伦希娜">[\s\S]*?<\/select>/,()=>options+'</select>')
    .replace('<select id="sound-skill">','<select id="sound-skill" data-author="true" data-session="'+editor.token+'"'+(editor.reason?' data-readonly="true"':'')+'>')
    .replace('<h2 id="audio-heading">演示音效</h2>',()=>'<h2 id="audio-heading">语音与音效</h2><p>'+escape(note)+'</p>');
}
