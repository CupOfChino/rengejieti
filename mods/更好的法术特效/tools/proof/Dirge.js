// 心智与诅咒。所有螺旋、绷紧的弦、折回的回声都可逐帧独立采样。
function Dirge(P,layer) {
  const {id,f,b,phase,g,S,E,W,R,pos,line,beam,glow,brush,poly,shade,vapor}=P;
  const {min,max,sin,cos,PI,exp,abs,hypot}=Math;
  const t=f+phase,d=b+phase,hit=W(d,-2,11,2,9),back=layer<0;
  const ink='#08060e',blood='#700923',red='#f8254b',rose='#ffa7ac',iris='#a680fb',ice='#efe6ff';
  const jitter=b===0?[3,-3,1][phase]:0;
  const crowd=[[850,436],[1080,429]];
  const path=(fn,n=36,a=0,z=1)=>Array.from({length:n+1},(_,i)=>fn(a+(z-a)*i/n));
  const mix=(x,y,q)=>x+(y-x)*q;
  const hump=x=>sin(PI*pos(x));
  function silk(pts,width,color,a,core) {
    if(a<.003)return;
    brush(pts,width*2.2,ink,a*.9,517,.28);
    brush(pts,width,color,a,202,.19);
    if(core)beam(pts.slice(2,-2),min(1.18,width*.4),core,.89*a,width*2.7);
  }
  function dark(X,Y,w,h,v) {
    glow(X,Y,w,h,ink,v,.06,false);
  }
  function cut(X,Y,angle,len,w,col,a) {
    const dx=cos(angle),dy=sin(angle);
    poly([[X-dx*len*.48,Y-dy*len*.48],[X-dy*w,Y+dx*w],
      [X+dx*len,Y+dy*len],[X+dy*w*.42,Y-dx*w*.42]],col,a);
  }
  switch(id) {
  case 22: {
    // 痛苦之歌。三次低吟把五根弦压细。声带从口前横向撕开，一上一下震成荆棘。
    const v=W(t,0,184,24,50),sing=pos((t-73)/41),lift=E(t/64);
    const high=W(d,-31,24,28,22),wave=1-S((d-3)/23);
    const left=346+606*S((d-3)/22),right=348+239*lift+704*sing*sing;
    const hum=(.6+.4*cos(.247*t))*lift;
    const strum=(x,j)=>{
      const q=pos((x-348)/247),beat=sin(x*.023-t*.18+j*.27);
      const bass=(21*hum+13*high)*beat*sin(q*PI+j*.25);
      const squeal=sin(.081*x-t*1.37+j*.46)*sin(.034*x+t*.16)*high*(11+abs(j)*6);
      return 342+48*q+19*sin(q*3.4)+j*(11-6*high)*q+bass+squeal+jitter*q*2.4;
    };
    if(back){
      shade(v*.24+hit*.33,ink);
      dark(492,373,274,162,v);
      for(const [x,y] of crowd) {
        dark(x,y,237,242,v*sing);
        glow(x,y-47,132,207,blood,.65*high,-.46);
      }
      // 低音像弓弦，下潜再擦回主旋律。
      for(let i=0;i<3;i++) {
        const a=pos((t-19*i)/54);
        const p=path(q=>[350+265*lift*q,strum(350+265*lift*q,i-1)+hump(q)*(116*a-55)]);
        silk(p,7-i,red,sin(PI*a)*.77,rose);
      }
      break;
    }
    if(wave>0 && right>left){
      for(let j=-2;j<=2;j++){
        const p=path(u=>{
          const x=mix(left,right,u);
          return [x,strum(x,j)+hump(u)*j*(1-lift)*45];
        },98);
        silk(p,j===0?6.8:2.5,j===0?red:'#b21237',wave*v,j===0?rose:red);
      }
      for(let i=0;i<32;i++) {
        const x=395+i*28+12*R(i);
        if(x<left||x>right)continue;
        const sign=i%2?-1:1,y=strum(x,sign*2);
        const rise=E((right-x)/61)*(.3+.7*high);
        const h=sign*(16+75*R(i+26))*rise;
        const spike=[[x-22,y],[x+8,y+4],[x+17,y+h*.35],[x+32,y+h],[x+9,y+h*.26],[x+6,y+17*sign],[x-1,y+5*sign]];
        poly(spike,ink,wave*v);
        brush(spike.slice(0,4),5.6,red,wave*v,33+i,.58);
        line(spike.slice(1,4),1.1,rose,wave*v*.83);
      }
      glow(right-12,strum(right,0),40,82,red,v*sing*wave,.39);
    }
    for(const [cx,cy] of crowd){
      const contact=W(t,cx>900?106:99,189,11,49);
      const x=cx-7+jitter*1.61,y=cy-39;
      for(let j=0;j<6;j++){
        const k=31*j+cx,sign=j%2?1:-1;
        const p=path(q=>[x+q*(j-2.55)*42+sin(q*11+j)*q*15,
          y+q*sign*(61+74*R(k))+sin(q*23+j)*12*q+jitter*q],9,0,contact);
        brush(p,10,ink,contact,k,.61);
        brush(p,4.8,red,contact,k,.65);
        if(j===1||j===4)beam(p,1.4,rose,hit,11);
      }
      glow(x,y,37,104,red,hit,.23);
    }
    // 断弦余振。碎刺沿刚才那五条线的切向飞开。
    for(let i=0;i<51;i++) {
      const q=pos((d-3-R(i)*9)/(22+42*R(i+177)));
      if(q<=0||q>=1) continue;
      const x=491+722*R(i+327),vx=R(i+71)*145-31,vy=(R(i+10)-.48)*308;
      const dx=x+vx*E(q),dy=384+18*sin(i)+vy*E(q)+q*q*111;
      const length=(8+31*R(i+90))*(1-q);
      cut(dx,dy,Math.atan2(vy+q*121,vx),length,1+R(i)*2,i%4===0?rose:red,W(q,0,1,.09,.52));
    }
    break;
  }
  case 8: {
    // 恐惧注入。心搏二次提前，暗角挤入，再由每个人身前向外劈开视网膜。
    const v=W(t,1,91,21,29),beat=W(t,11,29,7,11)+W(t,32,47,5,10);
    const clench=.51*beat+.73*W(d,-13,19,11,17);
    if(back){
      shade(v*.23,ink);
      for(const [x,y] of crowd)dark(x,y-21,217,271,v);
      break;
    }
    g.save();
    const pupil=g.createRadialGradient(824,401,89,824,401,963-445*clench);
    pupil.addColorStop(0,'#07010900');pupil.addColorStop(.41,'#09020a55');pupil.addColorStop(1,'#050108fc');
    g.fillStyle=pupil;g.globalAlpha=v;g.fillRect(0,0,1280,720);g.restore();
    if(b===0)shade([.39,.52,.24][phase],phase===1?ink:'#57041e');
    for(const [x,y] of crowd) {
      const X=x-14+jitter,Y=y-58+jitter;
      glow(X,Y,86,111,'#8e0340',beat*.45+hit*.87);
      const heart=path(q=>[X-128+256*q,Y+beat*(21*exp(-((q-.39)**2)*311)-58*exp(-((q-.48)**2)*354)+38*exp(-((q-.55)**2)*420))],46);
      silk(heart,3.6,blood,v*beat,red);
      for(let j=0;j<9;j++) {
        const k=x+j*17,angle=j*.698+R(k)*.28;
        const flare=E((d+13-R(k)*6)/10),drop=S((d-3-R(k+33)*6)/33);
        const run=(72+97*R(k+1))*flare;
        const p=path(q=>{
          const h=q*run,z=angle+.11*sin(28*q+j);
          return [X+h*cos(z)*(1-.83*drop)+drop*19*sin(q*8+d*.077+j),
            Y+h*sin(z)*(1-drop)+drop*(164*q+59)];
        },12);
        const a=v*flare*(1-drop);
        line(p,6,ink,a);
        line(p.slice(2),2.4,'#632479',a);
        line(p.slice(1,9),1.21,j%3===0?rose:'#c775fa',a*(.53+.47*hit),true);
        const [u,h]=p[5];
        cut(u,h,angle+.72,run*.41,3.8,ink,a);
      }
    }
    break;
  }
  case 10: {
    // 支配。银丝划过额前，太阳穴两侧出现反向转动的偏振细纹，最后向内锁合。
    const v=W(t,0,93,13,26),p=S(t/43),lock=S((d-3)/18);
    const X=849+jitter,Y=348;
    if(back){
      dark(850,342,237,197,v);
      glow(350,335,74,32,iris,v*(1-lock),-.13);
      break;
    }
    for(let i=0;i<3;i++) {
      const a=path(q=>[347+q*(X-347),334+14*q-hump(q)*(122-88*lock)+
        sin(q*11+t*.101+i*1.47)*hump(q)*(26-19*p)],65,S((d+5)/22),p);
      silk(a,i?1.45:3.57,iris,v*(1-lock),i?null:ice);
      if(!i)glow(...a[a.length-1],34,17,iris,v);
    }
    for(const side of [-1,1]) {
      const open=E((t-34)/22),rx=(117-101*lock)*open;
      for(let j=0;j<4;j++){
        const ring=q=>{
          const a=side*(q*PI*1.39+t*.064)+j*PI;
          const h=rx-j*.9;
          return [X+h*cos(a),Y+sin(a)*h*(.51-.062*j)+side*cos(a)*h*(.28-.28*lock)];
        };
        const pts=path(ring,48,0,open);
        line(pts,j<2?2:.85,j%2?ice:iris,v*open*.91,true);
        if(j===0)for(let k=0;k<12;k++) {
          const [x,y]=ring(k/12);
          line([[x,y],[X+(x-X)*1.09,Y+(y-Y)*1.09]],1.1,ice,v*open);
        }
      }
    }
    glow(X,Y,37,16,ice,hit,-.35);
    break;
  }
  case 11: {
    // 致盲。先看见睫线闭合，再看见切断视野的刃口；散成蒙眼薄纱时，友军侧掩影立起。
    const shut=S((t-31)/24),open=E((d-3)/24),v=W(t,0,95,21,21);
    if(back){dark(848,345,237,161,v);break;}
    for(const side of [-1,1]) {
      const q=E((t-(side===1?5:12))/36);
      const band=(u,w)=>{
        const r=side*(2*u-1);
        return [848+211*r+side*open*37,348+side*(83*(1-shut)*hump(u)+r*(16-13*open)+w*hump(u))
          +open*13*sin(u*12+t*.19+jitter)+jitter*.4];
      };
      const rim=path(u=>band(u,1),41,0,q);
      const lower=path(u=>band(u,34-21*open),41,0,q);
      poly([...rim,...lower.reverse()],'#020203',v*(1-.54*open));
      brush(rim,13-9*open,ink,v,58+side,.89);
      for(let j=0;j<4;j++) {
        const fly=path(u=>band(u,11*j+6*sin(u*11+j)),39,.13*j*q,q);
        line(fly,j?1.3:1.68,j===0?'#abaeb2':ink,v*(j?.78:.55));
      }
      if(hit)beam(rim.slice(5,36),1.02,'#bec6c7',.8*hit,4);
    }
    const shelter=W(d,2,39,6,22),q=E((d-2)/11);
    const guard=[[242,532],[328,507],[381,472],[426,459],[426+15*q,459-137*q]];
    brush(guard,26,ink,shelter,913,.58);
    beam(guard,1.88,'#ccd8de',shelter,12);
    const sweep=guard.map(([x,y],i)=>[x-13+10*sin(i+t*.19),y-26*q]);
    poly(guard.concat(sweep.reverse()),'#899da9',.22*shelter);
    break;
  }
  case 17: {
    // 傀儡。长短不同的轴杆在头顶交铰，四肢和后颈都挂在独立的丝上。
    const descend=E(t/27),pull=S((t-49)/7),release=S((d-3)/11),v=W(t,1,94,14,25);
    const X=877-21*pull+jitter,Y=58+201*descend-82*pull-52*release;
    const slope=.22-.56*pull+.16*release;
    const peg=(x,y)=>[X+x*cos(slope)-y*sin(slope),Y+x*sin(slope)+y*cos(slope)];
    if(back){
      dark(X,Y,214,154,v);glow(X,Y,159,60,'#5a277b',v,slope);
      break;
    }
    const rack=W(t,1,81,11,18);
    for(let i=0;i<2;i++) {
      const [ax,ay]=i?[45,53]:[139,-16];
      const axis=[peg(-ax*descend,-ay*descend),peg(0,0),peg(ax*descend,ay*descend)];
      brush(axis,11.4,ink,rack,43+i,.2);
      line(axis,3.9,'#ac814b',rack);
      line(axis.map(([x,y])=>[x,y-2]),1.18,'#f7d6a3',rack,true);
    }
    const ends=[[784,364,-127,15],[847,323,-43,-49],[868,382,18,46],[887,406,69,-8],[929,391,125,-15]];
    for(let j=0;j<ends.length;j++) {
      const [x,y,a,h]=ends[j],start=peg(a,h),end=[x,y-18*pull*(1-release)];
      const hang=E((t-19-j*3)/21),split=E((d-3-j*.87)/13);
      const strand=q=>[mix(start[0],end[0],q)+(12*(1-pull)+27*split)*hump(q)*sin(q*9+t*.24+j),
        mix(start[1],end[1],q)+14*(1-pull)*hump(q)];
      const op=v*hang*(1-split*.88);
      const top=path(strand,25,0,min(hang,1-.46*split));
      silk(top,2.17+hit,iris,op,ice);
      if(split>0 && split<1)silk(path(strand,13,.54+.46*split,1),1.93,iris,op,ice);
      glow(...strand(hang),18,24,iris,op);
      if(hit)glow(...end,18,11,ice,hit);
      for(let i=0;i<3;i++){
        const h=pos((d-3-i)/15);
        cut(end[0]+(i-1)*42*h,end[1]-h*56,-1.2,12*(1-h),1.2,ice,sin(h*PI));
      }
    }
    glow(X,Y,48,17,'#f1c887',hit,slope);
    break;
  }
  case 26: {
    // 哈斯塔之歌。错层黄绸绕向后景，低声部抵达外圈后折返，在胸前留下残缺三岔黄印。
    const swell=S(t/38),returning=S((t-39)/32),v=W(t,0,96,16,19);
    const radius=34+228*swell-204*returning;
    if(back)dark(330,411,256,233,v);
    for(let j=0;j<3;j++) {
      for(let side of [-1,1]) {
        if(back!==(side===-1))continue;
        const sound=(u,w)=>{
          const a=u*PI,dx=cos(a)*radius*(.89-.1*j);
          const tilt=sin(t*.076+j)*.29;
          return [325+dx,416+dx*tilt+side*sin(a)*(radius*(.24+.048*j)
            +28*sin(6*u+t*.13+j)+w*sin(a*2.5))+13*(j-1)];
        };
        const l=path(q=>sound(q,0),44),r=path(q=>sound(q,12),44);
        poly([...l,...r.reverse()],'#b59748',v*.16);
        line(l,1.89,j===0?'#e8ce85':'#b1974a',v*.93,true);
        brush(l.slice(6,35),3.3,'#f5e6a7',v*.44,j+48,.27);
      }
    }
    if(back)break;
    const linger=W(t,19,96,20,22);
    for(let i=0;i<3;i++) {
      const u=E((t-19-4*i)/22),a=i*PI*2/3+1.18-.71*returning+.08*jitter;
      const p=path(q=>{
        const h=q*(79-45*returning),turn=a+q*q*1.63;
        return [324+h*cos(turn),406+h*sin(turn)];
      },34,.084,u);
      if(u>.1)silk(p,5.1-1.2*returning,'#bc912e',linger,'#ffeaa7');
    }
    glow(325,406,51,63,'#ebd187',hit*.79,-.5);
    break;
  }
  case 30: case 130: {
    // 正面在右耳留一缕浅紫吐息；反面勒紧，细黑游丝倒刺回耳根。
    const hostile=id===130,v=W(t,0,95,14,25),reach=S(t/48),bite=S((t-43)/13);
    const ruby=hostile?'#bd104e':'#d187d8',light=hostile?'#ff4166':'#f3d9f4';
    const X=(hostile?854:578)+jitter*.67,Y=352+jitter*.43;
    if(back){dark(X,365,162,171,v*.8);break;}
    const vanish=S((d-3)/(hostile?12:28));
    for(let j=-2;j<=2;j++) {
      const start=S((d+11+j*1.4)/31);
      const trace=u=>{
        const a=PI*u,flow=sin(u*11-.081*t+j*.34);
        return [mix(349,X,u)+12*sin(2*a),mix(341,Y,u)+hump(u)*(24*flow+9*j-32-12*sin(u*6+t*.05))];
      };
      const p=path(trace,47,start,reach);
      if(reach>start){
        brush(p,7,hostile?ink:'#71366f',v*.5,87+j,.64);
        line(p,j===0?2.2:1.02,ruby,v*.87,true);
        if(!j)beam(p.slice(-13),1.1,light,v,7);
      }
      const q=E((t-31)/25),radius=(hostile?69-61*bite:46+21*vanish)+j*2;
      const w=path(u=>{
        const a=u*PI*1.52+.23*j;
        return [X+radius*sin(a),Y+(1-cos(a))*radius*.37+u*12+4*sin(2*a+t*.14+j*.43)];
      },29,0,q);
      silk(w,2.4,ruby,v*q*(1-.78*vanish),j===0?light:null);
    }
    for(let j=0;j<4;j++) {
      const q=E((d+12-j*2)/13),u=W(d,-13+j*2,20+j*4,9,21),angle=j*.68-1.77;
      const r=hostile?71-62*bite+vanish*14:29+31*vanish;
      const x=X+cos(angle)*r,y=Y+sin(angle)*r;
      if(hostile) {
        cut(x,y,angle+PI,72*q,6,ink,u);
        cut(x,y,angle+PI,68*q,1.13,light,u);
      } else {
        const glyph=[[x-3,y-6],[x+5,y-3*q],[x-2,y+3],[x+4*q,y+8]];
        beam(glyph,1.16,light,u,4);
      }
    }
    glow(X,Y,33,24,light,hit*.88,-.38);
    break;
  }
  case 34: {
    // 两条铁链分别从上下两个方向破雾射出。交替侧转的链节绕真实的弧线切向旋转。
    const X=873+jitter,Y=403-jitter,active=W(t,0,96,15,23);
    const whip=S((t-37)/19),slump=S((d-3)/29);
    if(back) {
      dark(X,Y,306,268,active);
      for(let side of [-1,1]) {
        vapor(X+244*side,Y-112,249,186,t/61,38+side,.67*active,side*.42);
      }
      break;
    }
    for(const side of [-1,1]) {
      const draw=E((t-14-3*side)/37),fang=E((d+9)/9);
      const stretch=1-S((d-4)/26)*.91;
      const link=q=>{
        const disp=54*(1-whip)*sin(q*6+t*.16+side);
        return [X+side*314*q,Y+q*188+q*disp+46*slump*q*q];
      };
      const end=1.04*(1-draw)-.77*fang,begin=min(end*stretch,stretch);
      const cable=path(link,52,begin,stretch);
      const v=active*draw;
      brush(cable,30,ink,v*.82,64+side,.49);
      if(t<59) {
        const trail=cable.map(([x,y],j)=>[x-23*side*sin(j*.06)*(1-fang),y+39*(1-fang)]);
        brush(trail,13,'#7732b2',v*.6,137+side,.78);
        line(trail,2.11,iris,v*.59,true);
      }
      const step=.055;
      for(let j=0;j<35;j++){
        const p=begin+step*j;
        if(p>=stretch)break;
        const [x,y]=link(p),[xx,yy]=link(p+.01);
        const vx=xx-x,vy=yy-y,n=max(.01,hypot(vx,vy)),w=j%2===0?7:2.9;
        const loop=path(q=>{
          const a=2*PI*q,k=cos(a),m=sin(a);
          const u=14*k*(1+.27*m*m),r=w*m;
          return [x+(u*vx-r*vy)/n,y+(u*vy+r*vx)/n];
        },16);
        const op=v*(1-slump*.71);
        line(loop,5.4,'#120d22',op);
        line(loop,2.32,'#8846bd',op);
        line(loop.slice(0,6),1.41,'#dbb7ff',op,true);
      }
      // 链尾由远及近蒸散，最后两道小锁痕接到持续状态。
      if(d>0) {
        const peel=E(d/34);
        for(let j=0;j<4;j++){
          const [x,y]=link((j%2?1:-1)*(.97-peel*.77));
          vapor(x,y-41*peel+j*12,158,106,d/45,39+4*j+side,
            W(d,1,36,7,20)*.51,side*.67);
        }
      }
      const latch=path(u=>[X+side*(u-.5)*62,Y+(u-.5)*48+4*sin(u*PI)],18);
      silk(latch,5,iris,active*fang,ice);
    }
    glow(X,Y,99,62,'#8d20f7',hit,.7);
    cut(X,Y,.71,61,4.7,ice,hit);
    cut(X,Y,-.74,48,3.7,ice,hit);
    break;
  }
  }
}
