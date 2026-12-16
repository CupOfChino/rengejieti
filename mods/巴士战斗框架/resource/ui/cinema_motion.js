/* 逻辑画面 768×480，30 fps。游戏构建时输出控制表，离线预览直接使用相同帧。
   每条指令依次为图层、中心、尺寸、角度、透明度、RGB、水平锚点、图集分区。 */
(function(){
const names=['black','wood','weave','sigil','headline','latin','shards','flower','gilt','ruby','goldhand','redhand','goldpivot','redpivot','dante','chain','sunwave','emberwave','flare','edgefog','veil','strike','gleam','scatter','nova','pressure','vapour'];
const white=[1,1,1],gold=[1,.80,.48],red=[1,.055,.064],pi=Math.PI;
const sat=x=>Math.max(0,Math.min(1,x)),lerp=(a,b,f)=>a+(b-a)*f;
function ease(a,b,t){const p=sat((t-a)/(b-a));return p*p*(3-2*p)}
function key(t,track){
 for(let i=1;i<track.length;i++){let a=track[i-1],b=track[i];if(t<=b[0])return lerp(a[1],b[1],sat((t-a[0])/(b[0]-a[0])))}
 return track.at(-1)[1]
}
let rows;
function put(id,x,y,w,h,r=0,a=1,rgb=white,anchor=0,uv=0){
 if(a<=.001||w<=0||h<=0)return;
 rows.push([names.indexOf(id),x,y,w,h,r,sat(a),...rgb,anchor,uv].map(x=>Math.round(x*1000)/1000))
}
function shade(a,color=[0,0,0]){put('black',384,240,768,480,0,a,color,3)}
function pulse(t,enter,peak,exit){return ease(enter,peak,t)*(1-ease(peak,exit,t))}
function disc(name,size,angle,opacity,rgb=white){put(name,384,243,size,size,angle,opacity,rgb)}
function glint(x,y,size,angle,a,rgb=white){put('gleam',x,y,size,size*.50,angle,a,rgb)}
function title(t){
 shade(1);
 // 板条绕同一个空心七边形排列，运动方向交错，最后一条压住交叉点。
 if(t<1.74){
  const entry=[.624,.709,.745,.782,.855,.862,.897];
  const approach=[
   [[.624,-1150],[.633,-878],[.667,-878],[.70,-522],[.733,0]],
   [[.709,-1220],[.733,-583],[.767,-583],[.8,-95],[.833,0]],
   [[.745,-960],[.767,-926],[.8,-353],[.833,-176],[.9,0]],
   [[.782,-1120],[.8,-842],[.833,-515],[.867,-515],[.90,0]],
   [[.855,-1200],[.867,-976],[.9,-390],[.933,0]],
   [[.862,-1200],[.867,-1100],[.9,-321],[.933,0]],
   [[.897,-1110],[.9,-985],[.967,-220],[1,0]]
  ];
  const axes=[[-.9,1,27.5,1],[.9,1,-27.5,1],[1,.25,-77,1],[.82,-.6,50,-1],[0,-1,0,-1],[-.82,-.6,-50,1],[-1,.25,77,1]];
  for(let i=0;i<7;i++){
   const [dx,dy,angle,sign]=axes[i],p=sat((t-entry[i])/.112);
   if(p<=0)continue;
   const q=angle*pi/180,u=sign*key(t,approach[i]),f=ease(entry[i]+.10,entry[i]+.33,t);
   const x=384+dx*(i<2?93:151)+Math.cos(q)*u,y=239+dy*(i<2?141:151)+Math.sin(q)*u;
   put('wood',x,y,1100,144,angle,1,[1-.27*f,1-.50*f,1-.45*f]);
   if(f<1)put('wood',x,y,1100,132,angle,.87*(1-f),[1,.13,.18]);
   if(p<1)for(let j=1;j<=2;j++)put('wood',x-17*j*Math.cos(q)*sign,y-17*j*Math.sin(q)*sign,1100,137,angle,.17);
   // 擦光跟着当条红板走，已落稳的交叉处在下一条压入时重新变暗。
   const impact=approach[i].at(-1)[0],hit=t-impact;
   const slide=sign*lerp(-160,260,ease(-.10,.20,hit));
   put('strike',x+Math.cos(q)*slide,y+Math.sin(q)*slide,888,155,angle+(sign<0?180:0),.81*pulse(hit,-.11,-.013,.22));
   glint(x-dy*82,y+dx*64,147,angle,.74*pulse(hit,-.036,.012,.14),[1,.31,.14])
  }
  const dust=t-.74;
  disc('scatter',363+452*dust,2+dust*9,.86*pulse(t,.73,1.02,1.51),[1,.18,.055]);
  disc('scatter',397+260*dust,91-dust*13,.56*pulse(t,.83,1.03,1.45),[1,.52,.22]);
  disc('flare',525,0,.32*pulse(t,.88,1.02,1.34),red);
  shade(ease(1.59,1.704,t))
 }
 if(t<1.58)return;
 const scale=key(t,[[1.58,4.1],[1.60,3.55],[1.633,2.55],[1.667,2.53],[1.70,1.35],[1.733,1.0],[1.8,1]]);
 const alpha=ease(1.58,1.69,t)*(1-ease(2.91,3.23,t)),type=ease(1.58,1.71,t)*(1-ease(2.60,2.83,t));
 const stamp=pulse(t,1.60,1.73,2.09),after=pulse(t,2.48,2.80,3.14);
 disc('nova',403*scale,(t-1.7)*9,.42*stamp+.12*after,[.79,.012,.039]);
 disc('scatter',257+254*ease(1.69,2.29,t),-7+11*(t-1.73),.66*pulse(t,1.68,1.80,2.42),[1,.21,.055]);
 disc('flare',391*scale,0,alpha*.14+stamp*.23,[.95,.02,.021]);
 put('sigil',384,243,244*scale,244*scale,-(t-1.67)*35,alpha*(.63+.32*stamp+.25*after));
 put('weave',384,243,180*scale,180*scale,0,alpha*(.86+.14*stamp));
 glint(384,241,704,0,.34*stamp,[1,.12,.045]);
 glint(384,267,406,0,.36*stamp,[1,.63,.26]);
 put('headline',384,243-12*scale,492*scale,88*scale,0,type);
 put('latin',384,243+24*scale,260*scale,32*scale,0,type);
 glint(280+213*ease(1.72,2.07,t),263,73,-6,.76*pulse(t,1.72,1.84,2.09),[1,.88,.58])
}
function edge(warm,t,heavy=false){
 const a=warm?ease(47.15,47.32,t)*(1-ease(49.10,49.30,t)):ease(49.86,50.32,t);
 const color=warm?gold:[.86,.13,.17];
 for(let i=0;i<4;i++){
  let right=i%2===1,bottom=i>=2,axis=right?2:1;
  let u=right?-1:1,v=bottom?-1:1;
  let p=ease(warm?47.11:49.81,warm?47.48:50.29,t);
  let mid=bottom?78:right?75:55;
  let x=right?768:0,y=bottom?480:0;
  for(let j=0;j<2;j++){
   let angle=bottom?(j?49:62):(right?54+j*7:32+j*18);
   let d=mid*(p*(j?(bottom?.51:right?.73:1.36):1)-(1-p)*.7);
   put('chain',x,y+d*v,480,9.4,-u*v*angle,a*(j?.8:.96)*(heavy?1-ease(51.46,51.83,t):1),color,axis,3);
  }
  if(heavy){
   let b=ease(51.36,51.58,t);
   put('chain',x,y+v*(145*b-62),560,26,-u*v*45,b,[1,.23,.26],axis,3);
   put('gleam',x+u*41,y+v*42,212,73,-u*v*45,pulse(t,51.45,51.575,51.89),[1,.13,.09],axis)
  }
 }
}
function smoke(t){
 const a=ease(48.62,48.93,t)*(1-ease(51.81,52.05,t));
 for(let side=0;side<2;side++){
  const f=side?180:0;
  put('edgefog',384+(side?1:-1)*17*Math.sin(t*2),side?437:43,827,92,f,.69*a,[1,.84,.71],3);
  put('edgefog',384+(side?-1:1)*27*Math.cos(t*3),side?451:29,900,63,f,.87*a*ease(51.09,51.58,t),[1,.035,.04],3);
  put('edgefog',side?733:35,240+12*Math.sin(t*3+f),544,74,side?90:-90,a*.55,[.88,.74,.63],side?2:1)
 }
}
function burst(t,warm){
 if(warm){
   // 金光先越过钟面，白热浪头追上射线。烟体与火星到达最远处时，白芯已经熄灭。
   const f=t-48.49;if(f<-.17)return;
   const size=key(f,[[0,150],[.075,320],[.11,421],[.15,503],[.21,587],[.24,649],[.31,770],[.4,855],[.57,1009],[.8,1198]]);
   const rise=pulse(f,-.045,.063,.289),bloom=pulse(f,.054,.15,.39);
   shade(.19*ease(0,.045,f)*(1-ease(.16,.52,f)),[1,.81,.51]);
   disc('pressure',478+488*ease(0,.138,f),-8*f,.59*pulse(f,0,.056,.17));
   disc('nova',353+582*ease(-.02,.234,f),f*4,.91*rise,[1,.8,.42]);
   disc('nova',525+373*ease(-.012,.264,f),-f*11,pulse(f,.008,.097,.31),[1,.99,.87]);
   disc('vapour',size*1.015,2+4*f,ease(.057,.123,f)*(1-ease(.292,.57,f)));
   disc('sunwave',size,2*f,ease(.063,.131,f)*(1-ease(.251,.398,f)));
   disc('sunwave',size*.921,9-14*f,.89*bloom);
   disc('scatter',size*1.012+37,24+f*6,.82*pulse(f,.041,.185,.616),[1,.86,.51]);
   disc('scatter',size*.78+235,89-14*f,pulse(f,.04,.195,.78));
   // 大颗粒用独立的飞行、闪烁和拖尾，与成组绘制的细碎亮点错开速度。
   for(let i=0;i<39;i++){
    const v=i*2.39996+Math.sin(i*17)*.112,u=((i*113)%71)/71,delay=(i%6)*.009;
    const travel=ease(delay-.02,.39+u*.14,f);
    const dist=110+u*103+travel*(120+u*62)+f*(22+(i*23)%57);
    const d=(20+24*((i*51)%25)/25)*(1-.49*travel);
    const lit=ease(delay,delay+.058,f)*(1-ease(.39+delay,.68+u*.21,f))*(.87+.13*Math.sin(i+f*26));
    const x=384+dist*Math.cos(v),y=243+dist*Math.sin(v);
    put('flare',x,y,d*(1.65-.64*travel),d*.83,v*180/pi,lit,[1,.97,.82]);
    if(i%5===0)glint(x,y,d*2.2,v*180/pi,lit*(.66+.32*Math.sin(f*26+i)))
   }
 }else{
   // 红点先亮。外圈从剑花背后穿出，内圈的碎线和光尘晚两帧掠过。
   const f=t-51.002;if(f<0)return;
   const size=key(f,[[0,0],[.09,85],[.131,157],[.164,213],[.198,493],[.232,645],[.265,738],[.40,835],[.62,940]]);
   const sweep=ease(.085,.13,f)*(1-ease(.327,.535,f));
   disc('pressure',size*1.18,4*f,.84*sweep);
   disc('nova',size*1.31,68+f*21,.26*pulse(f,.115,.212,.37),[1,.014,.01]);
   disc('scatter',352+536*ease(.014,.445,f),-13+f*6,.87*pulse(f,0,.123,.61),[1,.063,.029]);
   disc('scatter',270+518*ease(.13,.546,f),78-f*13,.64*pulse(f,.119,.242,.73),[1,.28,.064]);
   disc('emberwave',size,0,sweep);
   disc('emberwave',size*.91,-16+f*14,.23*pulse(f,.13,.195,.332));
   for(let i=0;i<36;i++){
    const v=i*2.39996+.14*Math.sin(31*i),u=(i*17%29)/29,d=(14+(i*37%23))*(1-.79*ease(.072,.704,f));
    const r=137+u*147+f*19+ease(.155,.473,f)*(9+26*u);
    const lit=ease(0,.031,f)*(1-ease(.17,.72+u*.13,f));
    const x=384+r*Math.cos(v),y=242+r*Math.sin(v);
    put('flare',x,y,d,d*.92,v*180/pi,lit,[1,.012,.014]);
    if(i%4===1)glint(x,y,d*2.4,v*180/pi,lit*pulse(f,.10,.148+u*.097,.38),[1,.225,.104])
   }
 }
}
function pointers(t,warm,a){
 let big,small,dx=0,dy=0;
 if(warm){
  // 最初两次轻轻回摆，再在亮环触发时错轴。
  big=key(t,[[47.16,176],[47.23,181],[47.49,186],[47.92,184],[48.02,181],[48.15,198],[48.24,205],[48.3,157],[48.39,207],[48.56,207],[48.66,204]]);
  small=key(t,[[47.16,-74],[47.31,-95],[47.66,-84],[48.02,-91],[48.18,-59],[48.3,-86],[48.4,-73],[48.50,-110],[48.60,-49]]);
  dx=-10*ease(48.50,48.62,t);dy=21*ease(48.50,48.62,t);
 }else{
  big=key(t,[[49.53,83],[49.62,117],[49.70,96],[49.80,-13],[49.90,-220],[50,-450],[50.10,-560],[50.20,-692],[50.30,-655],[50.40,-615],[50.50,-597],[50.60,-580],[50.70,-561],[50.80,-555],[50.9,-550],[51.04,-540]]);
  small=key(t,[[49.53,294],[49.60,303],[49.70,450],[49.80,585],[49.9,699],[50,810],[50.10,878],[50.2,921],[50.30,969],[50.4,995],[50.6,1016],[50.8,1012],[51.03,990]]);
 }
 let name=warm?'goldhand':'redhand',jump=ease(48.5,48.62,t);
 const hx=warm?384-27*jump:384,hy=warm?243-12*jump:243;
 const spin=warm?pulse(t,48.05,48.32,48.50):pulse(t,49.62,49.96,50.43);
 if(spin>0)for(let j=1;j<=5;j++){
   const shift=j*6.7*spin,ghost=a*spin*(.27-j*.042);
   put(name,384,243,208,48,big+shift,ghost);put(name,384,243,164,44,small-shift,ghost)
 }
 const stop=warm?pulse(t,48.42,48.536,48.74):pulse(t,50.91,51.035,51.233);
 put('flare',384,243,125,125,0,.47*stop+.23*spin,warm?gold:red);
 put(name,384+dx,243+dy,208,48,big,a);put(name,hx,hy,warm?176:164,44,small,a);
 put(warm?'goldpivot':'redpivot',384,243,48,48,0,a);
 glint(384,243,198,-4,.78*stop,warm?[1,.96,.81]:[1,.69,.62]);
 glint(384+dx+79*Math.cos(big*pi/180),243+dy+79*Math.sin(big*pi/180),84,big+80,.83*(spin+stop));
 glint(hx+63*Math.cos(small*pi/180),hy+63*Math.sin(small*pi/180),62,small+60,.72*(spin+stop))
}
function seal(t,warm){
 const a=warm?ease(47.105,47.20,t)*(1-ease(49.13,49.26,t)):ease(49.505,49.69,t)*(1-ease(51.792,51.902,t));
 if(warm||t<51.9)shade((warm?.23:.28)*a);
 put('veil',384,240,768,480,0,.91*ease(47.02,47.22,t)*(1-ease(51.75,52.03,t)),white,3);
 // 四角留出高对比度剪影，徽记下方先垫背光，再绘制实体和少数近景反光。
 const arrive=warm?pulse(t,47.1,47.245,47.66):pulse(t,49.53,49.68,50.03);
 const peak=warm?pulse(t,48.38,48.625,49.08):pulse(t,50.94,51.17,51.53);
 const col=warm?gold:red;
 if(a>0){
  put('flare',381,208,482,445,0,a*(.118+.185*arrive+.075*peak),col);
  disc('scatter',241+265*(warm?ease(47.10,47.66,t):ease(49.53,50.03,t)),13*t,.72*arrive,col);
  disc('nova',385+80*arrive,6*t,.22*arrive,col)
 }
 smoke(t);edge(warm,t,!warm);
 burst(t,warm);
 if(a<=0)return;
 put('flare',381,333,warm?362:197,105,0,a*(.29+.34*peak),col);
 put(warm?'shards':'flower',381,warm?206:210,256,256,0,a);
 put(warm?'gilt':'ruby',381,198,288,248,0,a);
 const elapsed=t-(warm?47.14:49.57);
 for(const [delay,x,y] of [[.04,295,125],[.18,483,218],[.39,313,277],[.68,454,121],[1.03,368,167],[1.35,420,278]]){
  glint(x,y,67,-24+19*delay,.89*a*pulse(elapsed,delay,delay+.065,delay+.23),warm?[1,.92,.69]:[1,.66,.59])
 }
 pointers(t,warm,a);
 if(warm){
   const jitter=t<47.35||t>48.86?Math.sin(t*82)*2.2:Math.sin(t*39)*.55;
   put('dante',382+jitter,332,222,111,0,a,white,0,1);
   if((t*30|0)%7===0)put('dante',379-jitter,332,222,111,0,a*.2,white,0,1)
 }else put('dante',381,332,108,108,0,a,white,0,2);
 glint(381,334,warm?322:174,0,(arrive*.52+peak*.32)*a,col);
 glint(381+(warm?92:24),315,85,-9,.83*a*pulse(elapsed,.08,.21,.39));
}
function frames(first,last,fn){return Array.from({length:last-first+1},(_,i)=>{rows=[];fn((first+i)/30);return rows})}
const data={names,title:frames(0,107,title),clock:frames(1410,1484,t=>seal(t,true)),blade:frames(1485,1562,t=>seal(t,false))};
if(typeof module!=='undefined')module.exports=data;
else window.BusPlates=data
})()
