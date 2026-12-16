// 末击图层。用本地绘制页导出，独立种子使同一批烟尘在两处回场中保持形状。
seed=9050327;
function poly(v,c){
 g.beginPath();for(let i=0;i<v.length;i++)g[i?'lineTo':'moveTo'](...v[i]);g.closePath();g.fillStyle=c;g.fill()
}
// 沿贝塞尔切线排细笔，起、收笔各自衰减。分开的笔锋在变亮时仍能识别。
function brush(q,size,tint,start=0,stop=1,grain=0,skew=1){
 let a=[],b=[];
 for(let i=0;i<=90;i++){
  const f=i/90,t=start+f*(stop-start),u=1-t;
  const v=n=>u*u*u*q[n]+3*u*u*t*q[n+2]+3*u*t*t*q[n+4]+t*t*t*q[n+6];
  const d=n=>u*u*(q[n+2]-q[n])+2*u*t*(q[n+4]-q[n+2])+t*t*(q[n+6]-q[n+4]);
  let x=v(0),y=v(1),dx=d(0),dy=d(1),length=Math.hypot(dx,dy)||1;
  const r=size*Math.sin(Math.PI*f**skew)**.72*(1+grain*(rand()-.54))/length;
  a.push([x-dy*r,y+dx*r]);b.push([x+dy*r,y-dx*r])
 }
 poly(a.concat(b.reverse()),tint)
}
function sweep(q,size,n,tone,edge,skew=1){
 brush(q,size,tone,0,1,.21,skew);
 for(let i=0;i<n;i++){
  const v=q.map((e,j)=>e+(rand()-.5)*(j%2?size*5.8:size*4));
  brush(v,(.03+rand()**3*.22)*size,edge,rand()*.29,.76+rand()*.24,.74,skew)
 }
}
// 第 2 股气浪是一条收尖的左侧弯月，外缘先拉长，腰间细弧后扫出去。
layer('crescent',1120,328,()=>{
 glow(336,195,259,120,'#fff8ec38');
 shine('#fffdf0',6);
 sweep([525,280,48,285,55,65,1052,72],10,12,'#fffffff4','#fffefa99',.75);
 sweep([517,278,134,326,0,45,1018,80],6,9,'#fffcf8','#fffef4ad',.66);
 brush([534,281,190,311,40,89,830,87],3.6,'white');
 brush([518,281,655,275,477,206,384,229],2,'#fffbeeee');
 brush([73,152,321,33,769,80,1102,17],1.6,'#fffef0df');
});
layer('rush',896,538,()=>{
 for(let i=0;i<535;i++){
  let a=rand()*Math.PI*2,r=66+rand()**2*255;
  g.save();g.translate(448,276);g.scale(1.63,1);g.rotate(a);
  poly([[r,0],[r+180,-rand()*5],[r+365,1],[r+190,rand()*4]],i%7?'#040007de':'#710902ab');
  g.restore()
 }
 for(let i=0;i<43;i++)glow(448+(rand()-.5)*470,275+(rand()-.5)*159,54+rand()*133,rand()*91,'#06040bf9')
});
// 碎墨。外缘叠加多个振幅的扰动，留出飞白，避免均匀的实心圆点。
function bleed(x,y,w,h,col,rag=.3){
 let f=rand()*6.28,r=rand()*6.28,b=rand()*6.28,v=[];
 for(let j=0;j<78;j++){
  let angle=j*Math.PI/39;
  const k=1+rag*(.59*Math.cos(3*angle+f)+.35*Math.cos(8*angle+r)+.24*Math.sin(13*angle+b)+rand()*.38);
  v.push([x+w*k*Math.cos(angle),y+h*k*Math.sin(angle)])
 }
 poly(v,col)
}
layer('ink',1250,146,()=>{
 for(let i=0;i<33;i++){
  let a=rand()*12;
  brush([rand()*100,76+a,462,47+rand()*38,936,81+rand()*10,1160+rand()*90,69],.3+rand()*3,'#060407',0,1,.7)
 }
 for(let i=0;i<550;i++){
  let x=rand()*1224+13,y=75+(rand()-.5)*rand()**3*131;
  bleed(x,y,rand()**3*13,rand()**3*6,'#060308df',.76)
 }
});
layer('stain',1120,700,()=>{
 for(let i=0;i<265;i++){
  const x=158+rand()*836,y=x*.73-54+(rand()-.5)*165;
  let sz=rand()**3*92+17;
  glow(x,y,sz*1.53,sz,i%4?'#0b080e91':'#ffffff41');
  bleed(x,y,sz*.65,sz*.57,i%7?'#07040721':'#fafafa2e',.52)
 }
 for(let i=0;i<30;i++){
  let x=rand()*1100,y=rand()*700;glow(x,y,121,126,'#0000005c');
  for(let j=0;j<12;j++)bleed(x+rand()*63-32,y+rand()*74-37,rand()**3*11,rand()**3*13,'#000005c7',.81)
 }
 for(let [x,y] of [[320,203],[208,241],[807,481],[901,585],[881,110]]){
  for(let j=0;j<25;j++)bleed(x+rand()*134-62,y+rand()*66-30,rand()**3*13,rand()**3*16,'#040209d4',.92)
 }
});
layer('vapor',800,508,()=>{
 for(let i=0;i<97;i++){
  let x=98+rand()*614,y=52+rand()*416,w=12+rand()**2*120;
  glow(x,y,w*1.32,w,'#eee9e14c');bleed(x,y,w*.55,w*.4,'#fffefa10',.55)
 }
 // 四边收至透明，斜向冲过屏幕时避免看到烟层矩形边界。
 g.globalCompositeOperation='destination-in';g.translate(400,254);g.scale(400,254);
 let mask=g.createRadialGradient(0,0,.42,0,0,1);
 mask.addColorStop(0,'white');mask.addColorStop(.56,'#ffffffab');mask.addColorStop(1,'#ffffff00');
 g.fillStyle=mask;g.fillRect(-1,-1,2,2)
});
// 白弧沿同一对曲线由厚到薄。更换笔触时固定弧顶和两端，避免收尾时弧线下沉。
const arcOuter=[48,237,400,18,1408,28,1101,341],arcInner=[16,257,418,50,1363,-9,1114,323];
layer('arc',1264,384,()=>{
 shine('#fff0c6',9);
 sweep(arcOuter,10,16,'#fffef7','#fffdfaaf',1.45);
 sweep(arcInner,5.7,10,'#fffef7e7','#ffefe98c',1.32);
 brush([40,253,526,53,1394,26,1090,357],2.1,'#fffdeacc',.23,1);
 brush([53,235,197,197,475,156,459,243],2.8,'#fff0ddeb');
 brush([280,153,490,74,887,38,1031,70],1.3,'#fffaf2ed');
 for(let i=0;i<88;i++){let x=rand()*1080+38,y=92+.00034*(x-746)**2+rand()*29-24;oval(x,y,rand()*5,rand()*2,'#fffff6cf')}
});
// 这三层共用独立的笔触序列，旧画面仍按原始种子绘制。
const beforeTrace=seed;
seed=9050351;
layer('arcwire',1264,384,()=>{
 shine('#fff1da',6);
 brush(arcOuter,4.6,'#fffefe',0,1,.28,1.34);
 brush(arcInner,1.8,'#fffefaed',0,1,.32,1.26);
 brush([40,253,526,53,1394,26,1090,357],1,'#ffeedbc7',.09,.99);
 brush([53,235,197,197,475,156,459,243],.97,'#ffedd4c0');
});
layer('arcchips',1264,384,()=>{
 shine('#ffdfba',5);
 // 亮面在弧顶保留最久，两边先裂成几缕银丝。
 for(const [lo,hi,size] of [[.041,.172,1.1],[.18,.33,1.9],[.34,.52,3.2],[.53,.754,5.4],[.762,.824,1.45],[.84,.965,1.2]]){
  brush(arcOuter,size,'#fffff7',lo,hi,.44);
  brush(arcInner,size*.67,'#fffcf1dc',lo+.012,hi,.48);
 }
 brush(arcInner,1.85,'#fffff5eb',.32,.711,.2);
 for(let k=0;k<40;k++){
  const u=.10+rand()*.82;
  g.save();g.translate(0,(rand()-.5)*12);
  brush(arcOuter,.3+rand()*1.2,'#fff7e8cf',u,u+.004+rand()*.017,.75);g.restore()
 }
});
// 完整主刃画布中的中段始终在命中点。只画残留的亮边，不把整条主刃挤进中间。
layer('remnant',1640,98,()=>{
 glow(843,49,241,29,'#fff2db79');
 poly([[603,49],[755,42],[940,42],[1133,49],[915,56],[762,56]],'#19151c');
 shine('#fff1d5',6);
 for(const side of [-1,1]){
  g.save();g.translate(0,49);g.scale(1,side);
  brush([599,1,766,9,975,7,1142,0],3.4,'#fffef7',.018,.967,.31);
  brush([617,4,770,11,932,6,1130,4],1.25,'#ffffff',.08,.934,.4);
  for(let i=0;i<32;i++){
   let x=570+rand()*600,y=2+rand()**3*16;
   l('M'+x+' '+y+' l'+(1+rand()**3*21)+' '+(rand()-.5)*4,'#fff5e6d3',.4+rand()*1.46)
  }
  g.restore()
 }
});
seed=beforeTrace;
layer('bow',1264,384,()=>{
 sweep([50,244,438,19,1357,12,1093,342],6.4,10,'#080709','#020103cd',1.53);
 brush([93,232,400,15,1432,30,1088,343],1.65,'#09070a');
});
// 黑芯银边的主刃。平行细丝使长斜线穿过灰底和明亮的火场时仍有厚度。
layer('blade',1640,98,()=>{
 glow(820,49,812,49,'#fffaff4d');
 poly([[5,47],[329,41],[1347,40],[1633,48],[1353,58],[219,56]],'#1c1720');
 for(let side of [1,-1]){
  g.save();g.translate(0,49);g.scale(1,side);
  shine('#fff3e1',7);brush([0,2,280,10,1301,4,1640,4],3.25,'#fffefa',0,1,.21);
  brush([12,4,664,10,1192,7,1635,5],1.12,'white',0,1,.48);
  brush([172,11,816,7,1299,9,1624,10],.68,'#fff6e8d7');
  for(let i=0;i<130;i++){let x=rand()*1590;l('M'+x+' '+(3+rand()**2*15)+' l'+rand()*27+' -.2','#fffdedb2',.42+rand())}
  g.restore()
 }
});
layer('filament',1232,82,()=>{
 glow(616,41,612,39,'#fd5e526b');glow(616,41,600,17,'#ff877abf');
 shine('#ff695a',11);
 poly([[0,41],[21,38],[488,36.8],[1109,38],[1232,41],[1188,43],[587,45],[44,44]],'#ffbcab');
 l('M4 41L1226 41','#fffdf5',3.9);
 for(let i=0;i<52;i++){let x=rand()*1172;oval(x,40+(rand()-.5)*9,rand()*5,.3+rand()*.7,'#ffffecaa')}
});
layer('flake',84,64,()=>{
 glow(42,32,41,29,'#fff9e6b6');shine('#ffd7b9',5);
 poly([[12,28],[44,26],[54,28],[71,33],[43,40],[35,38]],'#fffefd')
});
// 火光只在后墙形成明亮窄带，保留地面透视和两人的暗色剪影。
layer('fire',1200,750,()=>{
 g.fillStyle=gradient(0,0,0,750,'#0f0507ec','#5f211396','#8f362454','#200a0cc1','#080307e4');g.fillRect(0,0,1200,750);
 glow(615,328,589,215,'#f4481678');glow(637,361,542,108,'#ff9d4771');
 for(let i=0;i<48;i++){
  let x=rand()*1200;
  g.fillStyle=gradient(x,130,x,369,'#160d0c02','#110505b0','#13090c4b');
  g.fillRect(x,100,1+rand()**3*29,271)
 }
 for(let i=0;i<725;i++){
  let x=62+rand()*1076,y=389+rand()*26-13,h=13+rand()**2*176;
  if(i%2)glow(x,y-.4*h,10+rand()*14,h*.8,'#ff632330');
  if(i%5===1)bleed(x,y-h*.58,rand()*10,rand()*26,'#f5581738',.62);
  const warm=gradient(x,y,x,y-h,'#ee48179f','#f6812e69','#ffd88200');
  brush([x,y+10,x+rand()*30-17,y-46,x-20,y-h*.67,x+rand()*39-19,y-h],rand()*6,warm,0,1,.97)
 }
 for(let i=0;i<355;i++){
  const x=rand()*1140+33,y=212+rand()*178;
  bleed(x,y,rand()*2,rand()**4*24+.6,i%4?'#feb665ac':'#fff3a2db',.41)
 }
 for(let i=0;i<77;i++){
  const x=rand()*1180;
  g.fillStyle=gradient(x,201,x,419,'#0e080500','#160c0bc8','#16101100');g.fillRect(x,192,rand()**2*21,236);
  for(let j=0;j<13;j++){
   const y=229+rand()*167;
   bleed(x+rand()*24,y,rand()*2.5,rand()**3*12+.3,j%4?'#ffb05096':'#fff4c5da',.63)
  }
 }
 g.fillStyle=gradient(0,364,0,555,'#19050800','#18080ac4','#0c06053e');g.fillRect(0,364,1200,386);
 for(let i=0;i<18;i++){
  const y=10+145*(i/18)**.5;
  l('M-15 '+y+'L1215 '+(y+33),'#fe66262a',1+rand()*5)
 }
 for(let j=-13;j<=13;j++){
  l('M'+(600+j*62)+' -5L'+(600+j*32)+' 179','#fc793d23',2);
  const x=600+j*38;
  poly([[x,405],[600+j*171-6,750],[600+j*171+6,750]],'#040208bd')
 }
 for(let j=0;j<60;j++){
  let y=408+rand()**3*315;
  l('M0 '+y+'L1200 '+(y+25),'#f5533014',rand()*2)
 }
});
