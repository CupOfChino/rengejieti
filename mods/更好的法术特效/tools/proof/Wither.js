// 生机抽离。叶脉、干缩的经络和脱体的细丝都沿弯曲的中肋生长。
// 直接按时间取样。三拍顿点只推进痉挛与断丝，风、枯叶和背景停住。
function Wither(P,layer) {
  const {f,b,S,E,W,R,pos,poly,line,glow,brush,shade}=P;
  const {sin,cos,PI,min,max,abs,floor}=Math;
  const phase=b===0?P.phase:0, tick=b===0?phase:b;
  const ink='#080907', umber='#271b13', bark='#51412c', moss='#394738', vein='#626853';
  const silk='#c1d0c0', white='#edf5ed', rows=P.contour;
  const rot=W(f,102,271,26,66), taut=S((f-129)/38);
  const choke=b===0?[1.14,1.48,1.26][phase]:b<0?.27*rot+.55*taut:1.32-.49*E((b-3)/28);
  const cramp=W(f,125,167,5,5)*(.08+.13*sin(f*.92)+.055*cos(f*1.61));
  const shrink=(choke+cramp)*(1-S((b-39)/66));
  const snap=b===0?[1,.91,.84][phase]:b<0?0:.79*(1-S((b-3)/23));
  const dx=b===0?[1.9,-2.2,.4][phase]:0,dy=b===0?[-2.1,1.2,-.85][phase]:0;
  const body=(x,y)=>[x+(880-x)*.09*shrink+dx,y+(557-y)*.035*shrink+dy];
  const sample=(fn,n=19,from=0,to=1)=>Array.from({length:n+1},(_,i)=>fn(from+(to-from)*i/n));
  function cubic(A,B,C,D,t) {
    const s=1-t,a=s*s*s,d=t*t*t,m=3*s*s*t,n=3*t*t*s;
    return [a*A[0]+m*B[0]+n*C[0]+d*D[0],a*A[1]+m*B[1]+n*C[1]+d*D[1]];
  }

  if(layer<0) {
    if(f<94 || f>=255) return;
    // 阴影渗过地砖，最外沿几段极薄的湿痕在收紧时枯断。
    const bloom=W(f,94,231,14,55),rx=46+151*E((f-94)/32)-87*taut;
    glow(881,545,rx*1.38,43,ink,bloom,0,false);
    glow(864,427,277,323,'#0d1410',.89*rot,.26,false);
    for(let j=0;j<4;j++) {
      const a=1.6*j-.51*taut+.34*E((f-94)/31);
      const edge=sample(t=>{
        const angle=a+t*(1.94+.19*R(j));
        const w=rx*(1+.047*sin(11*angle+f*.033)+.029*cos(17*angle-.036*f));
        return [882+cos(angle)*w,546+sin(angle)*w*.13];
      },22);
      poly([...edge,[880,546]],ink,.78*bloom);
      brush(edge,3.22+j,ink,bloom,j+131,.82);
      line(edge.slice(5,10),.72,moss,bloom);
    }
    return;
  }

  // 残叶两侧颜色、曲率各自变化，沿筋脉翻卷。顶端比叶根迟半拍垂下。
  function leaf(X,Y,length,angle,fold,curl,alpha,seed,live=0,falling=false) {
    if(alpha<.003||length<1)return;
    const x=cos(angle)*length,y=sin(angle)*length;
    const evalPt=(q,side=0)=>{
      const w=sin(q*PI)*(.17+.035*R(seed))*(falling?.29+.84*abs(fold):.12+.88*abs(fold));
      const u=q-.35*curl*q*q*q;
      const v=curl*(.51*q*q-.19*q)+.04*sin(6*q)*fold+side*w;
      return [X+x*u-y*v,Y+y*u+x*v];
    };
    const mid=sample(q=>evalPt(q),12);
    for(const side of [-1,1]) {
      const rim=sample(q=>evalPt(q,side*(1-.18*R(floor(q*12)+seed+side))),12);
      const lit=side*fold>0, color=live>.32?(lit?moss:'#1d281c'):(lit?bark:umber);
      poly([...mid,...rim.reverse()],falling&&lit?'#685338':color,alpha);
      // 翻卷时只有靠窗一面接到一小截暗黄侧光，另一侧保留黑边。
      if(falling){
        line(rim,1.81,ink,.88*alpha);
        if(lit) {
          const light=(.62+.29*abs(fold))*alpha;
          line(rim,1.42,'#9c9064',light);
          brush(rim.slice(2,10),1.61,'#b1a479',light*.77,seed,.28);
        }
      } else if(lit)line(rim,length>44?1:.69,vein,.68*alpha);
      if(length>12 && abs(fold)>.3) {
        for(let i=1;i<=(length>44?6:3);i++) {
          const q=i*(length>44?.11:.21);
          line([evalPt(q),evalPt(q+.11,side*.43),evalPt(q+.19,side)],length>44?.91:.59,
            vein,(lit?.92:.54)*alpha);
        }
      }
    }
    line(mid,falling?1.16:length>44?1.8:.91,falling?'#91805b':live>.36?'#83917a':vein,alpha*.96);
  }

  // 施法者指尖一枝生、两叶枯。末端的丝先抽走，枯萎从叶尖向掌心倒灌。
  if(f>0 && f<129) {
    const v=W(f,0,112,19,15),unfold=E(f/65),curl=S((f-51)/48);
    const stem=t=>cubic([410,376],[424,349],[424+curl*27,326+curl*34],[452,311+curl*59],t*unfold);
    const tip=stem(1),bud=stem(.54);
    glow(445,322,83,107,ink,.75*v,.3,false);
    brush(sample(stem),3.4,moss,v,19,.27);
    line(sample(stem),.9,vein,v);
    leaf(...tip,78*unfold,-1.02+curl*1.63,.92-.76*curl,.13+curl*.87,v,37,1-curl);
    leaf(...bud,49*E((f-12)/48),-2.01-curl*1.67,-.93+.51*curl,-.05-.94*curl,v,12,1-curl);
    const pull=S((f-41)/50);
    const root=[tip[0]+(1-curl)*31,tip[1]-(1-curl)*52];
    const string=sample(t=>cubic(root,[455,226],[504,224],[500+37*pull,187],t),
      21,E((f-84)/21),E((f-39)/65));
    line(string,1.07,silk,W(f,39,106,14,15));
    for(let i=0;i<4;i++){
      const q=pos((f-63-i*8)/40);
      leaf(459+16*i+18*sin(5*q),288+23*i+76*q,9+R(i)*8,.48+q*2.2,
        cos(q*6+i),.71,sin(PI*q)*.92,i+28);
    }
  }
  const hush=W(f,135,231,32,54);
  shade(.13*rot+.16*hush+.54*snap,ink);
  // 暗灰绿侧光只落在背后，把已经干枯的剪影从背景里剥开。
  glow(898,393,143,235,'#566657',.32*rot+.27*snap,.19);

  // 少量残叶依次从实际肩缘、衣袖、下摆卷起。不使用固定喷射中心。
  const fallen=[];
  if(b>=3 && rows.length) {
    const births=[4,8,13,20,26,33,42,49];
    for(let i=0;i<births.length;i++){
      const age=b-births[i];
      if(age<0)continue;
      const k=311+57*i,side=i===0||i===3||i===6?-1:1;
      const row=rows[floor(rows.length*(.06+.68*R(k)))],y=row[2],x=row[side>0?1:0];
      const size=19+31*R(k+1),life=39+floor(33*R(k+2));
      const t=pos(age/life),a=W(age,-1,life,5,18);
      fallen.push({x,y,side,k,t,a,size,cut:W(age,-1,54,7,27)});
    }
  }

  P.target(g=>{
    if(!rot)return;
    g.save();
    g.globalCompositeOperation='source-atop';
    const wash=(color,a)=>{
      g.globalAlpha=pos(a);g.fillStyle=color;g.fillRect(741,286,280,294);
    };
    // 萎暗从下摆推进到脸。保留原色暗部和衣褶，不做灰阶、亮灰罩染或干裂多边形。
    const front=563-317*S((f-100)/34);
    const stain=g.createLinearGradient(854,front-29,871,front+77);
    stain.addColorStop(0,'#11170e00');stain.addColorStop(.45,'#34402c');stain.addColorStop(1,'#251a0f');
    wash(stain,.65*rot);
    wash('#1b2519',(.16+.25*taut)*rot);
    g.globalAlpha=1;
    if(f>119 && b<50) {
      // 暗脉生长时曲折、打卷，失水后向胸骨内收。细枝沿母脉切向向上回钩。
      const roots=[
        [871,416,835,475,937,463,941,561],[866,410,881,481,832,455,822,541],
        [867,413,824,430,842,380,759,353],[873,410,899,387,860,360,961,359],
        [864,414,883,385,819,382,847,311],[877,421,920,395,915,472,987,481]
      ];
      for(let i=0;i<roots.length;i++){
        const [x,y,u,v,m,n,r,s]=roots[i],k=i*173;
        const q=E((f-120-4*i)/27),a=W(f,120+4*i,215,9,35);
        if(q<.015||a<.003) continue;
        const trunk=t=>{
          const a=t*(1-.17*taut-.17*cramp);
          const [X,Y]=cubic([x,y],[u,v],[m,n],[r,s],a);
          return [X+4*sin(t*14+i+f*.053),Y+5*cos(t*9+i+f*.042)];
        };
        const stem=sample(trunk,32,0,q);
        line(stem.map(([x,y])=>[x+1.9,y+.68]),2.22,moss,.76*a);
        brush(stem,4.47,'#020300',a,k,.33);
        line(stem,.96,ink,a);
        for(let j=0;j<5;j++){
          const at=j*.138+.16,h=pos((q-at)*4.2);
          if(!h)continue;
          const [X,Y]=trunk(at),dir=j%2?-1:1,len=18+21*R(k+j),tw=taut*2.06;
          const hook=sample(t=>[X+dir*len*(sin(2.17*t+tw*t)*.79+t*.36),Y-len*t*(.89+.16*tw)+5*sin(t*5)],13,0,h);
          line(hook,1.65,'#020300',.95*a);
          const [rx,ry]=hook[7];
          const twig=sample(t=>[rx-dir*len*t*.61,ry+5*sin(4*t)-len*t*.41],9,0,h);
          brush(twig,1.71,ink,a*.87,k+j,.4);
        }
      }
    }
    wash('#050805',.88*snap+.23*hush);
    g.restore();
    g.save();
    g.globalCompositeOperation='destination-out';
    for(const {x,y,size,side,cut} of fallen) {
      if(!cut) continue;
      const d=size*.35*side*cut;
      poly(sample(t=>[x-d*sin(t*PI)+side*2,y+size*(t-.5)*.63],10),ink,.91*cut);
    }
    g.restore();
  },0,shrink,dx,dy);

  // 各束先各自动摇，再绷成一根向上拽紧的线。断点的上下两端分别弹回，不做整束淡出。
  if(f>116 && b<26) {
    const pull=S((f-126)/41),breakage=E(tick/11);
    const stems=[[872,416,-41],[838,374,32],[904,439,43],[859,484,-23],[903,386,17]];
    for(let i=0;i<stems.length;i++) {
      const [x,y,bend]=stems[i],k=i*53,delay=117+i*5;
      const height=E((f-delay)/(49-i*5)),a=W(f,delay,183+i,11,14);
      if(!a)continue;
      const root=body(x,y);
      const elbow=[root[0]+(912-root[0])*height+sin(f*.17+i)*8*(1-pull)+bend*.39,
        root[1]-(root[1]-277)*height];
      const breakX=elbow[0]+(b>=0?13-phase*3:0);
      const node=[breakX,elbow[1]-tick*.13*(b>=0?1:0)];
      const slack=(1-pull)*21;
      const lower=t=>{
        const [X,Y]=cubic(root,[root[0]+bend*.78,root[1]-42*height],
          [elbow[0]-bend*(.61+.32*pull),elbow[1]+41*height],node,t);
        return [X+(slack+3)*sin(t*PI)*sin(9*t+f*.14+i)+breakage*sin(t*9+i)*23*t,Y];
      };
      const upper=t=>cubic(node,[elbow[0]-27,elbow[1]-31],[949+22*sin(.07*f+i),196],
          [950+13*i+14*sin(f*.081+i),193-58*pull-18*R(k)],t);
      const low=sample(lower,28,0,1-breakage),high=sample(upper,23,breakage,E((f-delay-8)/37));
      const bloom=i===0?1:.71;
      const v=a*bloom*(1-.62*breakage);
      // 三条枯绿暗股起初互相盘绕，拉到最紧处挤在锐白的主丝两侧。
      if(i===0 && tick<10)for(let s=0;s<3;s++) {
        const twine=(p,q)=>{
          const w=(11+21*(1-pull))*sin(PI*q);
          const a=q*11+2.09*s+f*.095;
          return [p[0]+w*cos(a),p[1]+.41*w*sin(a)];
        };
        const coil=low.map((p,j)=>twine(p,j/(low.length-1)));
        const tail=high.map((p,j)=>twine(p,j/(high.length-1)));
        for(const path of [coil,tail]) {
          brush(path,5.7,moss,v*.67,17+s,.69);
          line(path,1.22,'#91a680',v*.86);
        }
      }
      const joint=(pts,op)=>{
        line(pts,i===0?7:4,silk,.13*op,true);
        line(pts,i===0?2.1:1.15,white,op);
        brush(pts,i===0?3.6:1.21,silk,.65*op,71+k,.21);
      };
      if(tick<11) joint(low,v);
      if(f>delay+8 && tick<11) joint(high,v*S((f-delay-8)/9));
      if(tick<9) {
        const q=pos((f-delay+2)/46);
        const tip=lower(min(q,1-breakage));
        glow(...tip,6,19,silk,v*.61,.13);
      }
      if(b>=0 && tick<14) {
        const t=E(tick/14),u=1-S(tick/14);
        const a=[node[0]+17*t*bend/22,node[1]-20*t];
        const c=[node[0]-9+4*i+31*t,node[1]-41*t-8];
        brush([a,[node[0]-5+18*t,node[1]-12*t],c],2.3,white,u*.87,k,.31);
      }
    }
    if(tick>=0 && tick<9) {
      const x=917-phase*3,y=276+phase,v=1-S(tick/9);
      glow(x,y,81,22,'#9dcba3',.78*v,-.19);
      for(let j=0;j<2;j++) {
        const a=-.18+j*1.54, r=(j?33:65)*(1-.079*tick);
        const px=cos(a)*r,py=sin(a)*r;
        poly([[x-px,y-py],[x+sin(a)*2,y-cos(a)*2],[x+px,y+py],[x-sin(a)*2,y+cos(a)*2]],white,v,true);
      }
    }
  }

  // 随断丝落下的暗气先压弯，再沿地板平铺，残叶从薄雾前经过。
  if(tick>=0 && tick<112) {
    const q=pos(tick/19),v=W(tick,-1,36,3,17);
    const lip=sample(u=>[915+(u-.5)*(89+244*q)-34*q,
      285+251*q*q-(u-.5)**2*121*q+7*sin(u*12+q*6)],32);
    brush(lip,18,ink,.82*v,216,.59);
    brush(lip,4,moss,.67*v,217,.86);
    const settle=W(tick,14,112,16,49);
    if(settle)P.vapor(886+tick*.25,535,334,66,tick/63,46,.31*settle,.02,true);
  }

  // 叶片先在侧缘翻出，再由一阵阵衰减的侧风打着旋落回地面。
  for(const {x,y,k,t,a,size,side} of fallen) {
    if(!a)continue;
    const wave=sin(t*PI),flutter=t*PI*(2.2+R(k+3)),[u,v]=body(x,y);
    const X=u+side*(62+42*R(k+6))*E(1.32*t)+24*sin(2*flutter)*wave+39*t;
    const Y=v+(549-v)*(.44*t+.56*t*t)-14*wave*sin(flutter+.52);
    const spin=sin(flutter)*1.14;
    leaf(X,Y,size*(.91+.14*wave),1.23+spin*side,cos(flutter*1.49+k),.55+.46*sin(t*5+k),a,k,0,true);
    for(let i=0;i<3;i++){
      const p=pos((t-.09*i)*1.21),q=sin(p*PI);
      const cx=X+q*(R(k+i+5)-.48)*51,cy=Y+q*(R(k+i+11)-.54)*37;
      const r=1.1+R(k+i+16)*1.9;
      poly([[cx-r,cy],[cx-.35*r,cy+r*.52],[cx+.38*r,cy+.31*r],[cx+r,cy-r*.41]],
        i===1?vein:ink,q*a);
    }
  }
}
