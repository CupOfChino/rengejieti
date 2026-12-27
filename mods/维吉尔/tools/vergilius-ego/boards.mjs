// 按 BV1Gmb26ZEbt 的字幕顺序排演。修改招名只改 names，动作和命中按 30 帧计。
// 输出到新目录，供编辑器「打开工程」使用。不会覆盖手调结果或写入游戏表。
import {reels,audioCues} from './sound.mjs';
import fs from 'node:fs';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';
const mod=fileURLToPath(new URL('../../',import.meta.url));
const dir=path.join(mod,'resource/vfx/vergilius');
const {poses,effects}=JSON.parse(fs.readFileSync(path.join(dir,'materials.json'),'utf8'));
const out=process.argv[2];
if(!out||fs.existsSync(out))throw Error('请指定空白的新目录');
const names=['内出血','望血斩','溺死于血中','为死去的血魔举办的葬礼'];
// 只供编辑器手动勾选运镜时使用。保留原有镜头幅度，调大刀光不改变特写。
const cameraStrength=[[.78,1.25,.94],[1,1.18,1],[.82,.87,1.08],[.82,.72,1.02,1.31,1.09]];
const boards=[],t=f=>+(f/30).toFixed(6),action=s=>'vg_ego-'+s;
let P,L,R,T,X,N;
// 压暗后景，放在演员后方。终斩时连同前一击的血海一起压低。
function dim(f,n,alpha){
 fx('veil','背光 · 压暗战场',f,n,400,112,640,{sx:1.26,sy:1.26,back:true,alpha});
}
function start(id,x,target){
 const reel=reels[id-1],n=reel.to-reel.from;
 N=n;X=x;T=target;
 L={action:action('run'),offsetX:X-244,rise:17,flip:false,at:0,cues:[]};
 R={action:'idle',offsetX:T-556,rise:17,flip:false,at:0,cues:[]};
 P={version:1,name:'维吉里乌斯 · 血之洗礼 · '+names[id-1],model:'vergilius-editor-model',rightModel:'lucio-editor-target',
  stage:{grid:false,background:'#39373b',camera:{enabled:false,keys:[]}},duration:t(n),steps:[],targetSteps:[],actors:{left:L,right:R},hits:[],layers:[],audioCues:audioCues(reel)};
 if(id===1){dim(32,19,.39);dim(72,27,.36)}
 if(id===2){dim(76,93,.78);dim(149,17,.77)}
 if(id===3)dim(53,24,.43);
 if(id===4)dim(132,30,.93);
 fx('shadow','维吉里乌斯 · 投影',0,n,0,0,155,{side:'left',back:true});
 fx('shadow','靶点投影',0,n,0,0,167,{side:'right',back:true});
}
function finish(){
 const a=P.layers;
 assert(a.length<=96&&L.cues.length<=32&&R.cues.length<=32);
 for(const track of [L.cues,R.cues,P.steps,P.targetSteps,P.stage.camera.keys]){
  track.sort((a,b)=>a.at-b.at);
  assert(track.every(({at},i)=>at<=P.duration&&at<=8&&at>=0&&(!i||at>track[i-1].at)));
 }
 assert(L.cues[0].at===t(2)&&L.cues.at(-1).action===action('idle'));
 const reel=reels[boards.length];
 assert.deepEqual(P.hits,reel.hits.map(frame=>t(frame-reel.from)));
 for(const item of a){
  assert(item.start+item.duration<=P.duration+.00001&&item.size<=650&&Math.abs(item.x)<=400&&Math.abs(item.y)<=300,JSON.stringify(item));
 }
 console.log(P.name,P.duration,'秒',a.length,'层',P.hits.join(' '));
 boards.push(P);
}
function fx(id,name,f,n,x,y,size,o={}){
 const key=effects['ego-'+id]?'ego-'+id:id;
 const [,count,fps]=effects[key],side=o.side||'center',c=side==='center';
 const [dx,dy,turn]=[o.dx||0,o.dy||0,o.turn||0];
 assert(n>=3&&f>=0&&f+n<=N,[id,f,n,N].join(' '));
 const speed=count===1?1:Math.max(.25,Math.min(4,+(count*30/(fps*n)).toFixed(5)));
 P.layers.push({asset:'vg-'+key,name,side,anchor:'feet',x:x-(c?400:0),y:y+(c?17:0),size,angle:o.a||0,opacity:o.alpha??1,
   behind:!!o.back,flipX:!!o.m,flipY:!!o.invert,start:t(f),duration:t(n),motion:o.motion||'still',
   scaleX:o.sx||1,scaleY:o.sy||1,travelX:dx,travelY:dy,turn,motionTime:dx||dy||turn?t(o.move||n):0,playbackRate:speed});
}
function pose(...list){
 for(const [f,key]of list){
  assert(poses['ego-'+key],key);
  L.cues.push({at:t(f),action:action(key)});
 }
}
// [起步帧, 落点, 到达朝向, 帧数, 残像姿势]。1 帧在落点使用 snap，避免高刷预览插入半途的姿势。
function slides(face,...routes){
 let x=X,land=0;
 function point(f,snap=false){
  const reach=x<250?0:1;
  P.steps.push({at:t(f),x:x-(reach?T:X),reach,face,y:0,...(snap?{snap:true}:{})});
 }
 point(0);
 for(const [start,end,turn=face,frames=2,trace] of routes){
  const distance=Math.abs(end-x),dir=Math.sign(end-x);
  assert(start>=land+2&&distance>=80&&start+frames<N);
  point(start);
  const forward=face===dir,blink=frames===1;
  fx('rush',blink?'闪身 · 横穿残光':'踏步 · 血痕',start,blink?9:7,(x+end)/2,forward?77:56,
     distance+168,{m:dir<0,back:true,sy:blink?1.14:.87,alpha:blink?1:.82});
  if(blink)fx('rush','落点 · 破风收束',start+1,5,end-26*dir,70,298,{m:dir<0,sy:1.15,alpha:.67});
  if(trace)fx('trace-'+trace,'闪身 · 起点留影',start+1,9,x,85,320,{back:true,m:face<0,alpha:.56});
  if(distance>140)fx('spray','抽身 · 残血',start,17,x+43*dir,77,348,{dx:-30*dir,m:dir<0,back:true,alpha:.88});
  land=start+frames;
  x=end;face=turn;
  point(land,blink);
 }
 point(N);
}
function push(...list){
 for(const [f,x,y=0]of list)P.targetSteps.push({at:t(f),x:x-T,y});
}
function sweep(f,d,a,scale,x){
 // 掠顶的浓血和脚下的两重细线各走自己的弧，人物折返时余刃留在交锋处。
 const n=d<0?12:15;
 fx('slash','掠顶 · 血刃',f,n,x+48*d,121,Math.round(488*scale),{a:a-10*d,turn:14*d,m:d<0,sy:.93,dy:15,move:6});
 fx('haze','余锋 · 两重红线',f+1,n+3,x+9*d,29,Math.round(480*scale),{m:d<0,a:-a*.38,dy:-19,move:9});
}
function ring(f,x,d=1,s=1){
 fx('loop','沉腰 · 绕身血带',f,16,x+9*d,40,Math.round(383*s),{m:d<0,a:-5*d,turn:10*d,move:8,alpha:.97,sy:.9});
}
function lance(f,x,d,a,n=13){
 fx('thrust','血枪 · 贯穿',f,n,x-51*d,95,622,{dx:69*d,m:d<0,a,move:3,sy:1.01,sx:1.09});
 fx('mist','离刃 · 飞血',f+1,n+6,x+111*d,107,325,{dx:64*d,dy:-29,back:true});
}
function hit(f,d=1,angle=0,s=1,hold=8,open=true){
 P.hits.push(t(f));
 R.cues.push({at:t(f),action:'hurt',flip:d<0},{at:t(f+hold),action:'idle',flip:d<0});
 const layer={side:'right',m:d<0};
 if(open)fx('bloom','命中 · 赤色裂口',f-1,13,21*d,95,Math.round(224*s),{...layer,back:true});
 fx('mist','逸散 · 血雾',f+1,16,0,92,Math.round(301*s),{...layer,dx:d*48,dy:-22});
 fx('pinhole','刃尖 · 交错火线',f,7,0,100,Math.round(204*s),{...layer,a:angle,sy:1.05});
 const zoom=cameraStrength[boards.length][P.hits.length-1];
 assert(Number.isFinite(zoom));
 for(const [o,k]of [[-2,1],[1,1+.18*zoom],[4,1+.15*zoom],[7,1]])P.stage.camera.keys.push({at:t(f+o),zoom:+k.toFixed(3),focus:.61,x:0,y:0});
}
function skewer(f,a,s=1){
 fx('thrust','留刃 · 破出血针',f,7,31,96,Math.round(338*s),{side:'right',a,sy:.84,dx:42,dy:Math.round(42*Math.sin(a*Math.PI/180)),move:4});
 fx('bloom','留刃 · 血刺破口',f,7,0,95,Math.round(159*s),{side:'right',a:-a,alpha:.91});
 fx('mist','留刃 · 崩开细血珠',f,12,0,97,Math.round(217*s),{side:'right',a,dx:18,dy:-9});
 fx('pinhole','留刃 · 锋口闪点',f+1,4,-5,98,155,{side:'right',a:a*.43,alpha:.92});
}
function pool(f,n,x,y,s,front=false){
 fx('pool','血洼 · 漫开',f,n,x,y,s,{back:!front,sy:.83});
}
function rod(f,n,x,size,d=1){
 fx('spine','血棘 · 留在落点',f,n,x,Math.round(.415*size),size,{back:true,m:d<0});
}
// 01 内出血。原片 2444 近身，2450 向右刺，换边后朝左再刺，2515 月牙脱手。
start(1,160,476);
pose([2,'waist'],[6,'run'],[9,'edge'],[11,'lunge-b'],[13,'lunge'],[19,'run'],[23,'brace'],[34,'pull'],[36,'jab-b'],[38,'jab'],[45,'press'],[50,'drop'],[57,'waist'],[71,'high'],[76,'raise'],[78,'sink-b'],[82,'sink'],[95,'edge'],[105,'idle']);
slides(1,[6,346,1,1],[20,650,-1,1,'lunge'],[34,544]);
push([0,476],[12,476],[15,510,6],[19,504],[24,491],[36,491],[40,402,9],[44,385],[48,378],[77,378],[81,264,42],[87,153,22],[92,126],[96,115,7],[99,108],[103,108],[112,476]);
fx('haze','贴地 · 第一道双弧',7,13,354,32,459);
lance(11,456,1,12);ring(12,346,1,.91);hit(13,1,8,.81,7);
fx('haze','穿过 · 反刺前抽身',21,14,590,33,469,{m:true});
lance(34,444,-1,-9,16);ring(36,544,-1);hit(37,-1,-6,1.25,11,false);
fx('bloom','反刺 · 向外撕开的破口',37,13,378,115,291,{dx:-45,move:5});
fx('spray','反刺 · 剑格卷血',36,21,556,70,390,{m:true,back:true});
fx('siphon','拔刀 · 碎血随手上提',50,25,509,79,203,{alpha:.68,back:true});
fx('cleave','暗月 · 挥刀蓄弧',74,23,501,106,435,{m:true,a:20,turn:-19,move:7,sy:.88});
fx('haze','暗月 · 贴身双弧',75,24,552,28,493,{m:true,dy:-15,move:8});
fx('wake','暗月 · 墨色拖迹',76,22,374,119,473,{sx:1.11,sy:2.5,m:true,back:true,dx:-54,move:4,alpha:.95});
fx('wake','暗月 · 上沿墨丝',76,21,363,193,450,{sy:1.44,m:true,back:true,dx:-40,move:4,alpha:.73});
fx('wake','暗月 · 下沿墨丝',77,20,363,59,447,{sy:1.22,m:true,back:true,dx:-43,move:4,alpha:.73});
fx('wake','暗月 · 贴地黑线',77,28,376,8,464,{sy:.26,m:true,back:true,dx:-48,move:6});
fx('moon','暗月 · 离刃后横贯',75,23,449,124,326,{dx:-269,move:5});
hit(78,-1,0,.94,17,false);finish();

// 02 望血斩。先往返斜切，再定在右侧以剑牵血。血球收拢、交叉贯穿、爆散后才长出血棘。
start(2,590,320);
pose([2,'back'],[8,'raise'],[11,'sink-b'],[14,'high'],[16,'run'],[20,'sink'],[24,'edge'],[31,'pull'],[34,'lunge-b'],[37,'lunge'],[44,'jab'],[49,'point'],[58,'press'],[66,'point'],[79,'pierce'],[89,'press'],[108,'point'],[115,'pierce'],[129,'press'],[139,'point'],[144,'high'],[149,'raise'],[152,'sink-b'],[156,'sink'],[165,'edge'],[178,'drop'],[189,'idle']);
slides(-1,[9,187,1,1,'raise'],[15,607,-1,1,'high'],[33,477],[151,134,1,1,'raise']);
push([0,320],[12,320],[14,330,6],[18,320],[36,320],[39,299,5],[44,291],[109,291],[114,296,5],[118,286,1],[122,294],[130,287],[133,287],[136,255,41],[142,239,25],[147,238],[153,238],[158,388,71],[165,555,36],[169,616],[173,641,9],[177,647],[189,647],[203,320]);
sweep(10,1,9,.96,193);ring(16,607,-1,.97);
fx('cleave','折身 · 反卷血刃',16,14,553,89,397,{a:16,sy:.86});
fx('haze','急停 · 血痕双线',16,17,555,29,471,{m:true});
lance(34,369,-1,-7,16);hit(37,-1,-5,1.04,10);ring(34,477,-1);
pool(42,37,342,7,291);
fx('thrust','贴地 · 回流的血',43,29,328,12,314,{m:true,sy:.49,back:true});
fx('siphon','牵血 · 血洼连到剑尖',46,43,334,73,268);
fx('mist','牵出 · 从血洼上浮',56,22,334,56,231,{dy:71,back:true,sy:1.32});
fx('pearl','剑尖 · 数团血块聚合',60,74,334,129,266,{dx:-27,dy:6,move:48});
for(const [i,a]of [27,-11,61,-42,9,-18].entries()){
 const f=[95,100,109,114,120,124][i];
 fx('thrust','封锁 · 交叉细血线',f,134-f,310,137+i*2,i<2?546:359,{a,sy:.31,m:i%2===0,alpha:.96});
}
for(const f of [110,115,121,126,130])fx('pinhole','牵血 · 锁住剑尖',f,7,298,142,193,{a:(f%6-3)*4});
fx('scatter','血球 · 向外炸开的碎片',131,16,302,129,642,{sx:1.37,sy:1.25});
fx('burst','凝血 · 破裂飞散',131,15,302,129,466,{sy:.95});
fx('mist','血球 · 破裂后残渣',132,16,299,126,476,{back:true,alpha:.95,sy:.78});
fx('spray','血球 · 爆开的雾',132,15,273,123,388,{back:true,alpha:.77});
hit(133,-1,7,1.18,13,false);rod(142,60,236,267,-1);
fx('spine','血棘 · 猛然上挑',142,16,243,149,343,{sx:1.4});
fx('rush','血棘 · 血雾上冲',142,13,235,126,357,{a:90,sy:1.55});
fx('spray','脱手 · 爆散残滴',140,22,280,121,389,{alpha:.77,back:true});
ring(152,155,-1);lance(151,301,-1,-1);hit(154,1,5,1,15,false);
fx('slash','穿棘 · 低位回刀',152,15,175,69,428,{a:11,sy:.65});
fx('haze','回身 · 贴地分流',152,20,211,25,517,{m:true});
fx('mist','落地 · 散开',167,17,608,18,241,{sy:.55});finish();
// 03 溺死于血中。原片 2824 后枪身退成一线，红刺依次从伤口的不同方向冒出。
start(3,153,487);
pose([2,'waist'],[6,'pull'],[10,'run'],[13,'jab-b'],[16,'jab'],[21,'point'],[24,'press'],[27,'pierce'],[34,'press'],[39,'pierce'],[43,'point'],[48,'press'],[52,'back'],[56,'raise'],[60,'sink'],[64,'run'],[67,'high'],[71,'edge'],[76,'lift'],[81,'drop'],[89,'idle']);
slides(1,[10,375,1,1],[62,656,-1,1,'sink']);
push([0,487],[15,487],[17,499,4],[21,488],[26,492],[28,502,3],[30,489],[32,495],[34,505,4],[36,492],[38,500,1],[40,491],[42,504,4],[44,493],[46,500,1],[48,490],[51,505,3],[54,497],[61,497],[65,487],[69,398,44],[74,272,28],[78,213],[82,198,6],[85,193],[88,193],[95,487]);
rod(0,77,485,248);lance(12,463,1,11,14);ring(13,375);hit(16,1,8,.89,9);
fx('haze','突入 · 沉腰分浪',11,12,378,32,458);
fx('thrust','留刃 · 血枪退成细线',19,38,473,94,319,{a:5,sy:.27,alpha:.94});
hit(27,1,7,.87,28,false);
for(const [j,a]of [-58,46,-11,63,-29,16,-54].entries()){
 skewer([23,27,32,36,41,46,51][j],a,j%2?1.09:.84);
}
ring(55,375,1,1.14);
fx('slash','收刀 · 腰下回旋',56,12,403,50,433,{invert:true,sy:.74,a:-16,turn:14,move:5});
fx('spray','脱刃 · 伤口余雾',61,19,497,79,367,{dx:-53,back:true});
fx('slash','越身 · 斜上挑开',63,17,609,101,478,{a:7,turn:14,move:5,sy:.65});
fx('loop','越身 · 刀尖卷血',64,14,640,47,316,{m:true,sy:.93});
hit(66,-1,11,1.08,14,false);
rod(67,28,298,214,-1);finish();

// 04 葬礼。三个血洼起手动作后高举空手。血块悬停、拉尖、下坠，落地时转入血海。
start(4,173,449);
pose([2,'waist'],[7,'set'],[13,'edge'],[17,'raise'],[21,'high'],[28,'edge'],[34,'run'],[39,'back'],[43,'lift'],[49,'raise'],[53,'high'],[61,'edge'],[67,'draw'],[74,'palm'],[92,'cast-b'],[96,'cast'],[118,'palm'],[129,'draw'],[136,'fold'],[140,'dive'],[143,'sink'],[159,'run'],[163,'high'],[166,'sink-b'],[169,'sink'],[174,'back'],[177,'run'],[180,'high'],[185,'edge'],[193,'drop'],[201,'idle']);
slides(1,[17,354],[35,215],[48,411],[64,283],[139,394,1,1],[160,656,-1,1,'sink'],[168,244,1,1,'sink'],[177,662,-1,1,'back']);
push([0,449],[20,449],[24,482,12],[28,475],[38,475],[41,488,12],[45,481],[52,481],[57,536,24],[63,545],[66,550,5],[70,548],[141,548],[145,546,70],[151,545,81],[157,533,25],[161,503],[165,471,24],[171,463,10],[176,476],[179,479],[184,341,68],[189,219,42],[193,157],[197,144,9],[200,136],[203,136],[211,449]);
ring(5,173,1,.86);
fx('spray','起势 · 凝血',5,17,194,75,321,{back:true});
for(const [j,[x,y,s]]of [[69,46,245],[622,114,263],[330,147,187],[703,28,314],[443,7,253],[128,112,169],[513,63,295],[314,-34,221],[752,162,184]].entries()){
 pool(15+j%4,69-j%4,x,y,Math.round(s*1.12),j===3||j===4||j===7);
}
sweep(17,1,3,1.15,353);hit(21,1,5,.82,9,false);
fx('haze','折返 · 下压双弧',34,17,308,28,518,{m:true,turn:-13,move:6});
fx('slash','折返 · 反手低扫',35,12,325,63,422,{invert:true,sy:.74,a:-12});
ring(36,215,-1);hit(39,1,2,.82,9,false);
fx('cleave','第三刀 · 血浪反挑',49,22,425,102,475,{a:1,turn:18,move:5});
fx('haze','反挑 · 脚下分流',49,21,379,27,501);hit(53,1,6,1.02,12,false);
// 悬血的水平位置沿用下方血洼。大血块在近景，小血珠在远处，逐颗拉成尖锥。
for(const [j,[x,y,s]]of [[74,48,263],[636,96,210],[339,70,156],[718,24,269],[431,37,277],[133,93,225],[518,67,171],[295,64,119],[771,121,125],[211,69,122],[564,28,98],[376,104,115]].entries()){
 const delay=(j*7)%9;
 const top=[196,266,223,182,268,281,185,288,276,201,254,160][j];
 const size=Math.round(s*1.09);
 fx('rise','悬血 · 第'+(j+1)+'枚',70+delay,49-delay,x,y+35,size,
   {back:j!==0&&j!==4,dx:Math.round((400-x)*.038),dy:top-y-35-Math.round(size*41/278),move:17+delay,a:(400-x)/24});
}
fx('mist','牵引 · 散开的血沫',76,28,427,181,408,{back:true,dy:63,alpha:.46});
// 先放海面，再画刺。前后排分别共用一组舞台坐标，接续时保持每根枪的入土点和倾角。
fx('tide','血海 · 浸满地面',139,60,431,21,638,{back:true,sx:1.67,sy:1.68,alpha:.91});
dim(176,10,1);
fx('spray','血海 · 起刃处漫开的血雾',139,21,413,129,495,{alpha:.84,sx:1.38,sy:1.38,back:true});
function rainRow(row,from,join,to,x,y,size,placement){
 fx('shower','血雨 · '+row+'落枪',from,join-from,x,y,size,placement);
 fx('lances','血海 · '+row+'留刺',join,to-join,x,y,size,placement);
}
rainRow('后排',100,131,188,366,184,650,{back:true,sx:1.39,sy:1.18,alpha:.93});
rainRow('前排',107,142,182,424,144,648,{m:true,sx:1.4,sy:1.36,alpha:.87});
fx('cleave','血洗 · 贴身大回旋',140,17,409,93,648,{a:-13,turn:25,move:6,sx:1.23,sy:1.12});
fx('loop','血洗 · 压低回扫',140,15,406,41,632,{a:8,sx:1.46,sy:.98});
fx('haze','血洗 · 旋开的刀线',140,19,423,39,594,{alpha:.88});
hit(142,1,0,1.31,18,false);
fx('mist','枪尖 · 海面迸开',152,28,494,42,585,{back:true,sy:.68});
// 原片 3173 到右侧，3181 折回左侧，3190 穿身。三次换边共用 3192 的末次命中。
fx('spine','折返 · 血棘破开海面',158,25,467,136,316,{sx:1.38});
sweep(161,-1,5,.84,616);
fx('cleave','血海 · 抽身横斩',169,11,310,74,435,{m:true,sy:.66,a:-4});
fx('haze','血海 · 横移前卷起',169,13,260,30,431,{m:true});
ring(170,244,1,.98);
fx('slash','终击 · 向右拉出血刃',178,15,568,87,552,{sy:.74,turn:13,move:7});
fx('scatter','终击 · 血浪迸裂',179,13,466,93,456,{sx:1.22,sy:.73,alpha:.86,back:true});
fx('thrust','终斩 · 横向细锋',177,13,398,97,641,{sy:.57,sx:1.15,dx:147,move:5});
fx('haze','终击 · 离身双弧',178,19,587,27,483);
fx('spray','终击 · 沿刀路散开',179,17,389,81,537,{dx:-58,back:true});
hit(180,-1,4,1.09,15,false);
rod(180,31,292,216);
fx('mist','落点 · 余血',191,16,139,15,186,{sy:.54});finish();

fs.mkdirSync(out,{recursive:true});
boards.forEach((p,i)=>fs.writeFileSync(path.join(out,'0'+(i+1)+'-'+names[i]+'.vfx.json'),JSON.stringify(p,null,1)+'\n',{flag:'wx'}));
