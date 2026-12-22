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
const boards=[],t=f=>+(f/30).toFixed(6),action=s=>'vg_ego-'+s;
let P,L,R,T,X,N;
function start(id,x,target){
 const reel=reels[id-1],n=reel.to-reel.from;
 N=n;X=x;T=target;
 L={action:action('run'),offsetX:X-244,rise:17,flip:false,at:0,cues:[]};
 R={action:'idle',offsetX:T-556,rise:17,flip:false,at:0,cues:[]};
 P={version:1,name:'维吉里乌斯 · 血之洗礼 · '+names[id-1],model:'vergilius-editor-model',rightModel:'lucio-editor-target',
  stage:{grid:false,background:'#39373b',camera:{enabled:false,keys:[]}},duration:t(n),steps:[],targetSteps:[],actors:{left:L,right:R},hits:[],layers:[],audioCues:audioCues(reel)};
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
// 每次只指定出发帧、落点和落地朝向。两段冲刺间使用完全相同的脚点，
// 避免编辑器在蓄势、留刀和收招时把微小的坐标差插值成滑行。
function slides(face,...routes){
 let x=X,land=0;
 function point(f){
  const reach=x<250?0:1;
  P.steps.push({at:t(f),x:x-(reach?T:X),reach,face,y:0});
 }
 point(0);
 for(const [start,end,turn=face] of routes){
  const distance=Math.abs(end-x),dir=Math.sign(end-x);
  const frames=distance>220?3:2;
  assert(start>=land+2&&distance>=80&&start+frames<N);
  point(start);
  // 冲刺残线只在起落两点之间展开，身体停稳后让它在原地消退。
  const forward=face===dir;
  fx('wake',forward?'掠阵 · 突进':'掠阵 · 抽身',start,forward?8:6,(x+end)/2,forward?73:51,
     distance+86,{m:dir<0,back:true,sy:forward?.83:.59,alpha:forward?.91:.61});
  if(distance>140)fx('spray','抽身 · 残血',start,14,x+60*dir,73,287,{dx:-41*dir,m:dir<0,back:true,alpha:.84});
  land=start+frames;
  x=end;face=turn;
  point(land);
 }
 point(N);
}
function push(...list){
 for(const [f,x,y=0]of list)P.targetSteps.push({at:t(f),x:x-T,y});
}
function sweep(f,d=1,a=0,scale=1,x=null){
 // 掠顶的浓血和脚下的两重细线各走自己的弧，人物折返时余刃留在交锋处。
 const side=x===null?'left':'center',pivot=x??0;
 fx('slash','掠顶 · 血刃',f,15,pivot+50*d,94,Math.round(373*scale),{side,a,m:d<0});
 fx('haze','余锋 · 两重红线',f+1,16,pivot+4*d,39,Math.round(372*scale),{side,back:true,m:d<0,a:-a*.38});
}
function ring(f,d=1,s=1){
 fx('loop','沉腰 · 绕身血带',f,15,8*d,48,Math.round(308*s),{side:'left',m:d<0,a:-2*d,alpha:.91,sy:.83});
}
function lance(f,x,d,a,n=13){
 fx('thrust','血枪 · 贯穿',f,n,x-56*d,99,507,{dx:73*d,m:d<0,a,move:4,sy:.86});
 fx('mist','离刃 · 飞血',f+1,n+4,x+95*d,107,256,{dx:47*d,dy:-29,back:true});
}
function hit(f,d=1,angle=0,s=1,hold=8,open=true){
 P.hits.push(t(f));
 R.cues.push({at:t(f),action:'hurt',flip:d<0},{at:t(f+hold),action:'idle',flip:d<0});
 const layer={side:'right',m:d<0};
 if(open)fx('bloom','命中 · 赤色裂口',f,13,0,94,Math.round(169*s),{...layer,back:true});
 fx('mist','逸散 · 血雾',f+1,16,0,92,Math.round(263*s),{...layer,dx:d*48,dy:-22});
 fx('pinhole','刃尖 · 交错火线',f,7,0,100,Math.round(137*s),{...layer,a:angle,sy:.83});
 for(const [o,k]of [[-2,1],[1,1+.18*s],[4,1+.15*s],[7,1]])P.stage.camera.keys.push({at:t(f+o),zoom:+k.toFixed(3),focus:.61,x:0,y:0});
}
function skewer(f,a,s=1){
 fx('thrust','留刃 · 破出血针',f,9,7,93,Math.round(274*s),{side:'right',a,sy:.65});
 fx('bloom','留刃 · 血刺破口',f+1,8,0,95,Math.round(116*s),{side:'right',a:-a,alpha:.85});
 fx('mist','留刃 · 崩开细血珠',f,12,0,97,Math.round(217*s),{side:'right',a,dx:18,dy:-9});
 fx('pinhole','留刃 · 锋口闪点',f,5,-5,98,95,{side:'right',a:a*.43,alpha:.82});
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
slides(1,[6,346],[20,650,-1],[34,544]);
push([0,476],[12,476],[15,510,6],[19,504],[24,491],[36,491],[40,402,9],[44,385],[48,378],[77,378],[81,264,42],[87,153,22],[92,126],[96,115,7],[99,108],[103,108],[112,476]);
fx('haze','贴地 · 第一道双弧',6,11,354,54,358,{back:true});
lance(11,456,1,12);ring(12,1,.96);hit(13,1,8,.78,7,false);
fx('haze','穿过 · 反刺前抽身',20,12,618,47,334,{m:true,back:true});
lance(35,444,-1,-9);ring(36,-1);hit(37,-1,-6,1.25,11);
fx('bloom','反刺 · 向外撕开的破口',37,11,380,108,218,{back:true,alpha:.92});
fx('cleave','暗月 · 挥刀蓄弧',75,21,490,98,310,{m:true,a:14,sy:.82});
fx('haze','暗月 · 贴身双弧',76,20,555,53,352,{m:true});
fx('wake','暗月 · 墨色拖迹',76,22,381,101,458,{sx:1.08,sy:2.5,m:true,back:true,dx:-58,move:6,alpha:.77});
fx('wake','暗月 · 上沿墨丝',76,21,368,155,438,{sy:1.09,m:true,back:true,dx:-51,move:6,alpha:.66});
fx('wake','暗月 · 下沿墨丝',77,20,367,52,439,{sy:1.17,m:true,back:true,dx:-45,move:6,alpha:.62});
fx('wake','暗月 · 贴地黑线',77,28,376,8,464,{sy:.26,m:true,back:true,dx:-48,move:6});
fx('moon','暗月 · 离刃后横贯',76,22,406,111,259,{dx:-222,move:6});
hit(78,-1,0,.94,17,false);finish();

// 02 望血斩。先往返斜切，再定在右侧以剑牵血。血球收拢、交叉贯穿、爆散后才长出血棘。
start(2,590,320);
pose([2,'back'],[8,'raise'],[11,'sink-b'],[14,'high'],[16,'run'],[20,'sink'],[24,'edge'],[31,'pull'],[34,'lunge-b'],[37,'lunge'],[44,'jab'],[49,'point'],[58,'press'],[66,'point'],[79,'pierce'],[89,'press'],[108,'point'],[115,'pierce'],[129,'press'],[139,'point'],[144,'high'],[149,'raise'],[152,'sink-b'],[156,'sink'],[165,'edge'],[178,'drop'],[189,'idle']);
slides(-1,[9,187,1],[16,607,-1],[33,477],[151,134,1]);
push([0,320],[12,320],[14,330,6],[18,320],[36,320],[39,299,5],[44,291],[109,291],[114,296,5],[118,286,1],[122,294],[130,287],[133,287],[136,255,41],[142,239,25],[147,238],[153,238],[158,388,71],[165,555,36],[169,616],[173,641,9],[177,647],[189,647],[203,320]);
sweep(10,1,9,.99,193);ring(19,-1,.95);
fx('haze','急停 · 血痕双线',18,13,577,55,372,{back:true,m:true});
lance(33,369,-1,-7);hit(37,-1,-5,1,10,false);ring(34,-1);
pool(42,32,342,7,228);
fx('thrust','贴地 · 回流的血',43,29,328,15,242,{m:true,sy:.62,back:true});
fx('mist','牵出 · 从血洼上浮',56,22,334,56,202,{dy:71,back:true,sy:1.32});
fx('pearl','剑尖 · 数团血块聚合',62,73,334,129,204,{dx:-27,dy:-4,move:48});
for(const [i,a]of [27,-11,61,-42,9,-18].entries()){
 const f=[95,100,109,114,120,124][i];
 fx('thrust','封锁 · 交叉细血线',f,134-f,310,137+i*2,i<2?398:257,{a,sy:.31,m:i%2===0,alpha:.91});
}
for(const f of [110,115,121,126,130])fx('pinhole','牵血 · 锁住剑尖',f,7,298,142,193,{a:(f%6-3)*4});
fx('burst','凝血 · 破裂飞散',130,16,302,129,388,{sy:.96});
fx('mist','血球 · 破裂后残渣',132,16,299,126,476,{back:true,alpha:.95,sy:.78});
fx('spray','血球 · 爆开的雾',132,15,273,123,388,{back:true,alpha:.77});
hit(133,-1,7,1.18,13,false);rod(143,59,236,221,-1);
fx('spine','血棘 · 猛然上挑',143,13,243,118,271,{sx:1.4});
fx('spray','脱手 · 爆散残滴',140,22,280,121,389,{alpha:.77,back:true});
ring(150,-1);lance(151,288,-1,-1);hit(154,1,5,1,15,false);
fx('haze','回身 · 贴地分流',151,20,212,41,399,{m:true});
fx('mist','落地 · 散开',167,17,608,18,241,{sy:.55});finish();
// 03 溺死于血中。原片 2824 后枪身退成一线，红刺依次从伤口的不同方向冒出。
start(3,153,487);
pose([2,'waist'],[6,'pull'],[10,'run'],[13,'jab-b'],[16,'jab'],[21,'point'],[24,'press'],[27,'pierce'],[34,'press'],[39,'pierce'],[43,'point'],[48,'press'],[52,'back'],[56,'raise'],[60,'sink'],[64,'run'],[67,'high'],[71,'edge'],[76,'lift'],[81,'drop'],[89,'idle']);
slides(1,[10,375],[62,656,-1]);
push([0,487],[15,487],[17,499,4],[21,488],[26,492],[28,502,3],[30,489],[32,495],[34,505,4],[36,492],[38,500,1],[40,491],[42,504,4],[44,493],[46,500,1],[48,490],[51,505,3],[54,497],[61,497],[65,487],[69,398,44],[74,272,28],[78,213],[82,198,6],[85,193],[88,193],[95,487]);
rod(0,77,485,219);lance(12,463,1,11,14);ring(13);hit(16,1,8,.82,9,false);
hit(27,1,7,.87,28,false);
for(const [j,a]of [-58,46,-11,63,-29,16,-54].entries()){
 skewer([23,27,32,36,41,46,51][j],a,j%2?1.09:.84);
}
ring(53,1,1.17);
fx('slash','收刀 · 腰下回旋',54,13,408,54,326,{invert:true,sy:.82,a:-12});
sweep(63,-1,-7,1.06,636);hit(66,-1,11,1.08,14,false);
rod(67,28,298,214,-1);finish();

// 04 葬礼。三个血洼起手动作后高举空手。血块悬停、拉尖、下坠，落地时转入血海。
start(4,173,449);
pose([2,'waist'],[7,'set'],[13,'edge'],[17,'raise'],[21,'high'],[28,'edge'],[34,'run'],[39,'back'],[43,'lift'],[49,'raise'],[53,'high'],[61,'edge'],[67,'draw'],[74,'palm'],[92,'cast-b'],[96,'cast'],[118,'palm'],[129,'draw'],[136,'fold'],[140,'dive'],[143,'sink'],[159,'run'],[163,'high'],[166,'sink-b'],[169,'sink'],[174,'back'],[177,'run'],[180,'high'],[185,'edge'],[193,'drop'],[201,'idle']);
slides(1,[17,354],[35,215],[48,411],[64,283],[140,394],[160,656,-1],[166,244,1],[177,662,-1]);
push([0,449],[20,449],[24,482,12],[28,475],[38,475],[41,488,12],[45,481],[52,481],[57,536,24],[63,545],[66,550,5],[70,548],[141,548],[145,546,70],[151,545,81],[157,533,25],[161,503],[165,471,24],[171,463,10],[176,476],[179,479],[184,341,68],[189,219,42],[193,157],[197,144,9],[200,136],[203,136],[211,449]);
ring(5,1,.85);
fx('spray','起势 · 凝血',5,17,194,75,321,{back:true});
for(const [j,[x,y,s]]of [[69,46,245],[622,114,263],[330,147,187],[703,28,314],[443,7,253],[128,112,169],[513,63,295],[314,-34,221],[752,162,184]].entries()){
 pool(15+j%4,70-j%4,x,y,s,j===3||j===4||j===7);
}
sweep(17,1,3,1.14,353);hit(21,1,5,.82,9,false);
fx('haze','折返 · 下压双弧',35,15,308,35,426,{m:true});
ring(36,-1);hit(39,1,2,.72,9,false);
fx('cleave','第三刀 · 血浪反挑',49,20,425,106,349,{a:13});
fx('haze','反挑 · 脚下分流',50,19,379,53,406,{back:true});hit(53,1,6,1.02,12,false);
// 悬血的水平位置沿用下方血洼。大血块在近景，小血珠在远处，逐颗拉成尖锥。
for(const [j,[x,y,s]]of [[74,48,263],[636,96,210],[339,70,156],[718,24,269],[431,37,277],[133,93,225],[518,67,171],[295,64,119],[771,121,125],[211,69,122],[564,28,98],[376,104,115]].entries()){
 const delay=(j*7)%9;
 fx('rise','悬血 · 第'+(j+1)+'枚',71+delay,45-delay,x,y+35,s,{back:j!==0&&j!==4,dx:(400-x)*.082,dy:87+(j*38)%82,move:17+delay,a:(400-x)/24});
}
fx('mist','牵引 · 散开的血沫',76,28,427,181,408,{back:true,dy:63,alpha:.46});
fx('shower','血雨 · 后排落枪',98,40,386,183,650,{back:true,sx:1.42,alpha:.86,sy:1.3});
fx('shower','血雨 · 前排压下',108,36,453,152,648,{m:true,sx:1.31,sy:1.31});
// 第四击先闪出大回旋，再铺开海面、落下黑红刺林。
fx('tide','血海 · 浸满地面',139,57,431,12,630,{back:true,sx:1.58,sy:1.61});
fx('spray','血海 · 起刃处漫开的血雾',139,21,413,129,495,{alpha:.84,sx:1.38,sy:1.38,back:true});
fx('cleave','血洗 · 贴身大回旋',139,18,419,109,546,{a:3,sy:1.11});
fx('haze','血洗 · 旋开的刀线',141,17,423,58,461,{alpha:.79});
hit(142,1,0,1.31,18,false);
fx('lances','血海 · 黑棘先破土',148,38,405,55,636,{sx:1.35,sy:1.21,back:true});
fx('lances','血海 · 近处血枪',152,33,465,-34,545,{m:true,alpha:.77,sx:1.24,sy:.89});
fx('mist','枪尖 · 海面迸开',152,28,494,42,585,{back:true,sy:.68});
// 原片 3175 到右侧，3182 折回左侧，3192 穿身。三次换边共用末次命中。
sweep(161,-1,-6,.88,620);
fx('cleave','血海 · 抽身横斩',165,12,335,59,358,{m:true,sy:.53,a:-4});
fx('haze','血海 · 横移前卷起',168,12,260,51,297,{back:true,m:true});
fx('slash','终击 · 向右拉出血刃',177,15,540,107,475,{sy:.89});
fx('thrust','终斩 · 横向细锋',178,11,476,97,584,{sy:.47,dx:147,move:6});
fx('haze','终击 · 离身双弧',178,19,613,53,411,{back:true});
hit(180,-1,4,1.09,15,false);
rod(180,31,292,216);
fx('mist','落点 · 余血',191,16,139,15,186,{sy:.54});finish();

fs.mkdirSync(out,{recursive:true});
boards.forEach((p,i)=>fs.writeFileSync(path.join(out,'0'+(i+1)+'-'+names[i]+'.vfx.json'),JSON.stringify(p,null,1)+'\n',{flag:'wx'}));
