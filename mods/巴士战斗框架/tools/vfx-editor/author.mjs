import path from 'node:path';
import fs from 'node:fs/promises';
import { locate } from './catalog.mjs';

// 仓库内仍可直接使用原来的角色分镜与测试宿主。发布包没有维护脚本，缺配置时只读。
export async function openEditor(repo) {
  const config = path.join(repo,'tools','作者配置.json');
  const source = await fs.readFile(config,'utf8').catch(e=>{if(e.code!=='ENOENT')throw e;return null;});
  const original = source===null && await fs.stat(path.join(repo,'tools','vfx-editor','sync-bus.mjs')).then(s=>s.isFile(),()=>false)
    && await fs.stat(path.join(repo,'mods','boss战 瓦伦希娜')).then(s=>s.isDirectory(),()=>false);
  if(original) return {
    paths:await locate(repo),temp:path.join(repo,'mods','可视化攻击目标','temp','特效编辑器缓存'),
    root:path.join(repo,'mods','boss战 瓦伦希娜'),author:false,skills:null
  };
  const data = source===null ? {} : JSON.parse(source.replace(/^\uFEFF/,''));
  const resolve = name=>name && typeof name==='string' ? path.resolve(path.dirname(config),name) : null;
  const game = resolve(data.game || process.env.DEPERSONAL_GAME);
  const project = resolve(data.mod);
  const temp=path.join(repo,'temp','特效编辑器缓存');
  const directory = async p=>!!p && await fs.stat(p).then(s=>s.isDirectory(),()=>false);
  const validGame = game && await directory(path.join(game,'Depersonalization-Release_Data','Managed'));
  const validMod = project && await directory(project) && project!==repo && project!==game;
  const root=validMod ? project : path.join(temp,'未选择角色');
  const skills = new Map(Object.entries(data.skills??{}));
  for(const [id,name] of skills) {
    if(!/^[1-9][0-9]{0,9}$/.test(id)||Number(id)>2147483647||typeof name!=='string'||!name.trim())
      throw Error('请检查 tools/作者配置.json 的技能编号和名称');
  }
  const paths = data.scanLibrary===true ? await locate(repo) : {repo,workshop:[],local:null};
  paths.game=validGame ? game : null;
  paths.authorMod=validMod ? root : null;
  paths.projectOnly=data.scanLibrary!==true;
  const reason=!validGame?'请在 tools/作者配置.json 中接入游戏根目录，才能保存语音和音效。':
    !validMod?'请在 tools/作者配置.json 中指定已存在的角色模组工程。':
    !skills.size?'请在 tools/作者配置.json 的 skills 填入自己的技能编号和名称。':'';
  return {author:true,root,temp,paths,skills,reason};
}

export function authorPage(html,editor) {
  const escape=text=>text.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;');
  const options=Array.from(editor.skills,([id,name])=>'<option value="'+id+'">'+escape(name)+'</option>').join('');
  const note=editor.reason || '音轨保存到 '+editor.root+' 下的 resource/skill-audio。游戏中播放需要角色插件读取。';
  return html.replace(/<optgroup label="瓦伦希娜">[\s\S]*?<\/select>/,()=>
    '<optgroup label="我的角色">'+options+'</optgroup></select>')
    .replace('<select id="sound-skill">','<select id="sound-skill" data-author="true"'+(editor.reason?' data-readonly="true"':'')+'>')
    .replace('<h2 id="audio-heading">演示音效</h2>',()=>'<h2 id="audio-heading">语音与音效</h2><p>'+escape(note)+'</p>');
}
