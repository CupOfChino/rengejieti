// node mods/巴士战斗框架/tests/Test-EditorSetup.mjs。只在框架 temp 生成副本，不启动游戏。
import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {Readable} from 'node:stream';
import {openEditor,authorPage,checkTarget} from '../tools/vfx-editor/author.mjs';
import {gameLayout} from '../tools/vfx-editor/catalog.mjs';
import {setupRequest} from '../tools/vfx-editor/setup.mjs';
import {previewPlugin} from '../tools/vfx-editor/bridge.mjs';

const root=path.resolve(path.dirname(fileURLToPath(import.meta.url)),'..');
const base=path.join(root,'temp');
await fs.mkdir(base,{recursive:true});
const tmp=await fs.mkdtemp(path.join(base,'作者配置测试-'));
const editorRoot=path.join(tmp,'工作副本');
const game=path.join(tmp,'模拟游戏'),mod=path.join(tmp,'角色');
const library=path.join(tmp,'workshop/content/1477070');
const other=path.join(library,'3801731500');
const write=async(file,data='')=>{
  await fs.mkdir(path.dirname(file),{recursive:true});
  await fs.writeFile(file,data,{flag:'wx'});
};
const config=path.join(editorRoot,'tools/作者配置.json');
const src=await fs.readFile(path.join(root,'tools/作者配置.json'),'utf8');
const env=process.env;
delete env.VFX_AUTHOR_CONFIG;
env.DEPERSONAL_GAME=game;env.DEPERSONAL_WORKSHOP=library;
const request=(editor,mode,data,activate)=>setupRequest(editor,mode,
  Readable.from([Buffer.from(JSON.stringify(data))]),async next=>()=>activate(next));
try{
  assert.deepEqual(JSON.parse(src),{game:'',mod:'',skills:{},scanLibrary:false});
  await write(config,src);
  await write(path.join(game,'Depersonalization-Release.exe'));
  await fs.mkdir(path.join(game,'Depersonalization-Release_Data/il2cpp_data'),{recursive:true});
  await fs.mkdir(path.join(tmp,'old/Depersonalization-Release_Data/Managed'),{recursive:true});
  assert.equal(await gameLayout(path.join(tmp,'old')),'Mono');
  assert.equal(await gameLayout(game),'IL2CPP');
  assert.equal(await gameLayout(tmp),'');
  assert.equal(await previewPlugin([library]),null);
  await write(path.join(other,'Bus/BusEnable.AttackTargetVisualizer.dll'));
  assert.equal(await previewPlugin([library]),null);
  await write(path.join(other,'Bus/AttackTargetVisualizer.dll.bytes'));
  assert.equal((await previewPlugin([library])).kind,'工坊版');
  const blank=await openEditor(editorRoot);
  assert.ok(blank.reason);assert.equal(blank.game,game);
  const table=path.join(mod,'Assets/Resources/Config/Game/BattleSkill');
  const row=id=>'\uFEFF'+JSON.stringify({Data:{value:{Id:id,Name:{InputText:'示例 <&> '+id}}}});
  await write(path.join(table,'02.txt'),row(22));await write(path.join(table,'01.txt'),row(11));
  await write(path.join(table,'bad.txt'),'{');
  const ask=await request(blank,'inspect',{mod});
  assert.deepEqual(ask.skills.map(s=>s.id),['11','22']);assert.match(ask.warning,/bad.txt/);
  assert.equal(ask.studio,false);assert.equal(ask.plugin,'工坊版');
  const input={game,mod,ids:['22'],scanLibrary:false};
  const before=await fs.readdir(other,{recursive:true});
  for(const patch of [{mod:other},{mod:game},{game:mod},{mod:editorRoot},{ids:[]},{ids:['11','11']},{ids:['23']}])
    await assert.rejects(request(blank,'save',{...input,...patch}));
  assert.equal(await fs.readFile(config,'utf8'),src);
  let applied;
  await request(blank,'save',input,next=>{applied=next;});
  assert.equal(applied.reason,'');assert.equal(applied.root,mod);
  assert.deepEqual([...applied.skills.keys()],['22']);
  const html=authorPage(await fs.readFile(path.join(root,'tools/vfx-editor/index.html'),'utf8'),applied);
  assert.match(html,/示例 &lt;&amp;&gt; 22/);assert.doesNotMatch(html,/示例 &lt;&amp;&gt; 11/);
  assert.doesNotMatch(html,/data-readonly="true"/);
  const reopened=await openEditor(editorRoot);
  assert.deepEqual(reopened.skills,applied.skills);
  await assert.rejects(request(blank,'save',input),/其他窗口/);
  await write(path.join(table,'duplicate.txt'),row(22));
  await assert.rejects(request(reopened,'inspect',{mod}),/重复/);
  await assert.rejects(checkTarget(mod,other));
  const link=path.join(mod,'resource');
  await fs.symlink(other,link,process.platform==='win32'?'junction':'dir');
  try{await assert.rejects(checkTarget(mod,path.join(link,'skill-audio/22.json')),/链接/);}
  finally{await fs.unlink(link);}
  assert.deepEqual(await fs.readdir(other,{recursive:true}),before);
  assert.equal(await fs.readFile(path.join(root,'tools/作者配置.json'),'utf8'),src);
  console.log('PASS 作者配置、旧版与新版路径、表校验、预览插件、空配置、写入范围及重开');
}finally{
  if(path.dirname(tmp)===base && path.basename(tmp).startsWith('作者配置测试-') && await fs.realpath(tmp)===tmp)
    await fs.rm(tmp,{recursive:true,force:true});
}
