const fs=require('fs'),path=require('path'),{root,script,work,scene,Spells,createCanvas}=require('./Baker.cjs');
const {loadImage}=require(path.join(work,'node_modules/@napi-rs/canvas'));
const lookup=n=>fs.readFileSync(path.join(root,'特效预览',n),'utf8').split('<script>')[1].split(';(async()=>')[0].replaceAll('\r','');
async function main(){
 const images={hall:await loadImage(path.join(root,'tools/hall.png')),figures:await loadImage(path.join(root,'tools/figures.png'))};
 const draw=await scene(false);
 for(const [doc,ids] of [['法术剧场第三版/法术剧场-第三版.html',[14,16,6,23]],['四招样板第二版/四招剧场-第二版.html',[19]]]){
  const prior=lookup(doc),old=new Function(prior+'\nreturn createSpellStage')()(images,createCanvas);
  for(const id of ids){
   const s=Spells.find(s=>s.id===id),frames=new Set([...s.marks,...Array.from({length:8},(_,i)=>s.hit-2+i)]);
   const file=({14:'Stellar',16:'Pressure',6:'Malice',23:'Veil',19:'Eclipse'})[id];
   if(!prior.includes(fs.readFileSync(path.join(__dirname,file+'.js'),'utf8').replaceAll('\r','').trim()))throw Error('定稿绘制代码有差异 '+id);
   for(const f of frames){
    const a=createCanvas(1280,720),b=createCanvas(1280,720);
    draw(a.getContext('2d'),id,f);old(b.getContext('2d'),id,f);
    if(!a.data().equals(b.data()))throw Error(s.name+' 基线差异 '+f);
    await new Promise(res=>setImmediate(res));global.gc?.();
   }
   console.log(s.name,frames.size,'个关键帧与历史剧场像素相同');
  }
 }
}
main().catch(e=>{console.error(e);process.exitCode=1});