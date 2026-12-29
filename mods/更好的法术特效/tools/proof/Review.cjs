// node --expose-gc tools/proof/Review.cjs [演出编号 ...]
// 本脚本只对选中的演出重抓分镜。局部更新复用未选中项目的封面和网页缩略图。
'use strict';
process.env.RAYON_NUM_THREADS ||= '1';
const fs=require('fs'),path=require('path');
const {root,work,createCanvas,scene,Sheet,Spells}=require('./Baker.cjs');
const {loadImage}=require(path.join(work,'node_modules/@napi-rs/canvas'));
const out=path.join(root,'特效预览','全量验收'),covers=path.join(work,'review-covers');
const thumbFile=path.join(work,'thumbs.json'),folders=['八拍分镜','连续八帧'];
const spells=Spells.filter(s=>!s.status),states=Sheet.filter(s=>s.status);
const chosen=new Set(process.argv.slice(2).flatMap(x=>x.split(',')).filter(Boolean).map(Number));
const items=spells.concat(states),full=chosen.size===0;
const themes=['防御与护身','强控、诅咒与减益','增益与锐化','独立专属标记'];
const tint=['#8fcec9','#d49ebd','#e4c38e','#acbbee'];
const panel='#10121c',paper='#0a0b12',ink='#f0eadd',gold='#dbc297',dim='#9ca1b6';
const pad=(n,len=2)=>String(n>3200&&n<3204?32:n).padStart(len,'0');
const frame=f=>'F'+pad(f,3),seconds=f=>(f/60).toFixed(2)+' s';
const mono='Consolas',ya='Microsoft YaHei',serif='SimSun';
const save=(canvas,file,q=94)=>fs.writeFileSync(file,canvas.toBuffer('image/jpeg',q));
const name=s=>pad(s.id)+'-'+s.name.replace(/[\\/:*?"<>|]/g,'_')+'.jpg';
const cover=s=>path.join(covers,s.id+'-'+best(s)+'.jpg');
function best(s){
    const picks={1:164,6:81,12:109,14:198,15:136,16:159,19:182,21:48,22:120,23:251,25:129,33:150};
    if(s.status)return s.marks[Math.floor(s.marks.length*.375)];
    return picks[s.id]??s.hit;
}
function rect(c,x,y,w,h,color){c.fillStyle=color;c.fillRect(x,y,w,h)}
function print(c,text,x,y,size,color=ink,font=ya,bold=false,right=false){
    c.fillStyle=color;c.textAlign=right?'right':'left';
    c.font=(bold?'bold ':'')+size+'px '+font;
    c.fillText(String(text),x,y);
}
function panelCanvas(w,h){
    if(w*h>12500000)throw Error('验收图超过像素上限 '+w+' × '+h);
    const canvas=createCanvas(w,h),c=canvas.getContext('2d');
    rect(c,0,0,w,h,paper);
    return canvas;
}
function diamond(c,x,y,color){
    c.save();c.translate(x,y);c.rotate(Math.PI/4);
    c.strokeStyle=color;c.lineWidth=1.45;c.strokeRect(-7,-7,14,14);
    rect(c,-3,-3,6,6,color);c.restore();
}
function board(s,index){
    const canvas=panelCanvas(1980,714),c=canvas.getContext('2d');
    diamond(c,34,37,s.color);
    print(c,pad(s.id)+'   '+s.name,57,48,32,ink,serif,true);
    print(c,folders[index],674,44,23,s.color,ya,true);
    rect(c,825,37,641,1,'#4a4450');
    print(c,'60 FPS    /    '+seconds(s.total)+'    /    '+frame(s.hit),1952,45,21,dim,mono,false,true);
    return canvas;
}
function cell(canvas,s,f,i,src){
    const x=18+(i%4)*488,y=74+Math.floor(i/4)*314,c=canvas.getContext('2d');
    const stop=(s.holds||[]).some(([start,n])=>f>=start&&f<start+n);
    c.drawImage(src,x,y,480,270);
    rect(c,x,y+270,480,36,stop?'#28222c':panel);
    rect(c,x,y+270,stop?480:2,stop?2:36,s.color);
    print(c,s.name,x+10,y+295,17,s.color);
    if(stop)print(c,'顿点',x+251,y+295,16,gold,ya,true);
    print(c,seconds(f)+'   '+frame(f),x+469,y+295,17,ink,mono,false,true);
}
// 以相同比例裁切状态。方形封面覆盖原设计中心 (640,436) 上下各 200 像素。
// 网页采用相同的垂直视野，横向补齐两侧场景，绝不将方图强行拉宽。
function crop(c,src,status){
    const {width:w,height:h}=c.canvas;
    if(!status){c.drawImage(src,0,0,w,h);return}
    const ratio=src.width/1280,sh=400*ratio,sw=sh*w/h;
    c.drawImage(src,640*ratio-sw/2,436*ratio-sh/2,sw,sh,0,0,w,h);
}
function capture(draw,s,thumbs,onlyCover){
    const runs=s.status?[s.marks]:[s.marks,Array.from({length:8},(_,j)=>s.hit+j-2)];
    const boards=s.status||onlyCover?[]:runs.map((_,i)=>board(s,i));
    const pick=best(s);
    const frames=onlyCover?[pick]:Array.from(new Set([...runs.flat(),pick])).sort((a,b)=>a-b);
    const sceneCanvas=s.status?createCanvas(1280,720):createCanvas(800,450),ctx=sceneCanvas.getContext('2d');
    const mini=createCanvas(240,135),small=mini.getContext('2d');
    for(const f of frames){
        draw(ctx,s.id,f);
        if(!onlyCover){
            crop(small,sceneCanvas,s.status);
            thumbs[s.id+'_'+f]=mini.toBuffer('image/jpeg',88).toString('base64');
            for(let r=0;r<boards.length;r++){
                runs[r].forEach((m,j)=>{if(f===m)cell(boards[r],s,f,j,sceneCanvas)});
            }
        }
        if(f===pick){
            if(!s.status)save(sceneCanvas,cover(s),97);
            else{
                const tile=createCanvas(374,374);
                crop(tile.getContext('2d'),sceneCanvas,true);save(tile,cover(s),98);
            }
        }
    }
    boards.forEach((canvas,i)=>save(canvas,path.join(out,folders[i],name(s))));
}

async function thumbnail(c,s,x,y,w,h){
    const image=await loadImage(cover(s));
    c.drawImage(image,x,y,w,h);
}
async function spellPlate(){
    if(!spells.length)return;
    const featured=spells.find(s=>s.id===19)||spells[0];
    const list=spells.filter(s=>s!==featured),W=2040,H=562+Math.ceil(list.length/4)*340+38;
    const canvas=panelCanvas(W,H),c=canvas.getContext('2d');
    const gradient=c.createLinearGradient(0,0,0,485);
    gradient.addColorStop(0,'#222033');gradient.addColorStop(1,paper);
    rect(c,0,0,W,489,gradient);
    diamond(c,70,79,gold);
    print(c,'更好的法术特效',102,90,32,gold,serif,true);
    print(c,'法术总览',56,211,88,ink,serif,true);
    rect(c,61,254,997,1,'#625663');
    print(c,spells.length+' 段演出    /    每秒 60 帧',62,311,28,dim);
    print(c,'选帧',62,427,22,featured.color);
    print(c,featured.name,148,430,33,ink,serif,true);
    print(c,featured.subtitle,479,427,22,featured.color);
    print(c,frame(best(featured)),1058,428,24,dim,mono,false,true);
    await thumbnail(c,featured,W-852,31,800,450);
    for(let i=0;i<list.length;i++){
        const s=list[i],x=36+(i%4)*496,y=533+Math.floor(i/4)*340;
        await thumbnail(c,s,x,y,480,270);
        rect(c,x,y+270,480,51,panel);
        rect(c,x+2,y+285,3,21,s.color);
        print(c,pad(s.id),x+14,y+303,19,s.color,mono);
        print(c,s.name,x+73,y+303,21,ink,ya,true);
        print(c,frame(best(s)),x+464,y+303,18,dim,mono,false,true);
    }
    save(canvas,path.join(out,'法术总览.jpg'),95);
}
function groups(){
    const values=[...new Set(states.map(s=>s.grade))].sort((a,b)=>Number(a)-Number(b));
    const buckets=themes.map(()=>[]);
    for(const s of states){
        const label=String(s.grade);
        const matches=[/防|护身|守/,/控|减|诅/,/增|锐/,/专|独|标记/];
        let k=matches.findIndex(re=>re.test(label));
        if(k===-1&&values.length===4)k=values.indexOf(s.grade);
        if(k===-1){
            k=[202,131,132,125,872,873,1059,1060].includes(s.status)?0:
              [115,128,113,133,120,637,871,1030,656].includes(s.status)?1:
              [882,886,1055,1056,1057,1058].includes(s.status)?3:2;
        }
        buckets[k].push(s);
    }
    return buckets;
}
async function statusPlate(){
    if(!states.length)return;
    const rows=groups(),columns=5;
    const height=rows.reduce((n,list)=>n+97+Math.ceil(list.length/columns)*381,184);
    const W=1780,canvas=panelCanvas(W,height),c=canvas.getContext('2d');
    diamond(c,48,86,gold);
    print(c,'状态全景',80,106,58,ink,serif,true);
    print(c,'更好的法术特效    /    '+states.length+' 种持续状态',W-47,100,25,gold,ya,false,true);
    let top=151;
    for(let k=0;k<rows.length;k++){
        const list=rows[k],color=tint[k];
        print(c,pad(k+1),40,top+54,29,color,mono,true);
        print(c,themes[k],102,top+54,30,ink,ya,true);
        rect(c,477,top+43,W-644,1,'#414154');
        print(c,list.length+' 种',W-47,top+53,21,color,ya,false,true);
        top+=97;
        for(let j=0;j<list.length;j++){
            const s=list[j],row=Math.floor(j/columns),n=Math.min(columns,list.length-row*columns);
            const x=38+(j%columns)*344+Math.floor((columns-n)*172),y=top+381*row;
            await thumbnail(c,s,x,y,328,328);
            rect(c,x,y+328,328,41,panel);
            rect(c,x,y+328,328,2,color);
            print(c,s.name,x+10,y+357,s.name.length>12?16:19,ink,ya,true);
            print(c,s.status,x+317,y+356,19,color,mono,false,true);
        }
        top+=Math.ceil(list.length/columns)*381;
    }
    save(canvas,path.join(out,'状态全景.jpg'),96);
}
async function main(){
    for(const id of chosen)if(!items.some(s=>s.id===id))throw Error('找不到演出编号 '+id);
    for(const dir of [covers,...folders.map(n=>path.join(out,n))])fs.mkdirSync(dir,{recursive:true});
    const thumbs=!full&&fs.existsSync(thumbFile)?JSON.parse(fs.readFileSync(thumbFile,'utf8')):{};
    const draw=await scene(false);
    for(const s of items){
        const skip=!full&&!chosen.has(s.id);
        if(skip&&fs.existsSync(cover(s)))continue;
        if(!skip&&!full){
            for(const k of Object.keys(thumbs))if(k.startsWith(s.id+'_'))delete thumbs[k];
        }
        capture(draw,s,thumbs,skip);await new Promise(res=>setImmediate(res));
        global.gc?.();
        console.log(s.id,s.name,skip?'补齐总览选帧':'完成',Math.round(process.memoryUsage().rss/1048576)+' MiB');
    }
    fs.writeFileSync(thumbFile,JSON.stringify(thumbs));
    await spellPlate();global.gc?.();
    await statusPlate();global.gc?.();
    console.log('法术',spells.length,'状态',states.length,'缩略图',Object.keys(thumbs).length);
}
main().catch(error=>{console.error(error);process.exitCode=1});
