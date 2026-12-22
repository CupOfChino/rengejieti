// 在工作区从第五版 Spine 骨架取帧。成品只包含独立图片和时间表，不读伙伴或预览目录。
const engine=require('./spine-reader.cjs');
const fs=require('fs'),path=require('path'),{createCanvas,loadImage}=require('@napi-rs/canvas');
const out=path.resolve(process.argv[2]),R=path.resolve(__dirname,'../里恩'),V=R+'/特效预览/里恩步态-第五版',sd=R+'/resource/sd/左脸/';
const dir=out+'/frames',clips=[],cache=new Map();
fs.mkdirSync(dir,{recursive:true});
function save(c,id,x,y){
 // 只去掉外圈透明区域，保留脚底支点及两像素余量。剑尖低于地面时以双脚计算站位。
 const w=c.width,h=c.height,ctx=c.getContext('2d'),a=ctx.getImageData(0,0,w,h).data;
 let l=w,r=0,t=h,b=0,foot=0;
 for(let k=3;k<a.length;k+=4)if(a[k]){
   const p=k>>2,i=p%w,j=Math.floor(p/w);
   l=Math.min(l,i);r=Math.max(r,i+1);t=Math.min(t,j);b=j+1;
   if(a[k]>128&&i>=x-125&&i<x+130)foot=b;
 }
 if(!b)throw Error('空白帧 '+id);
 if(foot&&(/blade_/.test(id)||id.endsWith('hit')))y=foot;
 l=Math.max(0,Math.min(l,x)-2);t=Math.max(0,Math.min(t,y)-2);
 r=Math.min(w,Math.max(r,x)+2);b=Math.min(h,Math.max(b,y)+2);
 // 小人原画朝左，游戏的正向帧朝右。连同脚底支点一起反射，不影响独立头像。
 const cut=createCanvas(r-l,b-t),g=cut.getContext('2d');
 g.translate(cut.width,0);g.scale(-1,1);g.drawImage(c,-l,-t);
 c=cut;x=r-x;y-=t;
 if(x<0||x>c.width||y<0||y>c.height)throw Error('锚点越界 '+id);
 const png=c.toBuffer('image/png'),hash=require('crypto').createHash('sha256').update(png).digest('hex')+'_'+x+'_'+y;
 if(cache.has(hash))return cache.get(hash);
 fs.writeFileSync(dir+'/'+id+'.png',png);const spec=[id,x,y].join(',');
 cache.set(hash,spec);return spec;
}
function clip(name,loop,frames){
 const tokens=[];
 for(const [s,w] of frames){let a=tokens.at(-1);if(a&&a[0]===s)a[1]+=w;else tokens.push([s,w]);}
 clips.push([name,loop?1:0,...tokens.map(([id,count])=>id+','+count)].join('|'));
}
async function main(){
 const raw=JSON.parse(fs.readFileSync(V+'/源工程/Rien.json','utf8'));
 const base={},poses=R+'/resource/战斗/演出/',seq=JSON.parse(fs.readFileSync(poses+'sequence.json','utf8')).find(s=>s.key==='greatsword_masked_cleave');
 for(const f of fs.readdirSync(V+'/源工程/images'))base[f.slice(0,-4)]=await loadImage(V+'/源工程/images/'+f);
 fs.copyFileSync(R+'/resource/头像/rien_partner_portrait.png',dir+'/portrait.png');
 for(let open of [false,true]){
   const pre=open?'open_':'',images={...base};
   if(open){
     // 摘面具时只替换对应的头部和扶额上半身，腿与接地轨迹沿用同一套。
     const im=await loadImage(sd+'持柄与衔接/skill1_1.png');
     let face=createCanvas(126,126),q=face.getContext('2d');q.translate(-3,2);
     let mask=[3,-2,129,-2,129,118,97,118,89,108,81,115,64,123,54,122,34,111,4,109];
     q.beginPath();for(let i=0;i<mask.length;i+=2)q.lineTo(mask[i],mask[i+1]);q.closePath();q.clip();q.drawImage(im,0,0);images.mask=face;
     const dash=await loadImage(sd+'基础动作/move_#4196.png');
     let collar=createCanvas(140,128),d=collar.getContext('2d');d.drawImage(base.driveCollar,0,0);d.globalCompositeOperation='source-in';d.drawImage(dash,3,3);images.driveCollar=collar;
     for(let name of new Set(raw.animations.run.slots.waist.attachment.map(k=>k.name))){
       let part=createCanvas(359,339),g=part.getContext('2d');
       g.drawImage(images[name],0,0);g.clearRect(0,0,359,154);g.drawImage(dash,0,0,359,154,0,0,359,154);images[name]=part;
     }
   }
   const eng=engine({data:raw,images});
   const add=(name,loop,f)=>clip(pre+name,loop,f);
   const animations={};
   for(let [name,n,stride] of [['idle',90,5],['walk',28,1],['run',24,1],['walk_start',11,1],['walk_end',13,1],['run_start',12,1],['run_end',12,1]]){
     const a=animations[name]=[];
     for(let f=0;f<n;f+=stride){
       let state=eng.sample(name,f);
       const c=createCanvas(464,480);eng.render(c.getContext('2d'),state,232,480,1,1);
       a.push([save(c,pre+name+'_'+f,232,480),stride]);
     }
     add(name,['walk','run','idle'].includes(name),a);
   }
   for(let id of ['battle_idle','sp_idle'])add(id,true,animations.idle);
   add('move',true,animations.walk);
   const still=animations.idle[0][0];
   async function pose(key,file,center){
     let im=await loadImage(sd+'基础动作/'+file+'.png'),c=createCanvas(im.width,im.height);
     c.getContext('2d').drawImage(im,0,0);return save(c,pre+key,center,im.height);
   }
   // 原片先持柄、再越肩、最后落刃。沿用两套原始裁切锚点，将常规攻击压到 0.60 秒。
   const attack=[];
   for(let [f,t] of [[0,1],[7,3],[25,5],[32,7]]){
      const arr=open?'open':'mask',im=await loadImage(poses+'poses/'+seq[arr][f]),offset=seq[arr+'Offset'][f];
      let c=createCanvas(im.width,im.height);c.getContext('2d').drawImage(im,0,0);
      attack.push([save(c,pre+'blade_'+f,Math.round(seq.track[f][0]*2.4-offset[0]),Math.min(im.height,889-offset[1])),t]);
   }
   attack.push([still,2]);
   // 原版徒手单独请求 brawl。射击不使用近战大剑。
   add('attack',false,attack);add('brawl',false,attack);
   const impact=await pose('hit',open?'dmg':'dmg_#3941',174);
   const dodge=await pose('evade',open?'miss_#9338':'miss_#4351',113);
   const defend=await pose('guard',open?'gud_#6990':'gud',210);
   for(let key of ['gethit','hurt','hit'])add(key,false,[[impact,6],[still,1]]);
   add('dodge',false,[[dodge,6],[still,1]]);add('guard',false,[[defend,9],[still,1]]);
   add('cast',false,[[dodge,8],[still,2]]);
   add('death',false,[[impact,9]]);add('coma',false,[[impact,9]]);
 }
 fs.writeFileSync(out+'/animation.txt',clips.join('\n')+'\n','utf8');
 console.log('动作',clips.length,'去重后帧数',cache.size);
}
main().catch(e=>{console.error(e);process.exitCode=1});
