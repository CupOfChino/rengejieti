import path from 'node:path';
import fs from 'node:fs/promises';
import {randomUUID} from 'node:crypto';
import {execFile} from 'node:child_process';
import {promisify} from 'node:util';
import {gameLayout,assetStudio} from './catalog.mjs';
import {previewPlugin} from './bridge.mjs';
import {openEditor,directory,inside,protectedFolder,checkTarget} from './author.mjs';

const exists=file=>fs.stat(file).then(s=>s.isFile(),()=>false);
const numberId=id=>/^[1-9]\d{0,9}$/.test(id)&&Number(id)<=2147483647;
const picker=String.raw`
Add-Type -AssemblyName System.Windows.Forms
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$dialog=New-Object System.Windows.Forms.FolderBrowserDialog
$dialog.ShowNewFolderButton=$false
$dialog.Description=$env:VFX_PICK_TITLE
try {
  if($dialog.ShowDialog() -eq [System.Windows.Forms.DialogResult]::OK){
    [Console]::Write($dialog.SelectedPath)
  }
} finally { $dialog.Dispose() }
`;
async function chooseFolder(field){
  if(process.platform!=='win32')throw Error('请直接粘贴目录的完整路径。');
  // 路径仅从对话框返回。网页输入不会拼进 PowerShell 命令。
  const exe=path.join(process.env.SystemRoot,'System32','WindowsPowerShell','v1.0','powershell.exe');
  const title=field==='game'?'选择《人格解体》安装目录':'选择自己的角色模组工程根目录';
  try{
    const {stdout}=await promisify(execFile)(exe,['-NoProfile','-NonInteractive','-STA','-WindowStyle','Hidden','-Command',picker],
      {windowsHide:true,env:{...process.env,VFX_PICK_TITLE:title}});
    return stdout;
  }catch{throw Error('无法打开目录选择器，请直接粘贴完整路径。');}
}

function folder(input){
  if(typeof input!=='string')throw Error('目录格式无效');
  const value=input.trim().replace(/^"(.*)"$/,'$1');
  if(!value)return null;
  if(!path.isAbsolute(value)||/^[\\/]{2}|[\x00-\x1f]/.test(value))throw Error('请粘贴本机目录的完整路径。');
  return path.normalize(value);
}

async function readSkills(root,sourceAssets){
  const resources=path.join('Assets','Resources');
  const candidates=[path.join(root,'Project_Depersonal',resources),path.join(root,resources)];
  if(sourceAssets)candidates.reverse();
  const rows=new Map(),warnings=[];
  for(const base of candidates){
    const dir=path.join(base,'Config','Game','BattleSkill');
    if(!await directory(dir))continue;
    await checkTarget(root,dir);
    const entries=await fs.readdir(dir,{withFileTypes:true});
    const files=entries.filter(item=>item.isFile()&&/\.(txt|json)$/i.test(item.name));
    if(!files.length)continue;
    for(const {name} of files){
      let row;
      try{
        const filename=path.join(dir,name);
        if((await fs.stat(filename)).size>4*1024*1024)throw Error();
        const data=JSON.parse((await fs.readFile(filename,'utf8')).replace(/^\uFEFF/,''));
        row=data?.Data?.value;
        if(!numberId(String(row?.Id)))throw Error();
      }catch{warnings.push(name);continue;}
      const id=String(row.Id);
      if(rows.has(id))throw Error('BattleSkill 中有重复的技能编号 '+id+'，请先核对表文件。');
      const title=typeof row.Name==='string'?row.Name:row.Name?.InputText;
      rows.set(id,typeof title==='string'&&title.trim()?title.trim():row.Name?.TarKey||'技能 '+id);
    }
    break;
  }
  return {rows,warnings};
}

async function inspect(editor,body){
  const game=folder(body.auto===true?editor.detected.game??'':body.game??editor.game??''),mod=folder(body.mod??editor.project??'');
  const {repo}=editor.paths;
  const {workshop}=editor.detected;
  const layout=await gameLayout(game);
  const plugin=await previewPlugin(workshop);
  const info={
    game:game??'',mod:mod??'',auto:editor.detected.game??'',layout,
    scanLibrary:editor.data.scanLibrary===true,blocked:editor.blocked,
    node:process.versions.node,studio:await exists(assetStudio(repo)),
    packed:!!layout && await exists(path.join(game,'Depersonalization-Release_Data','resources.assets')),
    plugin:plugin?.kind??'',skills:[],warning:'',issue:''
  };
  if(!mod)return info;
  if(!await directory(mod))info.issue='找不到角色目录，请选择已有的工程。';
  else if(await protectedFolder(mod,workshop))info.issue='请选择自己的源码副本，不能写入工坊订阅或发布包。';
  else if(!path.relative(repo,mod)||(game && inside(game,mod))||await gameLayout(mod))
    info.issue='请另选角色模组根目录，不能使用游戏或编辑器目录。';
  if(info.issue)return info;
  const same=editor.project && !path.relative(editor.project,mod);
  const {rows,warnings}=await readSkills(mod,same&&editor.data.sourceAssets);
  if(warnings.length)info.warning='已跳过 '+warnings.length+' 份无效技能表，例如 '+warnings[0]+'。';
  // 手工维护的技能可以继续使用，但新工程不能借用旧工程的编号。
  if(same)for(const [id,label] of editor.skills)rows.set(id,label);
  info.skills=[...rows].sort((a,b)=>Number(a[0])-Number(b[0])).map(([id,name])=>({
    id,name,selected:!!same&&editor.skills.has(id)
  }));
  if(!info.skills.length)info.issue='未找到技能。请选择包含 Project_Depersonal/Assets/Resources/Config/Game/BattleSkill 或 Assets/Resources/Config/Game/BattleSkill 的角色工程。';
  return info;
}

async function saveConfig(editor,body,prepare){
  if(editor.blocked)throw Error(editor.blocked);
  const info=await inspect(editor,body);
  if(!info.layout)throw Error('请核对游戏根目录，应能看到 Depersonalization-Release_Data。');
  if(info.issue)throw Error(info.issue);
  if(!info.mod||!Array.isArray(body.ids)||!body.ids.length||typeof body.scanLibrary!=='boolean')throw Error('请选择角色工程并至少勾选一项技能。');
  const skills=Object.fromEntries(info.skills.filter(item=>body.ids.includes(item.id)).map(item=>[item.id,item.name]));
  if(Object.keys(skills).length!==body.ids.length)throw Error('技能表已变化，请重新读取后再勾选。');
  const data={...editor.data,game:info.game,mod:info.mod,scanLibrary:body.scanLibrary,skills};
  if(editor.project && path.relative(editor.project,info.mod) &&
      ['previews','modelIds','assetMods','skillGroups','role','sourceAssets'].some(k=>editor.data[k]!=null))
    throw Error('当前配置含角色专属设置。更换角色请使用新的空白工作副本，以免丢失原设置。');
  const text=JSON.stringify(data,null,2)+'\n';
  const next=await openEditor(editor.paths.repo,text);
  if(next.reason)throw Error(next.reason);
  const activate=await prepare(next);
  const config=editor.config;
  const token=randomUUID();
  const pending=config+'.'+token+'.tmp';
  const backup=config+'.'+token+'.bak';
  await checkTarget(path.dirname(config),config);
  const old=await fs.readFile(config,'utf8').catch(e=>{if(e.code!=='ENOENT')throw e;return null;});
  if(old!==editor.source)throw Error('配置已被其他窗口修改，请重启编辑器后重试。');
  if(old!==text){
    if(old!==null)await fs.writeFile(backup,old,{flag:'wx'});
    try{
      await fs.writeFile(pending,text,{flag:'wx'});
      await fs.rename(pending,config);
      if(await fs.readFile(config,'utf8')!==text)throw Error('配置写入校验失败，原配置备份已保留。');
      if(old!==null)await fs.unlink(backup);
    }finally{await fs.rm(pending,{force:true});}
  }
  activate();
  return {saved:true};
}

export async function setupRequest(editor,action,request,prepare){
  let size=0;
  const chunks=[];
  for await(const chunk of request){
    size+=chunk.length;
    if(size>128*1024)throw Error('配置请求过大');
    chunks.push(chunk);
  }
  const input=JSON.parse(Buffer.concat(chunks).toString('utf8'));
  if(action==='browse')return {path:await chooseFolder(input.field)};
  if(action==='inspect')return inspect(editor,input);
  if(action==='save')return saveConfig(editor,input,prepare);
  throw Error('设置操作无效');
}
