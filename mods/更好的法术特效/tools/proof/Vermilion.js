// 赤印术。三笔共用同一套笔锋与笔压，回合伤害重绘一次小印，不重复长吟唱。
function Vermilion(P,layer) {
  const {f,b,R,S,E,pos,W,shade,glow,line,beam,poly,brush}=P;
  const {PI,sin,cos,min,max,hypot,floor}=Math;
  const tick=P.id===120, phase=b===0?P.phase:0,clock=f+phase;
  const hit=tick?10:108, age=clock-hit;
  const X=tick?964:571, Y=tick?224:319, scale=tick?.54:1;
  const soot='#19080b', russet='#591019',red='#c21816',blood='#8b0c11',lit='#fa3815',hot='#ff7c30',white='#ffe1a3';
  const stop=b===0?(tick?[1,.78]:[1,.91,.73])[phase]:b<0?0:.59*(1-S(age/(tick?7:13)));
  const stamp=tick?W(clock,-1,7,2,1):W(clock,50,181,24,43);
  const point=(x,y)=>[X+x*scale,Y+y*scale];
  const sparkAt=point(-102,-55);

  if(layer<0) {
    const v=tick?W(f,-1,35,2,20):W(f,0,184,38,44);
    shade(.19*v+.34*stop,'#100609');
    glow(X,Y,319*scale,294*scale,'#0c060b',v*.94,.18,false);
    if(!tick) {
      // 手前的暗幕从两道斜向墨边压入，施法者背后仍留出教堂的冷光。
      const g=P.g;
      g.save();
      const mask=g.createLinearGradient(338,241,814,382);
      mask.addColorStop(0,'#08030a00');mask.addColorStop(.51,'#100508de');mask.addColorStop(1,'#10060900');
      g.fillStyle=mask;g.globalAlpha=.86*v;g.fillRect(220,0,768,720);
      g.restore();
      glow(551,545,194,22,red,.57*stamp,.013);
    }
    glow(X,Y,193*scale,225*scale,blood,stamp*.68,-.29);
    for(const x of [850,1080]) glow(x,421,128,148,red,stop*.71,-.4);
    return;
  }

  // 三道偏心裂口。主笔倒挑破顶，残翼折向内侧，尾锋斜穿交界。
  // 每一折都另起切向。控制点末值为落笔压力。
  const paths=[
    [[-102,-55,2],[-85,-46,-74,-42,-69,-21,18],
      [-54,-49,-13,-82,25,-141,24],[15,-101,7,-83,2,-60,34],
      [24,-48,67,-37,112,-35,22],[88,-17,61,1,47,21,13],
      [52,-2,59,-11,61,-21,0]],
    [[-130,33,1],[-110,12,-66,-6,-25,-24,16],[-37,-3,-55,26,-67,45,11],
      [-40,34,-16,25,36,11,22],[51,48,73,65,99,87,1]],
    [[98,-107,1],[72,-76,52,-39,32,-8,16],[19,8,-2,13,-24,22,14],
      [5,23,31,42,42,50,20],[27,51,12,57,-10,68,12],
      [-23,83,-33,95,-44,113,1]]
  ];
  const beats=tick?[[-1,2],[1,4],[3,6]]:[[62,78],[77,93],[92,108]];
  const spines=[];
  function cubic(a,b,c,d,t) {
    const u=1-t;
    return a*u*u*u+3*b*u*u*t+3*c*u*t*t+d*t*t*t;
  }
  // 纤维遵从笔锋的局部法线，开叉始终留在同一纸面位置，不按帧洗牌。
  function scar(j) {
    const path=paths[j],[begin,end]=beats[j];
    // 回合伤害只在 0–6 帧显印。斜切起锋时，头顶不再显示笔腹或余痕。
    if(clock<=begin || (tick && clock>=7)) return;
    const q=pos((clock-begin)/(end-begin));
    const progress=q*(1.31-.31*q)+.032*sin(4*PI*q);
    const sweep=tick?0:S((age-19-j*3)/47);
    const drag=tick?1:1-S((age-25-j*4)/47)*.85;
    const live=tick?1:W(clock,begin-.7,hit+68+j*4,2,37);
    if(live<.002) return;
    const segments=path.length-1,res=16*segments;
    function knot(u) {
      const s=pos(u)*segments,k=min(floor(s),segments-1),t=s-k,a=path[k],c=path[k+1];
      const px=cubic(a[k?4:0],c[0],c[2],c[4],t),py=cubic(a[k?5:1],c[1],c[3],c[5],t);
      const pw=a[k?6:2]+(c[6]-a[k?6:2])*S(t);
      return [...point(px,py),pw*scale];
    }
    const middle=[],l=[],r=[],grit=[],fibres=Array.from({length:6},()=>[]);
    const head=min(1,progress);
    const from=.7*sweep, to=head-.3*sweep;
    if(from>=to) return;
    const count=max(2,Math.ceil((to-from)*res));
    for(let i=0;i<=count;i++) {
      const u=i===0?from:i===count?to:min(to,(floor(from*res)+i)/res);
      const [x,y,pressure]=knot(u);
      const a=knot(u-.004),d=knot(u+.004),ds=max(.001,hypot(d[0]-a[0],d[1]-a[1]));
      const nx=(a[1]-d[1])/ds,ny=(d[0]-a[0])/ds;
      const seed=j*980+floor(u*res+.001);
      const w=pressure*drag*S((to-u)*24)*(.45+.16*R(seed));
      const tip=(p)=>[x+nx*w*p,y+ny*w*p];
      middle.push([x,y]);l.push(tip(.58+.75*R(3*seed)));r.push(tip(-.61-.58*R(2*seed)));
      grit.push(tip(-1.41-.32*R(seed+48)));
      for(let m=0;m<fibres.length;m++)fibres[m].push(tip((m-2.5)*.42+.24*sin(14*u+3*m)+.15*R(seed+m)));
    }
    // 干笔腹与笔边反差。朱砂外层较暗，白炽反光只过正在走的笔尖。
    const width=scale*[17.5,7.8,9.6][j];
    brush(middle,width*2.33,soot,live*.85,j+33,.54);
    line(middle,width*3.2,red,live*(.091+.12*stop),true);
    poly(l.concat(r.slice().reverse()),j===0?red:blood,live);
    brush(middle,width*1.21,red,live,j*81,.83);
    line(l,1.45,lit,live*.73,true);
    line(grit,.89,red,live*.81);
    line(r,1.15,soot,live);
    for(let m=0;m<6;m++){
      const fiber=fibres[m],first=floor(count*(.03+.09*R(m+5*j)));
      const last=max(first+2,count-floor(count*.16*R(m*13+j)));
      const a=live*(m===4?.86:.65);
      line(fiber.slice(first,last),m%2?.99:1.49,m%2?lit:soot,a,m%2===1);
      if(!tick && m%2===0) line(fiber.slice(floor(count*.51),floor(count*.79)),.64,hot,a*.82,true);
    }
    // 跨过方肩后，笔毫沿纸纹劈开。两处缺损与笔画一起长出，留一根游丝跨过缺口。
    const fractures=[[.226,.452,.71],[.46,.821],[.258,.74]][j];
    for(const q0 of fractures) {
      if(q0<=from || q0>=to) continue;
      const fade=live*S((to-q0)*44)*S((q0-from)*39);
      const [x,y,h]=knot(q0),[xx,yy]=knot(q0+.005),dist=max(.001,hypot(xx-x,yy-y));
      const vx=(xx-x)/dist,vy=(yy-y)/dist;
      const pt=(u,v)=>[x+h*drag*(vx*u-vy*v),y+h*drag*(vy*u+vx*v)];
      const deep=q0===.452 || q0===.46;
      const side=deep?-.85:-.38;
      poly([pt(-.52,.76),pt(-.21,.15),pt(-.23,.018),pt(.07,side),
        pt(.28,side),pt(.013,-.06),pt(.12,-.14),pt(-.16,.72)],soot,fade);
      line([pt(-.56,.68),pt(-.23,.08),pt(-.27,.036)],.91,lit,fade*.89,true);
      line([pt(-.36,-.28),pt(.26,-.35)],.83,red,fade*.89,true);
    }
    // 在重按的长横、右竖和收锋里留出不规则的长飞白，避免呈现均匀发光的描边。
    const gaps=j===0?[[.17,.411,1],[.515,.77,4],[.62,.824,2]]:j===1?[[.25,.685,3]]:[[.49,.647,2],[.7,.94,1]];
    for(const [a,b,m] of gaps) {
      const part=fibres[m].slice(max(0,Math.ceil((a-from)*res)),max(0,Math.ceil((b-from)*res)));
      if(part.length>1) brush(part,scale*(j===0?5.7:3.51),soot,live*.94,m*141,.62);
    }
    if(stop>.001) beam(middle,tick?1:1.57,lit,live*stop*.72,7);
    const tip=middle[middle.length-1];
    const impact=W(clock,begin-.5,end+(tick?2:5),tick?1:2,tick?2:5);
    beam(middle.slice(-7),tick?1.41:2.71,hot,impact,14);
    glow(...tip,25*scale,35*scale,lit,impact,.41);
    if(!tick) {
      // 飞白偏出笔肚，甩墨按落笔时的切线方向飞出。
      for(let k=0;k<7;k++) {
        const u=.14+.72*R(61*j+7*k),h=pos((clock-begin-u*(end-begin))/(8+9*R(k+19)));
        if(h<=0||h>=1) continue;
        const a=knot(u),d=knot(u+.014),angle=Math.atan2(d[1]-a[1],d[0]-a[0])+(R(k*19+j)-.5)*1.41;
        const vx=cos(angle),vy=sin(angle),w=29+45*R(k*21);
        const x=a[0]+vx*w*E(h),y=a[1]+vy*w*E(h)+16*h*h;
        const l=10*(1-h);
        poly([[x,y],[x-vx*l-vy,y-vy*l+vx],[x-vx*l*1.8,y-vy*l*1.8]],k%3?lit:hot,sin(PI*h),true);
      }
    }
    spines.push({knot,from,to,live});
  }

  if(!tick && f<76) {
    const v=W(f,0,73,14,9),p=S((f-4)/26),press=S((f-33)/28);
    const travel=t=>{
      const q=E(t);
      return [410+(sparkAt[0]-410)*q+17*sin(q*PI),376+(sparkAt[1]-376)*q-5*sin(PI*q)];
    };
    const [x,y]=travel(p);
    const trail=Array.from({length:19},(_,i)=>travel(p*i/18));
    brush(trail,6.3,soot,W(f,0,55,12,25),17,.48);
    brush(trail,2.77,red,W(f,0,51,12,22),49,.73);
    // 火种先升空定住。压缩时向内卷动的赤屑越来越短，最后一下才露出白芯。
    for(let i=0;i<5;i++) {
      const h=pos((f-8-6*i)/30);
      const a=i*2.67+.68*h,rx=cos(a),ry=sin(a);
      const d=(1-h)*(38+28*R(i+23)),l=(1-h)*6;
      const X=x+rx*d,Y=y+ry*d;
      poly([[X,Y],[X+rx*l-ry,Y+ry*l+rx],[X+rx*l*2,Y+ry*l*2]],lit,sin(PI*h)*v,true);
    }
    const pulse=1-.61*press+.05*sin(f*.37);
    glow(x,y,39*pulse,37*pulse,red,v*.94);
    glow(x,y,13,11,lit,v*.97);
    const blade=1.6+press*3;
    poly([[x-blade,y+2],[x-1,y-8*pulse],[x+blade,y-2],[x,y+6]],hot,v,true);
    beam([[x-2,y+4],[x+1,y-4]],1.57,white,v,5);
    if(f>=55)beam([[x-23,y+17],[x+14,y-11]],1,hot,W(f,55,69,7,5),6);
  }

  for(let j=0;j<3;j++) scar(j);
  if(!tick && age>=0) {
    // 细火舌从未消退的墨边逆向抽身，印面从两端蚀空，留下极细余灰。
    for(let i=0;i<13;i++) {
      const spine=spines[i%3];
      if(!spine)continue;
      const u=.12+.76*R(201+i),t=pos((age-3-2*i)/(28+22*R(i+4)));
      if(t<=0||t>=1||u<spine.from||u>spine.to)continue;
      const [x,y]=spine.knot(u),a=sin(t*PI)*spine.live;
      const tongue=Array.from({length:10},(_,j)=>{
        const q=j/9;
        return [x+q*(14*t+8*sin(t*6+i+q*4)),y-q*(24+17*R(i+91))*a-16*t*t];
      });
      brush(tongue,4.8*a,lit,a,317+i,.5);
      line(tongue.slice(1,6),.94,hot,a*.76,true);
    }
  }

  // 正印由最后一笔落锋处扫过整列；续印在敌阵上方闪过，随即沿一条斜线劈下。
  const begin=tick?7:104,tail=tick?42:149;
  if(clock>=begin && clock<tail){
    const A=tick?[627,517]:point(-44,113),B=tick?[1284,313]:[1277,401];
    const front=pos((clock-begin+1)/(hit-begin+1));
    const limit=tick?front:front*front;
    const fall=S((age-1)/(tick?14:18)),w=1-fall;
    const a=W(clock,begin-.5,tail,1.5,tick?28:27);
    const delta=tick?-.31:-.04,bend=(tick?51:-34)+phase*3;
    const at=(q,h=0)=>[A[0]+(B[0]-A[0])*q,A[1]+(B[1]-A[1])*q+sin(PI*q)*bend+h];
    const top=at(limit,-.5);
    // 斜向发力的双锋。刃腹前厚后薄，回收时先截短尾锋再熄灭刀尖。
    const curve=(lo,hi,offset)=>Array.from({length:43},(_,i)=>{
      const p=i/42,q=limit*(lo+(hi-lo)*p);
      return at(q,offset*sin(p*PI)*(1+.43*p));
    });
    const streak=curve(.59*fall,1,0);
    brush(streak,32*w,soot,a,49,.4);
    brush(streak,(tick?22:18)*w,red,a,64,.67);
    brush(curve(.17+.48*fall,1,-3*w),9*w,lit,a,67,.51);
    brush(curve(.24+.45*fall,1,-4*w),4.1*w,white,a,83,.32);
    for(let i=0;i<8;i++){
      const h=(i%2?-1:1)*(5+16*R(18+i))*(1+.51*fall);
      const p=curve(.13+.36*R(i),.81+.19*R(i+84),h);
      brush(p,1+2.21*R(i+75),i%3?lit:hot,a*w,62+i,.84);
    }
    glow(...top,54,12,lit,w*.91,delta);
    for(let j=0;j<2;j++) {
      const x=j===0?850:1080,q=(x-A[0])/(B[0]-A[0]);
      const sweep=S((limit-q+.14)/.23),r=W(age,-1,tail-hit-1-j*2,2,tick?19:25);
      if(sweep<=.002) continue;
      const [X,Y]=at(q);
      glow(X,Y,116,18+13*stop,lit,.77*stop,delta);
      glow(X,Y,24,54,red,.46*sweep*r,.31);
      const reach=(tick?.14:.17)*(.94+.15*phase);
      brush(curve(q-reach,q+reach,-2),2.1,hot,sweep*stop,42+j,.45);
      for(let i=0;i<(tick?5:9);i++) {
        const k=89*j+31*i,h=pos((age-2*R(k))/(16+R(k+8)*23));
        if(h<=0||h>=1)continue;
        const h0=E(h),vx=45+76*R(k+2),vy=(R(k+3)-.54)*134;
        const p=X+vx*h0-12,z=Y+vy*h0+31*h*h;
        const d=11*(1-h),u=d*vy/vx;
        poly([[p,z],[p-d,z-u-1.7],[p-1.7*d,z-1.7*u]],i%3===0?hot:lit,sin(PI*h)*r,true);
      }
    }
  }
}
