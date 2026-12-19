// 仅作者版加载，仓库内的角色预览菜单保持原样。
export function setupDialog(isDirty){
  const get=id=>document.getElementById(id);
  const selector=get('sound-skill');
  const dialog=document.createElement('dialog');
  dialog.id='author-setup';
  dialog.setAttribute('aria-labelledby','setup-title');
  dialog.innerHTML=`
    <div class="setup-head">
      <h2 id="setup-title">工程设置</h2>
      <button id="setup-close" aria-label="关闭工程设置">×</button>
    </div>
    <div class="setup-body">
      <p class="setup-intro">选择游戏和自己的角色工程。勾选的技能可以载入分镜、保存音轨。</p>
      <div class="setup-label"><label for="setup-game">游戏目录</label><span id="setup-layout"></span></div>
      <div class="setup-row">
        <input id="setup-game" autocomplete="off" placeholder="粘贴 Depersonalization 文件夹路径">
        <button id="setup-auto">自动查找</button><button id="browse-game">浏览…</button>
      </div>
      <div class="setup-label"><label for="setup-mod">角色工程</label><span>请选择本地工作副本</span></div>
      <div class="setup-row">
        <input id="setup-mod" autocomplete="off" placeholder="包含 Project_Depersonal 或 Assets 的目录">
        <button id="browse-mod">浏览…</button><button id="setup-read">读取技能</button>
      </div>
      <div id="setup-options" hidden>
        <div class="setup-label"><label for="setup-filter">技能列表</label><span id="setup-count" aria-live="polite"></span></div>
        <div class="setup-row">
          <input id="setup-filter" type="search" placeholder="搜索技能名称或编号">
          <button id="setup-all">全选可见</button><button id="setup-none">清空可见</button>
        </div>
        <div id="setup-skills" role="group" aria-label="选择技能"></div>
      </div>
      <details id="setup-library">
        <summary>素材库与游戏预览 <span id="setup-scope"></span></summary>
        <label class="setup-toggle"><input id="setup-scan" type="checkbox">扫描游戏、工坊与本地素材库</label>
        <p>默认只扫描自己的工程。关闭扩展扫描也能编辑自有素材和音轨。</p>
        <p><b>原版打包帧</b>　<span id="setup-studio"></span></p>
        <p>读取 resources.assets 中的角色贴图和特效帧需指定游戏目录、开启扫描（scanLibrary），并自备 AssetStudioCLI。框架不提供解包工具。读取明文配置无需解包。</p>
        <code>tools-external/AssetStudioCLI/AssetStudioModCLI_net472_win32_64/AssetStudioModCLI.exe</code>
        <p><b>连接游戏预览</b>　<span id="setup-plugin"></span></p>
        <p>开启扫描，在游戏中启用「可视化攻击目标」3801731500，再从「游戏预制体」连接。检测到插件文件仅表示已安装。</p>
      </details>
      <p id="setup-message" role="status"></p>
    </div>
    <div class="setup-bottom"><span id="setup-node"></span><button id="setup-later">取消</button>
      <button class="primary" id="setup-save" disabled>保存并载入</button></div>`;
  document.body.append(dialog);
  const game=get('setup-game'),mod=get('setup-mod'),scan=get('setup-scan'),options=get('setup-options');
  const list=get('setup-skills'),filter=get('setup-filter'),save=get('setup-save'),message=get('setup-message');
  let info=null,busy=false;
  const selected=()=>Array.from(list.querySelectorAll('input:checked'),input=>input.value);
  function refresh(){
    const n=selected().length;
    get('setup-count').textContent='已选 '+n+' / '+(info?.skills.length??0);
    get('setup-scope').textContent=scan.checked?'扩展扫描':'仅当前工程';
    save.disabled=busy||!info||!!info.issue||!!info.blocked||!info.layout||!n;
  }
  function search(){
    const q=filter.value.trim().toLowerCase();
    let count=0;
    for(const row of list.querySelectorAll('label')){
      row.hidden=!row.textContent.toLowerCase().includes(q);
      if(!row.hidden)count++;
    }
    get('setup-no-match').hidden=!!count;
    get('setup-all').disabled=get('setup-none').disabled=!count;
  }
  function render(data,first){
    const keep=info&&info.mod===data.mod?new Set(selected()):null;
    info=data;
    game.value=data.game;
    mod.value=data.mod;
    if(first)scan.checked=data.scanLibrary;
    get('setup-node').textContent='Node.js '+data.node;
    get('setup-layout').textContent=data.layout?'已识别 · '+data.layout:'请选择游戏根目录';
    get('setup-studio').textContent=[data.packed?'已找到游戏资源':'未找到游戏资源',data.studio?'已找到解包工具':'未找到解包工具'].join(' · ');
    get('setup-plugin').textContent=data.plugin?'检测到'+data.plugin+'插件':'未找到插件';
    message.textContent=[data.blocked,data.issue,data.warning].filter(Boolean).join(' ');
    options.hidden=!data.skills.length;
    list.replaceChildren();
    for(const item of data.skills){
      const row=document.createElement('label'),input=document.createElement('input');
      const id=document.createElement('small'),name=document.createElement('span');
      input.type='checkbox';input.value=item.id;
      input.checked=keep?keep.has(item.id):item.selected;
      id.textContent=item.id;name.textContent=item.name;
      row.title=item.name;row.append(input,id,name);list.append(row);
    }
    const empty=document.createElement('p');
    empty.id='setup-no-match';empty.textContent='没有匹配的技能，请尝试其他名称或编号。';list.append(empty);
    filter.value='';search();refresh();
  }
  async function request(action,body){
    const response=await fetch('/setup/'+action,{method:'POST',headers:{
      'Content-Type':'application/json','X-Editor-Session':selector.dataset.session
    },body:JSON.stringify(body)});
    const result=await response.json();
    if(!response.ok)throw Error(result.error);
    return result;
  }
  async function run(fn){
    if(busy)return;
    busy=true;save.disabled=true;
    const controls=Array.from(dialog.querySelectorAll('input,button')).filter(el=>!el.disabled);
    for(const el of controls)el.disabled=true;
    try{await fn();}
    catch(error){message.textContent=error.message;}
    finally{for(const el of controls)el.disabled=false;busy=false;refresh();}
  }
  const fields=()=>({game:game.value,mod:mod.value});
  async function inspect(first=false,auto=false){
    message.textContent='正在检查目录和技能表…';
    const data=await request('inspect',first?{}:{...fields(),...(auto?{game:null,auto:true}:{})});
    render(data,first);
  }
  function open(library){
    if(busy)return;
    info=null;options.hidden=true;
    get('setup-library').open=library;
    dialog.showModal();
    dialog.querySelector('.setup-body').scrollTop=0;
    void run(()=>inspect(true));
  }
  get('author-settings').onclick=()=>open(false);
  get('library-settings').onclick=()=>open(true);
  get('setup-later').onclick=get('setup-close').onclick=()=>dialog.close();
  dialog.oncancel=e=>{if(busy)e.preventDefault();};
  get('setup-read').onclick=()=>run(()=>inspect());
  get('setup-auto').onclick=()=>run(()=>inspect(false,true));
  for(const [field,input] of [['game',game],['mod',mod]]){
    get('browse-'+field).onclick=()=>run(async()=>{
      const result=await request('browse',{field});
      if(result.path){input.value=result.path;await inspect();}
    });
    input.oninput=()=>{
      if(input===mod){info=null;options.hidden=true;}
      else{if(info)info.layout='';get('setup-layout').textContent='待核对';}
      message.textContent='粘贴路径后请点「读取技能」或按回车。';refresh();
    };
    input.onkeydown=e=>{if(e.key==='Enter')void run(()=>inspect());};
  }
  for(const [id,value] of [['setup-all',true],['setup-none',false]])get(id).onclick=()=>{
    for(const input of list.querySelectorAll('label:not([hidden]) input'))input.checked=value;
    refresh();
  };
  filter.oninput=search;
  scan.onchange=list.onchange=refresh;
  save.onclick=()=>run(async()=>{
    if(isDirty()&&!confirm('保存设置将重新载入编辑器，未保存的画布和音轨改动会丢失。继续吗？'))return;
    message.textContent='正在保存工作副本的配置…';
    await request('save',{...fields(),ids:selected(),scanLibrary:scan.checked});
    location.replace('/');
  });
  if(selector.dataset.readonly)open(false);
}
