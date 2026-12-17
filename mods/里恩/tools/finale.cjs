// 屋顶终局分镜。游戏与浏览器共用导出的关键帧，素材见 tools/终局绘制.html。
// 每个关键帧为 [秒,相对中线的 x,中心 y,宽,高,角度,不透明度]，画高 900。
const fs=require('node:fs'),path=require('node:path');
const dir=path.join(__dirname,'../resource/屋顶');
const lines=JSON.parse(fs.readFileSync(path.join(dir,'回忆对白.json'),'utf8'));
if(lines.length!==22)throw Error('应为海滩 11 句、走廊 7 句、回场 4 句');
const out=path.join(dir,'终局.js');
const attack=8.53,impact=9,duration=146.8;
const layers=[];
function add(art,keys,linear=false,cover=false){
 const layer={art,keys:keys.map(([t,x,y,w,h,r=0,a=1])=>[t,x,y,w,h,r,a].map(v=>Math.round(v*1000)/1000)),linear,cover};
 layers.push(layer);
 return layer
}
const stationary=(art,x,y,w,h,fade,r=0,cover=false)=>add(art,fade.map(([t,a])=>[t,x,y,w,h,r,a]),false,cover);
const fill=(col,...fade)=>stationary(col,0,450,1620,920,fade,0,true);
function portraitRatio(id){
 const png=fs.readFileSync(path.join(dir,"终局",id+".png"));
 return png.readUInt32BE(16)/png.readUInt32BE(20);
}
function feet(name,ratio,points){
 add(name,points.map(([t,x,y,h,a=1])=>[t,x,y-h/2,h*ratio,h,0,a]))
}
const dust=(start,end,alpha)=>add('ash',[[start,-36,438,2000,1350,2,0],[start+.7,-24,455,2000,1350,1,alpha],[end-.3,78,512,2020,1360,-3,alpha],[end,87,524,2020,1360,-4,0]],true);
const vignette=(lo,hi)=>stationary('shade',0,450,1640,946,[[lo,1],[hi,1]],0,true);
// 入场先让两人对峙。摄影机沿调查员脚点推近，同时把里恩推出画外。
// 两次白浪之间留暗拍。第一股向四周冲散，第二股从脚下顺着左侧卷起。
add('@roof',[[0,0,446,1808,1016],[1.45,0,449,1808,1016],[2.9,810,444,4330,2436],[3.46,555,445,2780,1564],[5,480,447,2480,1395],[6.92,736,451,3590,2019],[8.85,922,436,4364,2455],[9,922,436,4364,2455]],false,true);
fill('#0b060f',[0,1],[.68,.38],[1.6,.46],[2.94,.86],[3.82,.53],[5.56,.85],[7.2,.75],[8.9,.6],[9,.98]);
for(const [i,[x,y,r]] of [[0,457,-13],[251,420,53],[-579,247,71],[155,69,-3],[620,287,68]].entries()){
 add('thread',[[.24+i*.078,x,y+175,2330,30,r,0],[1.35+i*.05,x,y,2370,29,r,.94],[3.4,x,y-80,2380,20,r-7,.62],[6.7,x,y+32,2380,24,r,.85],[9,x,y,2310,38,r,.7]])
}
feet('rien',164/472,[[0,382,622,292],[1.45,382,622,292],[2.9,1699,731,641],[3.46,1110,632,399],[5,1002,594,343],[8.9,1740,781,700]]);
const lead=[[0,-382,622,292],[1.45,-382,622,292],[2.93,-22,808,702],[3.43,-9,653,370],[4.91,-7,623,324],[6.72,-52,712,496],[7.93,-52,730,542],[8.51,-52,730,542],[8.83,-4,735,562],[9,-4,711,600]];
const spiral=require('./spiral.cjs')(lead);
layers.push(spiral.back);
// 零散的亮片跟着涡流绕身，逐个从不同高度飞出。按深度拆段，避免压在人物正面。
const sparks=[[],[]];
for(let i=0;i<19;i++){
 const begin=6.06+(i*7%19)*.058,span=.57+(i%5)*.086;
 let keys=[],side;
 for(let n=0;n<=24;n++){
  const f=n/24,t=begin+span*f,a=i*2.39996+(i*i%11)*.84+f*(1.85+(i%3)*.58);
  const r=79+(i%4)*26+f*f*(244+i%3*85),z=Math.sin(a);
  const x=-51+r*Math.cos(a),y=639-(i*61%192)-f*(127+i%5*34)+r*.16*z;
  const bright=Math.min(1,f*6,(1-f)*3.3)*(z<0?.7:1);
  const w=(11+bright*(21+i%4*7))*(1+.11*z);
  const key=[t,x,y,w,w*.46,Math.atan2(-165,r*-Math.sin(a))*180/Math.PI,bright];
  if(side!==undefined&&side!==+(z>=0)){
   if(keys.length>=2||keys[0][6]>0)sparks[side].push([...keys,key]);
   keys=[]
  }
  keys.push(key);side=+(z>=0)
 }
 if(keys.length>=2)sparks[side].push(keys)
}
for(const track of sparks[0])add('flake',track,true);
feet('@hero',.51,lead);
vignette(0,9);dust(.55,9,.55);
add('halo',[[3.08,-19,680,124,38,0,0],[3.24,0,640,992,177,0,.9],[3.64,0,604,2450,476,0,0]]);
add('splinters',[[3.08,-19,474,152,85,0,0],[3.26,0,483,1293,803,0,1],[3.69,0,460,1948,1210,2,.93],[4.95,0,434,2279,1384,6,0]]);
for(let i=0;i<2;i++){
 let x=i===0?-560:560;
 add('vapor',[[3.10,0,580,862,382,0,0],[3.42,x*.63,519,1208,668,i?22:-15,.94],[3.85,x,536,1513,898,i?14:-9,.83],[4.82,x*1.41,451,1610,972,0,0]]);
 add('gale',[[3.08+i*.04,0,651,368,57,0,0],[3.24+i*.04,-13,579,943,295,i?7:-8,.79],[3.53+i*.05,-8,379,1613,564,i?16:-12,.16],[3.90,18,60,2480,774,28,0]])
}
fill('#fff9ed',[3.08,0],[3.23,.57],[3.7,.31],[4.64,0]);
add('mist',[[6.1,-23,769,1500,220,0,0],[7.05,-27,748,1990,477,0,.26],[7.74,0,600,2037,1214,0,.32],[8.13,0,451,2325,1341,0,0]]);
layers.push(spiral.front);
// 薄光沿腰际由左向右高速擦过，避开脚边第一缕的生成时刻。
add('beam',[[6.26,-148,498,21,10,4,0],[6.74,-26,487,668,16,4,.72],[7.4,59,506,1620,15,4,.84],[7.69,175,527,1971,12,4,0]]);
for(const track of sparks[1])add('flake',track,true);
// 风头不断向外甩。亮屑从近处卷起，出鞘时手侧十字光闪亮，长斩痕留给受击镜头。
fill('#fffcf5',[6.01,0],[6.68,.09],[7.18,.16],[7.77,.09],[8.53,.22],[8.83,.31],[8.96,0]);
for(let i=0;i<41;i++){
 const begin=6.76+(i*17%41)*.04,span=Math.min(8.95-begin,.46+i%7*.082);
 const flecks=[];
 for(let j=0;j<=12;j++){
  const f=j/12,t=begin+span*f,r=115+i%4*31+f*f*(325+i%5*72);
  const a=i*2.4+f*2.62,z=Math.sin(a),dx=r*Math.cos(a);
  const w=(9+f*32)*(1+.27*z),shine=Math.min(1,f*4,(1-f)*4)*(.73+.27*z);
  flecks.push([t,-49+dx,627-i*61%161-f*(215+i%4*57)+.153*r*z,w,w*.41,-55-85*z,shine])
 }
 add('flake',flecks,true)
}
add('glint',[[8.14,-141,431,28,31,0,0],[8.34,-134,443,94,126,0,.77],
 [attack,-121,451,351,466,0,1],[8.61,-105,459,268,369,0,1],[8.76,96,524,202,263,0,.85],
 [8.88,237,501,159,221,0,0]]);
fill('#fffbf3',[8.775,0],[8.919,.96],[8.985,1],[9,0]);
fill('#c8331a',[8.945,0],[8.985,.91],[9,1],[9.78,1]);
// 命中红场只画冲击和墨线，跳过人物特写。
add('rush',[[9,0,449,1690,993,0,.28],[9.10,0,450,1870,1130,-2,1],[9.235,0,462,2440,1603,3,0]],false,true);
for(let [i,[a,b,y,r,h]] of [[9.05,9.18,447,15,235],[9.28,9.49,244,-26,55],[9.405,9.57,371,9,592],[9.63,9.78,336,-15,173],[9.68,9.795,465,-8,146]].entries()){
 add('ink',[[a,-441,y-126,1892,h*.6,r,0],[(a+b)/2,0,y,2325,h,r,1],[b,381,y+114,2199,h*.84,r,0]],true)
}
// 原画幅 1440×900。末两列为散刃残光的起止比例，长度在各自的亮灭过程中固定。
const cuts=[
 [-30,813,1468,12,43,.15,0,0],[391,920,1459,-31,31,.63,0,0],[141,-42,526,943,39,1.12,.03,.71],
 [753,-48,652,940,26,.36,.01,.34],[792,-25,1165,951,38,.5,0,0],[972,-4,1465,632,22,.33,0,0],
 [0,463,1460,183,30,.01,0,0],[5,533,1429,728,13,1.1,.02,.86],[0,243,1437,468,29,.87,.49,1],
 [0,318,810,-14,21,.02,.02,.35],[177,-22,-43,504,33,.82,.06,.73],[311,902,425,-15,17,1.02,.01,.87],
 [657,916,1458,280,21,.01,0,0],[67,-16,361,905,14,.52,0,0]
];
const D=36.8;
const point=(v,p)=>[v[0]+(v[2]-v[0])*p-720,v[1]+(v[3]-v[1])*p];
function segment(v,t,a,b,h,opacity){
 const [x,y]=point(v,(a+b)/2),angle=Math.atan2(v[3]-v[1],v[2]-v[0])*180/Math.PI;
 return [t,x,y,Math.max(1,Math.hypot(v[2]-v[0],v[3]-v[1])*(b-a)),h,angle,opacity]
}
const diagonal=[90,-85,1488,961];
const fixed=(id,x,y,w,h,r,pairs)=>stationary(id,x,y,w,h,pairs,r);
// 在黑底亮屑和灰底墨迹之间翻相，先出现墨线，再从同一位置透出银色双边。
fill('#060509',[9.76,1],[10.15,1],[10.26,0]);
fill('#bcb9b5',[10.08,0],[10.205,1],[11.14,.94],[11.47,0]);
for(let [i,v] of cuts.entries()) add('ink',[segment(v,10.085+i*.011,0,1,4,0),segment(v,10.37,0,1,6+i%5,.92),segment(v,11.06,0,1,4+i%5,.88),segment(v,11.4,0,1,4,0)]);
add('stain',[[9.81,0,450,1460,912,0,0],[10.14,0,450,1510,944,0,1],[10.91,9,442,1654,1034,-1,.92],[11.55,9,419,1780,1113,-2,0]],false,true);
fixed('bow',22,350,1245,372,0,[[9.88,0],[10.19,.93],[11.15,.89],[11.49,0]]);
// 灰底显影时才出现无面具受击轮廓。墨渍在背后，斜刃和零落亮屑从前面划过。
const model=path.join(__dirname,'../Assets/Resources/Texture/RoleModel/里恩武器动作预览');
const pivots=JSON.parse(fs.readFileSync(path.join(model,'pose-pivots.json'),'utf8').replace(/^\uFEFF/,''));
const response=require('./reaction-frames.json').open.gethit.filter(k=>k.includes('_react_'));
const recoil=response.map((pose,i)=>{
 const {x,y}=pivots['rien_'+pose+'.png'],f=i/(response.length-1),scale=(567-35*f)/454;
 return [10.125+i/30,-75+(191.5-x)*scale,735-18*f-(y-227)*scale,383*scale,454*scale,0,Math.min(1,i/2)]
});
// 后仰结束后留在斩痕里，回到全景时顺着同一脚点拉远，避免出现两个里恩。
for(const [t,x,foot,h,a] of [[10.82,27,705,511,1],[10.99,31,693,493,1],
 [11.075,39,667,447,1],[11.16,57,590,302,.96],[11.235,66,531,183,.65],[11.31,61,521,162,0]])
 recoil.push([t,x,foot-h/2,383/454*h,h,0,a]);
for(const [i,x] of [-367,70,479].entries())add('vapor',[[9.76,x,404+x*.68,327,195,D,0],[10.03,x,399+x*.68,726,425,D,.66],[10.67,x,373+x*.66,880,591,D,.22],[11.24,x+19,323+x*.79,949,724,D,0]]);
add('recoil',recoil,true).silhouette=true;
add('ink',[segment(diagonal,9.75,0,1,54,1),segment(diagonal,10.16,0,1,76,1),segment(diagonal,11.19,0,1,59,1),segment(diagonal,11.68,0,1,37,0)]);
add('blade',[segment(diagonal,9.78,0,1,42,.23),segment(diagonal,10.07,0,1,61,.71),segment(diagonal,10.38,0,1,68,.39),segment(diagonal,11.18,0,1,61,.63),segment(diagonal,11.52,0,1,65,0)]);
for(let i=0;i<21;i++){
 let f=.12+(i*73%113)/147,[x,y]=point(diagonal,f),t=9.81+i*.016,r=13+i%6*4;
 add('flake',[[t,x,y,r,r*.7,D,0],[t+.19,x,y,r*2,r*1.5,D+8,1],[t+.47,x+11,y+(i%2?17:-17),r,r*.88,D,.96],[t+1.03,x+74,y+(i%2?127:-103),r*.81,r*.55,D+44,0]])
}
// 出刀后的两人和回场共用脚点、主刃与余光。用火墙的明亮窄带衬出中间的人影。
function aftermath(t,e,back){
 const fadeIn=back?t+.21:t+.46,rest=back?.89:1;
 const backdrop=(name,x,y,w,h,a)=>stationary(name,x,y,w,h,[[t,back?a:0],[fadeIn,a],[e,a]],0,true);
 backdrop('@roof',0,417,1724,971,.94);
 backdrop('#21050d',0,450,1620,920,.53);
 backdrop('fire',0,450,1548,966,1);
 const hero=back?[[t,-61,501,127],[e,-61,501,127]]:[[t,-93,522,166,0],[t+.33,-77,512,142,1],[t+.99,-61,501,127],[e,-61,501,127]];
 const enemy=back?[[t,46,506,137],[e,46,506,137]]:[[t,71,529,178,0],[t+.33,55,519,152,1],[t+.99,46,506,137],[e,46,506,137]];
 feet('@hero',.51,hero);feet('recoil',383/454,enemy);
 // 复色后锁定白弧的构图。沿原曲线逐渐换成细笔和断续亮边。
 const arc=(key,fade)=>stationary(key,23,355,1279,377,fade);
 if(!back)add('arc',[[t,100,343,983,287,0,0],[t+.46,40,353,1192,366,0,.9],
   [t+1.12,23,355,1279,377,0,1],[12.72,23,355,1279,377,0,.94],
   [13.41,23,355,1279,377,0,.24],[14.18,23,355,1279,377,0,0]]);
 // 回到屋顶后，四句都在同一击的定格里完成。保留下落斜光和上方弧线，只让碎光微微闪动。
 if(back)arc('arc',[[t,.76],[e,.76]]);
 arc('arcwire',back?[[t,.67],[e,.67]]:[[12.48,0],[13.17,1],[13.94,.87],[15.03,.26],[e,.26]]);
 arc('arcchips',back?[[t,1],[e,.75]]:[[13.08,0],[13.86,.92],[14.58,1],[e,1]]);
 // 每段只改变笔宽和亮度。先固定全长褪成细丝，再留下原位置的一小段光。
 const line=(art,v,a,b,states)=>add(art,states.map(([time,h,alpha])=>segment(v,time,a,b,h,alpha)));
 for(const [i,v] of cuts.entries()){
  const [,,,,weight,delay,a,b]=v,h=weight*1.37;
  const s=11.12+(i*17%13)*.026,m=12.52+delay*.63;
  if(!back){
   line('filament',v,0,1,[[s,h*.58,0],[s+.27,h*.82,.6],[s+.75,h,1],[m,h,1],
      [m+.58,h*.74,.94],[m+1.24,h*.35,.69],[m+1.92,h*.13,0]]);
   for(let j=0;j<2;j++){
    const start=m+.59+j*.81+i%3*.08,[x,y]=point(v,b>a?(j?b:a):(j?.78:.25));
    add('flake',[[start,x,y,11,8,13,0],[start+.14,x,y,32,24,36,1],[start+.79,x-21+j*54,y+43,14,10,116,0]])
   }
  }
  if(b>a){
   line('filament',v,a,b,back?[[t,h*.69,.91],[e,h*.39,.63]]:
    [[m+.17,h*.68,0],[m+.83,h*.83,.97],[15,h*.69,.91],[e,h*.69,.91]]);
  }else if(!back){
   // 横穿人物的几根线晚一拍才断，不让整个画面同时熄灭。
   const k=(i*37%13)/24,split=13.63+(i%4)*.19;
   line('filament',v,k,k+.38,[[split-.61,h*.62,0],[split,h*.74,.89],[split+.82,h*.45,.78],[split+1.36,h*.14,0]]);
  }
 }
 // 主斩两端由银边变为细线，命中点的短亮痕保留到回忆之后。
 if(!back)line('blade',diagonal,0,1,[[t,56,0],[t+.52,65,.97],[12.12,74,1],
   [12.68,77,1],[13.12,53,1],[13.51,27,.91],[13.88,12,.63],[14.36,6,0]]);
 line('remnant',diagonal,0,1,back?[[t,54,1],[e,54,1]]:
   [[12.55,72,0],[13.12,70,.89],[13.58,66,1],[15,54,1],[e,54,1]]);
 // 刀口的亮点沿原来斜率散落，黑场之后不再补发爆闪。
 if(!back)for(const [i,p] of [.38,.41,.65,.666,.376,.681,.639,.403].entries()){
  const [x,y]=point(diagonal,p),s=13.45+i*.185,side=i%2?1:-1;
  add('flake',[[s,x,y,4,4,D,0],[s+.10,x+side*5,y+2,23,16,D,1],
    [s+.29,x+side*12,y+6,12,11,D+42,.71],[s+.58,x+side*17,y+23,6,5,D+66,0]])
 }
 if(!back){
  fill('#c7c1bf',[t,0],[11.39,.42],[11.97,.16],[12.47,0]);
  for(const [i,x] of [-541,-196,269,594].entries())add('vapor',[[t,x,456,943,637,22*i,0],[11.56,x,454,1054,826,i*28,.62],[12.2,x*1.11,435,1086,854,i*28,.31],[13.46,x*1.77,154,1324,1036,i*30,0]]);
  add('splinters',[[11.14,0,437,574,376,0,0],[11.73,12,413,1319,875,7,.89],[12.61,16,444,2310,1466,14,0]]);
 }
 dust(t,e,.76*rest);vignette(t,e)
}
aftermath(11.12,16.2,false);
fill('#000000',[15.04,0],[15.36,1],[16.1,1],[17.09,0]);
// 海面从地平线逐渐落到岸边，最后一问才出现孩子的背影。
add('sea',[[16,0,919,1640,1845,0,0],[17.1,0,907,1640,1845,0,1],[26,-9,804,1670,1879],[76,12,572,1720,1935],[86,2,521,1700,1913],[90,0,55,1634,1838],[92.7,0,34,1624,1827]],false,true);
for(let i=0;i<8;i++){
 const t=17.2+i*9.3;
 add('mist',[[t,-80,623,1550,126,0,0],[t+4.7,35,677,1750,219,-3,.134],[t+8.9,125,735,1920,300,-1,0]])
}
feet('shore',.6,[[89.42,10,792,288,0],[90.37,5,754,276,1],[92.68,0,747,271,1]]);
vignette(16,92.6);
stationary('hall',0,450,1650,928,[[92,1],[132.35,1]],0,true);
fill('#1e1520',[92,.28],[132.35,.08]);
feet('child',portraitRatio('child'),[[92,0,843,474],[93.31,0,821,479],[93.91,0,822,487,0]]);
feet('father',portraitRatio('father'),[[93.41,0,900,791,0],[94.11,0,904,801],[110,0,933,859],[119.4,0,942,875],[119.89,0,949,879,0]]);
feet('child',portraitRatio('child'),[[119.46,0,868,523,0],[120.01,0,855,528],[128.83,0,853,567],[129.0,0,852,568,0]]);
feet('smile',portraitRatio('smile'),[[128.83,0,853,567,0],[129,0,852,568],[132.34,0,861,583]]);
dust(92,132,.26);vignette(92,132.36);
fill('#000000',[91.67,0],[92,1],[92.86,0]);
aftermath(132.32,duration,true);
fill('#fffdf9',[130.89,0],[132.13,1],[132.42,1],[133.22,0]);
fill('#fffdf9',[145.37,0],[146.23,1],[duration,1]);
const starts=[904.13,910.63,917.41,922.4,936.65,944.39,949.67,957.41,965.4,971.92,976.4,981.12,983.12,992.17,997.41,1006.63,1009.98,1015.86,1019.57,1023.7,1026.97,1029.68];
const daughter=new Set([0,2,4,9,10,15,16,17]);
const dialogue=lines.map((line,i)=>{
 const start=starts[i]-887,stop=i===10?91.69:i===17?131.64:i===21?145.45:starts[i+1]-887-.08;
 return [+start.toFixed(3),+stop.toFixed(3),i===19?'$lead':daughter.has(i)?(i<10?'女孩':'良秀'):'里恩',line]
});
const places=[[16.82,23.25,'曾经的某片海滩'],[92.39,99.27,'过去，食指的走廊'],[132.83,138.52,'蜘蛛巢  /  屋顶']];
// 只插入新镜头。旧时间表、两次气浪、逐帧图集和回忆均按原速采样。
const inserts=require('./crescendo.cjs')();
const current=require('./spiral.cjs').current();
const gust=require('./spiral.cjs').gust();
require('./charge.cjs')(layers,inserts,current,gust);
const projection=require('./projection.cjs')(layers,inserts,dir);
const added=inserts.reduce((n,c)=>n+c.shot.duration,0),shift=t=>+(t+added).toFixed(3);
for(const pair of [...dialogue,...places]){pair[0]=shift(pair[0]);pair[1]=shift(pair[1])}
// 屋顶回忆按有声对白的序号排列，地点切换不占语音号。调查员用本名和字幕。
// 从末页读出每条 Ogg 的真实长度，网页跳转到半句时也能从对应位置起播。
const voices=dialogue.map(([time,,speaker],i)=>{
 if(speaker==='$lead')return null;
 const id='S903V-'+(2104+i),file=path.join(dir,'../sound/03 剧情与反应/屋顶回忆',id+'.ogg');
 if(!fs.existsSync(file))return null;
 const ogg=fs.readFileSync(file),head=ogg.indexOf('vorbis'),tail=ogg.lastIndexOf('OggS');
 if(head<1||tail<head)throw Error('语音文件不完整 '+id);
 const length=Number(ogg.readBigUInt64LE(tail+6))/ogg.readUInt32LE(head+11);
 if(!(length>0&&length<30))throw Error('语音时长错误 '+id);
 return {id,time,until:+(time+length).toFixed(4)}
});
// 一阶段回跳时换声。摘面具后先在本轨回跳，再于间奏中换声，完整人声高潮仍交给终局。
const music={first:138,repeat:21.6,second:198.4,returnTo:85.701,climax:222.663,toBacking:3.4,toVocal:2,
 backingEnd:250.453,backingReturn:86.801,swapAt:138,swapFade:.24,vocalTail:1.18,backingTail:.42};
// 人声落尽后才接入钢琴。三次交叠，最后一遍越过接点，让原曲尾和弦落在末句之后。
const piano=287.15,phrase=23.52;
music.mix={
 sections:[[0,music.climax],...[1,2,3].map(n=>[+(piano+n*phrase-music.climax).toFixed(3),piano])],
 overlap:1.28,
 gain:[[0,1],[33.3,1],[35.1,.39],[144,.39],[150.4,.49],[162.52,.49],[shift(duration),0]]
};
// 顶部歌词跟随连续的原曲。长片末句持续到海滩间奏，早于走廊退场。
const words=fs.readFileSync(path.join(dir,'飘词.js'),'utf8');
const lyrics=JSON.parse(words.slice(words.indexOf('{')));
const overlay=require('../../巴士战斗框架/tools/cinema_lyrics.js').layers(lyrics,{start:music.climax,lastUntil:286.75});
if(overlay.length!==12)throw Error('请核对终局歌词覆盖范围');
const text='window.RienFinale = '+JSON.stringify({attack:shift(attack),impact:shift(impact),projection:projection.window,dialogue,voices,places,music,
 board:{duration:shift(duration),layers,inserts,overlay}})+'\n';
const check=process.argv.includes('--check');
const backup=path.join(__dirname,'../temp/可直接删除/终局分镜备份');
function exportPiece(file,bytes,suffix){
 if(fs.existsSync(file)){
  const old=fs.readFileSync(file);
  if(old.equals(bytes)||(file===out&&old.toString('utf8').replace(/\r\n/g,'\n')===text))return;
  if(!check){
   fs.mkdirSync(backup,{recursive:true});
   fs.copyFileSync(file,path.join(backup,Date.now()+suffix),fs.constants.COPYFILE_EXCL)
  }
 }
 if(check)throw Error('需执行 node tools/finale.cjs 更新 '+file);
 fs.writeFileSync(file,bytes)
}
for(const [name,bytes] of [['spiral',spiral.png],['current',current.png],['gust',gust.png],['glint',require('./spiral.cjs').glint()]]){
 exportPiece(path.join(dir,'终局',name+'.png'),bytes,'-'+name+'.png')
}
exportPiece(path.join(dir,'终局','mirror.png'),projection.png,'-mirror.png');
exportPiece(out,Buffer.from(text),'.js');
