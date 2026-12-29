// 全离线，两个本地示意素材仅写入审片网页。无需游戏、网络或目录依赖。
const fs=require('fs'),path=require('path');
const {script,root,work,Sheet,Spells}=require('./Baker.cjs');
const folder=path.join(root,'特效预览','全量验收');
const image=name=>fs.readFileSync(path.join(root,'tools',name+'.png')).toString('base64');
const media={hall:image('hall'),figures:image('figures')};
const thumbs=JSON.parse(fs.readFileSync(path.join(work,'thumbs.json'),'utf8'));
const ids=new Set(Sheet.map(s=>s.id));
if(ids.size!==70||Spells.length!==37||Sheet.filter(s=>s.status).length!==33)throw Error('演出表条目缺失');
for(const s of Sheet){
 const frames=s.marks.concat(s.status?[]:Array.from({length:8},(_,j)=>s.hit-2+j));
 if(new Set(s.marks).size!==8||frames.some(f=>!thumbs[s.id+'_'+f]||f<0||f>=s.total))throw Error('缺少缩略图 '+s.name);
}
let page=fs.readFileSync(path.join(__dirname,'Theatre.html'),'utf8');
for(const [token,val] of [['SOURCE',script],['MEDIA',JSON.stringify(media)],['THUMBS',JSON.stringify(thumbs)]]){
 const key='/*'+token+'*/';if(!page.includes(key))throw Error('缺少模板标记 '+token);page=page.replace(key,()=>val);
}
new Function(page.split('<script>')[1].split('</script>')[0]);
if(/(?:src|href)=["']https?:/i.test(page))throw Error('网页有外部依赖');
fs.writeFileSync(path.join(folder,'法术剧场.html'),page);
console.log('离线剧场',Spells.length,Sheet.length-Spells.length,'缩略图',Object.keys(thumbs).length);
