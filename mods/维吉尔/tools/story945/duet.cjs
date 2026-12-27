// 依次交给冰斧、裹尸袋、返场冰斧、血枪。时间全部取剧情时序的全局帧。
'use strict'
module.exports=async function duet(a,cut){
 const {g,asset,draw,box,veil,poly,stroke,glow,camera,scene,shade,streaks,sparks,impact,king,subtitle,cl,lin,s,ease,mix,rand,key,TAU,sin,cos}=a
 for(const [tag,code] of [['blue','20901'],['violet','20701']]){
  const f=code+'_ego_passiveBanner'
  await asset(tag,'ui',f+'/'+f)
 }
 await asset('crack','old','fracture1')
 await asset('axe','r','axe');await asset('drag','h','idle')
 for(const [tag,first,last] of [['r',1,14],['h',8,30]]){
  for(let n=first;n<=last;n++)await asset(tag+n,tag,'skill1_'+n)
 }
 await asset('hurt','boss','dmg')
 const finish=await require('./lance.cjs')(a,cut)
 const {pair,wind,throwAxe,axeExit,bag,blows,rush,spin,overtake,dive,iceHit,pierce,charge}=cut
 function mist(t,ice=false){
  const grad=g.createLinearGradient(0,-45,0,510)
  grad.addColorStop(0,ice?'#3c0618':'#280927')
  grad.addColorStop(.5,ice?'#7b192b':'#540538')
  grad.addColorStop(1,ice?'#400815':'#28052e')
  box(grad,-1200,-600,3200,1800)
  if(ice)glow(411,265,666,162,'#67bcd9',.51)
  for(let i=0;i<15;i++){
   const r=rand(i+8),x=1050*rand(i)+55*sin(.037*t+i)-120
   glow(x,183+211*r+28*cos(i+.06*t),138+100*r,90*r+43,ice?'#b8ebff':'#851875',.12+.13*rand(i+31))
  }
 }
 function shards(t,x,y,scale=1){
  for(let j=0;j<58;j++){
   const u=rand(j+54),p=((t*(.012+.011*u)+u*7)%1+1)%1
   const a=TAU*rand(j),r=(25+218*p)*scale,q=x+r*cos(a),v=y+r*.63*sin(a)+p*p*88-47*p
   const l=(3+rand(j+9)*13)*scale,b=cos(t*.22+j),d=sin(t*.22+j)
   poly(j%3?'#bfffff':'#57bce5',[q+l*b,v+l*d,q-d*l*.31,v+b*l*.31,q-b*l,v-d*l,q+d*l*.21,v-b*l*.23],.89*sin(p*Math.PI))
  }
 }
 function intro(t){
  const exit=s(t,cut.break,62),open=ease(lin(t,0,10)),f=1-open+exit
  box('#0a040f')
  for(const side of [-1,1]){
   const y=238+side*119,dy=side===-1?1:-1,col=side===-1?'#45caff':'#de42ff'
   g.save();g.translate(400,y);g.rotate(-.066)
   g.beginPath();g.rect(-475,-115,950,230);g.clip()
   const tag=side===-1?'blue':'violet'
   const z=(920+110*s(t,9,56))/a.img(tag).width
   draw(tag,side*(f*920+48-1.4*t),-5,z,.5,.46)
   box('#000011',-500,-160,1000,340,.14)
   for(let j=0;j<46;j++){
    const l=rand(j)*312+84,v=-115+rand(j+64)*230
    const x=dy*((t*(18+j%9)+rand(j+34)*1100)%1300-825)
    poly(col,[x,v,x+l*dy,v-1,x+l*dy,v+1.1],rand(j+47)*.39)
   }
   g.restore()
  }
  for(let i=0;i<4;i++){
   const y=[24,229,245,465][i],col=i<2?'#60d8ff':'#f148ff',pts=[]
   for(let x=0;x<=810;x+=5)pts.push(x,y-(x-400)*.066+rand(x+t*5+i)*9-4)
   stroke(col,8,pts,.27);stroke(col,2.5,pts)
  }
  const p=s(t,19,32),fracture=s(t,31,50)
  draw('crack',423,243,.69+p*.59,.5,.5,.1,.87*p)
  for(let j=0;j<12;j++){
   const dir=j*TAU/12+.37*rand(j),path=[423,243]
   for(let z=1;z<=9;z++){
    let d=z*68*fracture,an=dir+(rand(j*12+z)-.5)*.25
    path.push(423+cos(an)*d,243+sin(an)*d)
   }
   stroke('#0b010c',8+rand(j)*9,path,fracture)
   stroke('#ffab50',2.4+2.1*rand(j),path,s(t,43,55))
  }
  impact(t-cut.break,423,243,3,'#ffc885',35)
  veil('#fff3db',.91*cl(1-Math.abs(t-cut.break-1)/5))
 }
 function twin(t){
  const step=s(t,pair,wind),charge=ease(lin(t,80,wind)),x=432+560*charge
  camera(305+50*step,251,1.28-.16*step,-.012)
  scene(t)
  glow(249,362,94,15,'#000004');draw('r1',251,361,.393,.51,1)
  glow(x,360,147,18,'#040008')
  if(charge>0)for(let i=1;i<=3;i++)draw('h8',x-54*i,361,.414,.76,1,0,.34-i*.07)
  draw(t<76?'drag':'h8',x,361,.414,.74,1)
  if(t>77)streaks(t,x,277,31,charge,'#9d3855')
  g.restore();veil('#fff0ce',cl(1-(t-pair)/5))
 }
 // 俯视投掷平面。刃光和柄端的残影由同一角度投影，前后景共用旋向。
 function twirl(x,y,z,tilt,angle,depth){
  g.save();g.translate(x,y);g.rotate(tilt);g.scale(z,z*depth)
  glow(0,0,186,178,'#77d7ff',.54)
  for(let j=3;j>=0;j--)draw('axe',-j*5,0,1,.36,.48,angle-.16*j,j===0?1:.22/j)
  for(let j=0;j<3;j++){
   const blade=j!==1,arc=blade?2.46:1.48
   const start=angle+(blade?-1.3:1.72)-.28*j
   const pts=[],inside=[]
   for(let i=0;i<=32;i++){
    const k=i/32,b=start-arc*k,r=[147,138,168][j]-k*11+2*rand(i+j)
    const width=[27,13,6][j]*sin(k*Math.PI)**.65*(.7+.45*rand(47*j+i))
    pts.push(r*cos(b),r*sin(b));inside.unshift((r-width)*cos(b),(r-width)*sin(b))
   }
   poly('#91ebff',[...pts,...inside],.94)
   stroke('#f2ffff',j===0?6:3,pts,.96)
  }
  glow(115*sin(angle),-115*cos(angle),69,80,'#c8ffff',.67)
  g.restore()
 }
 // 冰屑拖在后方，横向擦过镜头，避免整屏白闪吃掉离手姿势。
 function wake(t,x,y,tilt,power){
  if(power<=0)return
  g.save();g.translate(x,y);g.rotate(tilt)
  glow(-173,0,473,80,'#8bdeff',power*.62)
  for(let i=0;i<34;i++){
   const speed=34+rand(i+8)*46,u=(rand(i)*820+t*speed)%820
   const v=(rand(i+52)-.5)*(94+u*.23),w=(1+rand(i+32)**3*11)*power
   const length=38+rand(i+82)**2*365
   poly(i%3?'#cbfbff':'#ffffff',[-u,v,-u-length*.25,v-w,-u-length,v-w*.3,-u-length*.31,v+w*.32],power*(1-u/930))
  }
  g.restore()
 }
 function rodya(t){
  const d=t-wind,near=s(t,wind+4,wind+23),release=t-throwAxe
  if(t<throwAxe+43){
   const travel=lin(t,throwAxe,axeExit),pan=s(t,axeExit-4,axeExit+2)
   const follow=lin(t,axeExit,throwAxe+43),reveal=s(follow,.28,1)
   camera(400+803*pan+414*follow,240-18*pan,1+.12*pan)
   mist(t,true)
   const u=key(t,[[wind,1],[103,2],[107,3],[111,4],[114,5],[116,6],[119,7],[121,8],[122,9],[123,10],[147,11],[149,12],[151,13],[156,14]])
   const z=.392+.30*near,px=155+217*near+77*s(t,144,151),py=342+88*near
   const drift=sin(t*.21)*2.1
   draw('r'+u,px,py+drift,z,.5,1)
   if(d>=22&&t<throwAxe){
    const p=s(d,22,42)
    glow(px-66,245,169,174,'#5df6ff',.49*p)
    shards(d,px-76,240,.96)
    for(let j=0;j<13;j++){
     let a=rand(j)*TAU,r=146*rand(j+132),x=px+cos(a)*r,y=249+sin(a)*r
     glow(x,y,64,4,'#b8faff',.81*p,a+1.1)
    }
   }
   g.restore()
   if(release>=0){
    const x=485+471*travel*(.64+.36*travel**2)+60*Math.max(0,t-axeExit),y=235-46*travel
    if(reveal>0){
     camera(530-235*(1-reveal),260,1.32+.34*reveal)
     g.globalAlpha*=reveal
     scene(t);target(t,568,365,.42,-1)
     g.restore()
    }
    wake(release,x,y,-.075,(1-s(release,6,16))*(1.27-.72*s(release,2,6)))
    if(t<axeExit)twirl(x,y,1.02-.31*travel,-.075,1.1+.73*release,.38)
    glow(938-780*follow,213,393,136,'#b0e9ff',.63*sin(follow*Math.PI))
    for(let j=0;j<28;j++){
     const dx=release*(11+42*rand(j+22)),dy=(rand(j)-.5)*(116+dx*.22)
     glow(886+rand(j+11)*235-dx,191+dy,5+rand(j)*22,3,'#c7ffff',.91*(1-follow),-.075)
    }
    veil('#e8fcff',.66*cl(1-release/3))
   }
  }else{
   camera(530,260,1.66-.55*s(t,193,bag))
   scene(t);target(t,568,365,.42,-1)
   g.restore()
  }
  sparks(t-123,316,208,.88,'#cdfbff',21)
 }
 function target(t,x,y,z,age){
  const hit=age>=0&&age<10
  if(hit){
   glow(x,y,341*z,48*z,'#050006',.95)
   draw('hurt',x+10*cl(1-age/10),y,z*.745,.55,.966)
  }else king('idle',x,y,z,t,1,-1)
  for(let j=0;j<18;j++){
   const u=rand(j+378),v=rand(j+33)
   glow(x+(u-.55)*276*z,y-(163+v*259)*z,13*z,25*z,'#b90927',.72,.5)
  }
 }
 function bash(t){
  const j=blows.findLastIndex(v=>v<=t),p=t-(blows[j]??-50),left=(blows[j+1]??rush)-t
  const inside=j>=0&&p<10,last=j===blows.length-1
  const shock=inside?(1-p/10):0,close=s(t,313,325)*(1-s(t,330,337))
  const rushIn=s(t,rush-9,rush),away=s(t,rush,rush+11)
  const x=577,hitY=last?297:222+(j%2)*19
  camera(396+44*shock-17*close,246+20*close,1+(j%2?.38:.21)*shock+.37*close,-.053*shock*(j%2?1:-1),shock*24,t)
  mist(t)
  target(t,x,355,.39,j<0?-1:p)
  if(j>=0)sparks(p,x-8,hitY,1,'#ffefa4',27)
  let n=8,px=190,anchor=.74
  // 接触点按袋头定位。横扫时对齐双脚，举袋和下砸时以抓袋的手为支点。
  if(t<blows[0]-3){px=135+99*s(t,bag,229);n=8}
  else if(t<blows[4]+4){
   const swat=inside&&p<5
   if(swat){n=j%2?15:9;px=218;anchor=.04}
   else if(left<=3){n=14;anchor=.47;px=250}
   else if(p<7){n=10;px=245;anchor=.42}
   else{n=key(p,[[0,11],[8,12],[10,13]]);anchor=.61;px=199}
  }else if(t<blows[6]){
   n=key(t,[[299,16],[301,17],[303,18],[304,19],[305,20],[306,21],[308,22],[309,23],[310,24],[313,25],[315,26],[318,27],[320,21],[322,22],[323,23]])
   px=291+128*s(t,303,310)-74*s(t,314,323);anchor=n===21?.45:n>=24?.77:.57
  }else{n=p<2?28:p<4?29:30;px=271-148*s(p,6,15)+838*rushIn;anchor=.13}
  const floor=353+5*sin(t*.32)
  if(t<rush+4){
   glow(px+12,floor,125,19,'#100016')
   const pose='h'+n,flip=t>=blows[5]&&t<blows[5]+8?-1:1
   draw(pose,px,floor,.433,anchor,1,0,1,flip)
   if(t<blows[0]-2)glow(px-85,331,131,17,'#e8624d',.27)
  }
  if(j>=0&&p<8){
   const vertical=j>=5
   const ay=vertical?300:hitY,hue=j%2?'#d69955':'#945537'
   g.save();g.translate(334,ay);g.rotate(vertical?1.3:0)
   g.scale(1,j%2?1:-1)
   const band=[],bottom=[]
   for(let q=0;q<=34;q++){
    const k=q/34,b=-2.65+3.07*k+.19*p,cs=cos(b),sn=sin(b),w=sin(k*3.13)
    band.push(cs*241,sn*134);bottom.unshift(cs*(241-w*42),sn*(134-w*45))
   }
   poly('#230e19',[...band,...bottom],.86*shock);stroke(hue,3.5,band,shock)
   g.restore()
   glow(391,ay,271,7,'#ffc352',shock,vertical?1.08:j%2?.12:-.15)
  }
  if(j>=0){
   if(t-blows[5]>=0&&t-blows[5]<14)impact(t-blows[5],513,269,1.16)
   if(j!==5){
    g.save();g.translate(524,hitY);g.rotate(.94*j+.22)
    g.scale(1.12,.91);impact(p,0,0,last?1.58:1.18,'#ffc768',26+2*j)
    g.restore()
   }
   for(let i=0;i<22;i++){
    const x0=531-rand(i+20)*ease(p/17)*275,y0=hitY+(rand(i)-.5)*244*ease(p/14)
    const w=cl(p/5)*cl(1-p/16)
    poly(i%2?'#810a1c':'#420510',[x0,y0,x0+4,y0-3,x0+51*w,y0+(rand(i)-.6)*44*w],w)
   }
  }
  if(t>=rush-5){
   const z=1-away
   for(let i=0;i<18;i++){
    const x0=mix(-242,620,rushIn)+i*11-51*away,y0=249+113*(rand(i)-.5)
    poly(i%2?'#ffe7ab':'#ffbd75',[x0,y0,x0-840*z,y0-28*z,x0-465*z,y0+17*z],.5*z)
   }
   impact(t-rush,554,250,1.27)
  }
  g.restore()
  if(inside)streaks(t,508,hitY,30,shock,'#f6a25a')
 }
 // 追上近景的斧头，再越过它沿飞行方向急推。速度线从目标向外掠过。
 function chase(t,vanishX,vanishY){
  const d=t-spin,pass=lin(t,spin,overtake),push=s(t,overtake,dive)
  const approach=s(t,spin,overtake-6)
  streaks(-d*1.6,vanishX,vanishY,63,1.64*(1-s(t,dive,iceHit)),'#defbff')
  for(let j=0;j<27;j++){
   const b=TAU*rand(j+882),r=(rand(j+92)+d*(.046+.046*rand(j+44)))%1
   const dist=135+502*r*r,a=sin(Math.PI*r)
   glow(vanishX+dist*cos(b),vanishY+dist*sin(b),42*r,4*r,'#b9faff',a,b)
  }
  if(t<overtake+2){
   const cross=Math.max(0,(t-overtake+8)/8)**2
   const x=86+203*approach-422*cross,y=177+56*approach+37*cross
   wake(d,x,y,.14,.42+.18*pass)
   twirl(x,y,.84+.23*pass+.94*cross,.48-.08*pass,1.49+.71*d,.41)
  }
  glow(vanishX,vanishY,517,43+141*push,'#74cfff',.38*(1-s(t,dive-1,iceHit)))
 }
 function ice(t){
  const hit=t-iceHit,p=t-pierce
  const recoil=hit>=0&&hit<=10?1-hit/10:0
  // 追镜末端紧贴肩部，贴近后掠入最后一击，拉回原本的贯穿构图。
  const advance=lin(t,spin,dive),push=advance**4,pull=ease(hit/13)
  const close=lin(t,dive,iceHit)
  const zoom=mix(.76+.19*advance+1.82*push+.62*close,1.55,pull)
  const cx=mix(391+127*advance+12*push-4*close,491,pull),cy=mix(248-27*push,242,pull)
  camera(cx,cy,zoom,-.031*recoil,hit===0?0:recoil*17,t)
  mist(t,true);target(t,581,363,.385,hit)
  if(hit<0){
   g.restore()
   chase(t,400+(552-cx)*zoom,240+(219-cy)*zoom)
   camera(cx,cy,zoom)
  }
  if(t>=dive&&hit<=0){
   const x=552-197*(1-close**1.55),y=219+15*(1-close)
   // 末段用刃尖作锚点，抵达命中点立刻停转，尾光交给冰晶。
   g.save();g.translate(x,y);g.rotate(-.07);g.scale(.59,.59)
   wake(t-dive,0,0,0,1.25)
   // 拖尾从刃后拉开，把刃尖和皇帝之间的距离留给观众。
   for(let k=0;k<8;k++){
    const side=k%2?1:-1,dy=side*(22+rand(k)*32),u=rand(k+12)*32
    const pts=[-22-u,dy*.63,-80,dy,-199-133*rand(k+5),dy*.88,-86,dy-side*(4+rand(k+9)*12)]
    poly(k%3?'#a4eeff':'#ffffff',pts,.87)
   }
   const angle=Math.PI/2-.93*(1-close)
   draw('axe',-34,0,1,.68,.024,angle-.11,.23)
   draw('axe',0,0,1,.68,.024,angle)
   glow(-26,0,82,41,'#caffff',.66)
   glow(-69,19,96,7,'#efffff',.88)
   g.restore()
  }
  if(hit>=0){
   impact(hit,552,219,mix(.92,1.55,pull),'#a7faff');shards(t,535,251,.88)
   glow(537,223,111,131,'#80eeff',(.41+.35*pull)*(1-s(p,1,20)))
   for(let i=0;i<26;i++){
    const w=rand(i+275)*7+2,y=194+102*rand(i+55),x=548+72*rand(i+771)
    poly(i%2?'#bcf3ff':'#80cef9',[x,y,x-5*w,y-3*w,x+w,y+5*w],s(hit,0,14)*(1-s(p,0,11)))
   }
  }
  if(p>=-4){
   const e=ease(lin(p,-4,3)),life=1-s(p,4,17)
   glow(352,239,445,145*life,'#8defff',life)
   for(let i=0;i<48;i++){
    const yy=206+99*(rand(i)-.29),w=11+44*rand(i+62)
    const xx=-62+e*(651+123*rand(i+44))
    poly(i%3?'#c4fdff':'#46c4f2',[xx,yy,xx-250,yy-w,-147,yy-w*.2,-147,yy+w*.56],life)
   }
   impact(p,574,228,2,'#67e5ff',34)
   for(let i=0;i<13;i++)glow(132+42*i+(p+3)*7,219+124*sin(i*1.4),114,98,'#d6faff',.78*s(p,-2,11)*(1-s(p,12,51)))
  }
  g.restore();veil('#e6fdff',.91*(1-s(Math.abs(p),0,10)))
  if(p>1)shards(t,518,232,1.65)
 }
 return function shot(t){
  if(t<pair)intro(t)
  else if(t<wind)twin(t)
  else if(t<bag)rodya(t)
  else if(t<spin)bash(t)
  else if(t<charge)ice(t)
  else finish(t)
  shade()
  for(const [start,end,who,text] of cut.lines){
   if(t>=start&&t<end)subtitle(g,text,who==='罗佳'?'#b4eaff':'#ffbefe',who==='罗佳'?'#5e8cff':'#e916e8')
  }
 }
}
