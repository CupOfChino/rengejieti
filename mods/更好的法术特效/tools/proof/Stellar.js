function Stellar(P,layer) {
    const {g,f,b,R,S,E,W,pos,line,beam,glow,poly,shade,refract}=P;
    const {sin,cos,pow,hypot,abs,min,max,atan2}=Math;
    const ink='#05091e', deep='#0b1739', ice='#76c9ff', pale='#beebff', white='#f5ffff';
    const X=880,Y=436, palm=[410,376], center=[X,Y], front=layer===1;
    const mix=(a,c,q)=>a+(c-a)*q, at=(p,q,u)=>[mix(p[0],q[0],u),mix(p[1],q[1],u)];
    const v=(p,x,y)=>[p[0]+x,p[1]+y];
    const offset=(o,d,t,w=0)=>v(o,d[0]*t-d[1]*w,d[1]*t+d[0]*w);
    function unit(p,q) {
        const x=q[0]-p[0],y=q[1]-p[1],d=hypot(x,y)||1;
        return [x/d,y/d];
    }
    function bez(a,b,c,d,t) {
        const ab=at(a,b,t),bc=at(b,c,t),cd=at(c,d,t);
        return at(at(ab,bc,t),at(bc,cd,t),t);
    }
    // 光色只落在实际切面上。
    function glass(pts,p,q,stops,opacity=1,light=true) {
        if(opacity<=.001||abs(p[0]-q[0])+abs(p[1]-q[1])<.01) return;
        const fill=g.createLinearGradient(p[0],p[1],q[0],q[1]);
        for(const [t,c,a] of stops) {
            const n=parseInt(c.slice(1),16);
            fill.addColorStop(t,'rgba('+(n>>16)+','+((n>>8)&255)+','+(n&255)+','+pos(a)+')');
        }
        g.save();
        g.globalAlpha=pos(opacity);
        g.globalCompositeOperation=light?'lighter':'source-over';
        g.fillStyle=fill;
        g.beginPath(); g.moveTo(pts[0][0],pts[0][1]);
        for(let i=1;i<pts.length;i++) g.lineTo(pts[i][0],pts[i][1]);
        g.closePath(); g.fill(); g.restore();
    }
    function glint(p,r,a,angle=0,ratio=.52) {
        if(a<.004||r<.06) return;
        const d=[cos(angle),sin(angle)],w=min(2.7,.5+r*.038);
        const z=(u,n)=>offset(p,d,u,n);
        glow(...p,r*.75,w*2.8,ice,.62*a,angle);
        poly([z(-r,0),z(0,-w*.64),z(r,0),z(0,w*.64)],pale,a,true);
        poly([z(-w,0),z(0,-r*ratio),z(w,0),z(0,r*ratio)],white,a,true);
        glow(...p,w*3.8,w*3.8,white,.87*a);
    }
    // 光纤的两端分别沿原轨道运动，尖端掠过后留下的细弧向前抽走。
    function rush(path,tail,head,a,width=1) {
        if(a<.005||head-tail<.001) return;
        const pts=[],left=[],right=[];
        for(let j=0;j<=24;j++) pts.push(path(mix(tail,head,j/24)));
        for(let j=0;j<=24;j++) {
            const d=unit(pts[max(0,j-1)],pts[min(24,j+1)]);
            const w=width*pow(j/24,1.45)*(1-.75*pow(j/24,12));
            left.push(offset(pts[j],d,0,w)); right.push(offset(pts[j],d,0,-w));
        }
        poly(left.concat(right.reverse()),pale,a,true);
        line(pts,.7,ice,.42*a,true);
        beam(pts.slice(-6),.78,white,.83*a,5);
    }
    const blackout=W(f,155,213,28,14),canopy=W(f,0,238,73,42);
    if(!front) {
        // 远星随夜幕向下压，穹顶的窗光逐层退去。
        const edge=160+465*E(f/108)+135*blackout;
        glass([[0,0],[1280,0],[1280,720],[0,720]],[0,0],[42,edge],
            [[0,ink,.99],[.31,deep,.84],[.65,ink,.61],[1,ink,0]],canopy,false);
        shade(.16*canopy+.48*blackout,ink);
        // 漫射星尘只在远处的暗带显影，主星静默前一并抽暗。
        const haze=W(f,8,183,53,31);
        if(haze>.001){
          for(let j=0;j<9;j++){
            const x=72+105*j+.3*f, y=190-16*j+30*sin(j*1.8+.008*f);
            glow(x,y,171+72*R(311+j),37+64*R(88+j),'#5885ba',haze*(.041+.062*R(j*6+8)),-.36);
          }
        }
        for(let i=0;i<64;i++) {
            const seed=1649+37*i,t=(f-71)*.00038;
            const x=30+R(seed)*1210,y=14+R(seed+3)*221;
            const p=[x+(716-y)*t,y+(x-670)*t];
            const a=W(f,8+40*R(seed+6),185-14*R(seed+9),21,20)*(.45+.21*sin(i+f*.071));
            if(a<.005) continue;
            const r=.43+.88*R(seed+4);
            line([v(p,-r,0),v(p,r,0)],r*1.3,pale,a,true);
            if(i%7===2) glint(p,7+2*sin(f*.11+i),a*.83,-.12);
        }
        if(f>=108) glow(X,403,379,364,ink,W(f,108,223,63,21)*.85,0,false);
    }
    if(front&&blackout>0) shade(.32*blackout,ink);

    // 依次应答的星点在敌人头顶。落点、仰角与掠过时刻各自独立，
    // 近景三道从身前掠过，远景四道隔着敌人的剪影落下。
    const falls=[
        // 显星，起坠，掠过，落点 x/y，天顶 y，仰角，尾长，亮度尺度，前景
        [17,108,130,789,422,47,79,13,.71,false],
        [38,115,135,955,380,85,83,11,.86,true],
        [61,118,141,704,410,95,76,9,.53,false],
        [47,128,151,872,499,74,78,15,.96,true],
        [78,133,153,1022,466,33,80,10,.69,false],
        [69,144,162,752,478,106,81,10,.83,true],
        [92,146,169,913,440,30,77,13,.69,false]
    ];
    const hand=W(f,0,108,20,34);
    if(hand>0) {
        let tug=0;
        for(let i=0;i<3;i++) {
            const j=falls[i][0],u=(f-j+20)/21;
            tug+=W(f,j-9,j+9,8,9);
            if(front) {
                const path=t=>bez([292+35*i,455-27*i],[336+i*19,404-i*32],
                    [422-i*10,425-i*38],palm,t);
                rush(path,pos(u-.47),pos(u),hand*W(u,0,1.47,.4,.47),1.42);
                if(u>0&&u<1) glint(path(u),6,hand*sin(u*Math.PI),-.45);
            }
        }
        if(front) {
            glow(400,386,67,17,ice,hand*(.27+tug*.35),-.58);
            glint(palm,hand*(20+32*tug+2*sin(.14*f)),hand,-.36,.66);
        } else {
            glow(375,405,115,80,ice,(.17+.16*tug)*hand,-.45);
            glow(386,543,100,8,ice,(.15+.18*tug)*hand);
        }
    }

    // 沿流星飞过的轨道铺一束有宽度的银丝。越靠近头部越紧、越亮，
    // 离开星核后分成两缕游移的余焰。各段都服从当时的飞行切线。
    function meteor(path,tail,head,a,size,seed,spin,core) {
        if(a<.01||head-tail<.004) return;
        const headPt=path(head),d=unit(path(head-.003),headPt);
        const angle=atan2(d[1],d[0]),big=size>1.4;
        const len=hypot(headPt[0]-path(tail)[0],headPt[1]-path(tail)[1]);
        const breadth=size*min(1,len/50),ramp=pos(len/168);
        const pts=[],axes=[];
        for(let j=0;j<=30;j++) {
            const u=mix(tail,head,j/30);
            pts.push(path(u));axes.push(unit(path(u-.002),path(u+.002)));
        }
        function ribbon(w,shift,stops,opacity) {
            const left=[],right=[];
            for(let j=0;j<=30;j++) {
                const q=j/30;
                const width=w*breadth*pow(q,1.28)*sqrtEnd(q);
                const drift=shift*breadth*q*(1-q)*(1.15+.53*sin(8*q+spin+seed));
                left.push(offset(pts[j],axes[j],0,drift-width));
                right.push(offset(pts[j],axes[j],0,drift+width));
            }
            glass(left.concat(right.reverse()),pts[0],headPt,stops,opacity*a);
        }
        function sqrtEnd(q) { return Math.sqrt(max(0,1-q**8)); }
        ribbon(12,0,[[0,ice,0],[.34,ice,.044],[.8,ice,.26],[1,pale,.68]],.82);
        ribbon(4.2,4,[[0,pale,0],[.24,ice,.33],[.84,pale,.89],[1,white,1]],.88);
        ribbon(1.85,0,[[0,ice,0],[.16,pale,.28],[.7,white,1],[1,white,1]],1);
        ribbon(.88,-23,[[0,ice,0],[.23,ice,.3],[.68,pale,.75],[1,white,.83]],.89);
        ribbon(.51,31,[[0,pale,0],[.44,pale,.42],[.9,white,.87],[1,white,1]],.86);
        beam(pts.slice(19),1.45*breadth,white,a,9*size);
        // 星尘只能沿尾流剥落，横向扩散后独自熄灭。
        for(let j=0;j<(big?11:2);j++) {
            const k=seed+31*j,q=(R(k)+spin*.077)%1;
            const s=1-q,side=(j%2?1:-1);
            const u=mix(tail,head,s);
            const dir=unit(path(u-.003),path(u));
            const p=offset(path(u),dir,0,side*size*pow(q,.71)*(7+R(k+1)*18));
            const h=sin(q*Math.PI)*a*ramp;
            const dash=size*(4+19*R(k+2))*(1-.42*q);
            poly([p,offset(p,dir,-dash,-.62*size),offset(p,dir,-dash*.22,.48*size)],pale,h,true);
            if(j%4===0) glint(p,4.9*size,h*.77,angle,.33);
        }
        if(core<.01) return;
        const light=core*a, r=size*(4.45+1.41*ramp);
        glow(...offset(headPt,d,-r*3.1),r*9,r*2.7,ice,.8*light,angle);
        glow(...headPt,r*3.2,r*3.2,pale,.96*light);
        // 圆钝的炽白星头后接细长流梭，最亮点始终在前缘。
        const nose=[];
        for(let j=0;j<=14;j++) {
            const u=(j/14-.5)*Math.PI;
            nose.push(offset(headPt,d,r*cos(u),.8*r*sin(u)));
        }
        nose.push(offset(headPt,d,-r*6,0));
        poly(nose,white,light,true);
        glint(headPt,r*(big?6.9:5.1),light,-.11+sin(spin)*.04,.53);
        if(big) {
            glint(headPt,r*3.5,.68*light,angle+.7,.52);
            glow(...headPt,r*7,r*4.1,ice,.36*light,angle);
        }
    }

    const downhill=deg=>[cos(deg*Math.PI/180),sin(deg*Math.PI/180)];
    for(let i=0;i<falls.length;i++) {
        const [on,start,pass,x,y,skyY,angle,span,size,fg]=falls[i];
        if(f<on||f>=pass+15) continue;
        const age=f-on,dir=downhill(angle),p=[x,y];
        const len=(y-skyY)/dir[1], origin=offset(p,dir,-len);
        if(front&&f<=start+2) {
            const flare=W(f,on,on+24,5,19)+W(f,start-10,start+2,8,4);
            const a=W(f,on,start+2,5,3);
            const star=offset(origin,dir,-8*(1-S(age/(start-on))));
            glint(star,size*(18+29*flare+3*sin(age*.12)),a,.014*age-.27,.64);
            glint(star,size*(13+6*flare),.52*flare,.75,.7);
            glow(...star,52*size,14,ice,.38*flare);
        }
        const path=u=>offset(origin,dir,len*u);
        if(front===fg&&f>start) {
            const elapsed=f-start;
            const progress=q=>q<1?pow(max(0,q),1.54):1+(q-1)*1.54;
            const head=progress(elapsed/(pass-start));
            const tail=progress((elapsed-span)/(pass-start));
            meteor(path,tail,head,W(f,start,pass+10,3,9),size,47+i*17,elapsed*.88,1);
        }
        if(front&&f>=pass) {
            const u=f-pass,a=W(u,-1,15,1,14);
            const notch=q=>offset(p,dir,(q-.5)*116,6*(q-.48)**2);
            rush(notch,.48*E(u/15),.57+.43*E(u/7),a,1.3*size);
            glint(p,(1-S(u/12))*32*size,.95*a,-.13,.4);
        }
    }

    const t=b, hit=W(t,-1,13,1,12);
    const phase=t===0?min(2,max(0,P.phase||0)):0;
    const axis=downhill(80),theta=atan2(axis[1],axis[0]);
    const route=u=>offset(center,axis,(u-1)*414);
    const launch=route(0);
    // 四帧静默，星雨已尽，主星独留。
    if(front&&f>=166&&f<189) {
        const a=S((f-166)/13),pulse=W(f,166,184,10,8);
        glint(launch,8+47*pulse,a,-.08,.54);
        glow(...launch,11+55*pulse,7+13*pulse,ice,.67*a);
        glow(...launch,4.1,4.1,white,a);
    }
    if(f<188) return;

    // 三枚伴星沿不同纵深落下。持帧时只让光沿余丝走，不移动前缘。
    for(const [i,x,y,angle,lag,size] of [
        [0,702,36,77,0,.72],[1,895,58,83,1,.83],[2,924,19,79,2,.56]
    ]) {
        if((i===1)!==front||t>8) continue;
        const d=downhill(angle),dist=([476,403,378][i]-y)/d[1];
        const path=u=>offset([x,y],d,dist*u);
        const progress=q=>q<1?pow(pos(q),1.46):1+(q-1)*1.46;
        const now=(f-187-lag)/(11-lag);
        if(now>0) meteor(path,progress(now-.69),progress(now),
            W(t,-11+lag,8,2,8),size,521+17*i,now*11+phase*.21,1);
    }
    if(!front&&t>=0&&t<16) {
        const flood=1-S(t/16);
        glow(...offset(center,axis,25),252,76,ice,.52*flood,theta);
        glow(X+19,546,164,18,ice,.62*flood);
        poly([[X-98,545],[X+143,541],[X+38,548]],pale,.55*flood,true);
        line([[X-64,553],[X+78,555],[X+118,553]],1,ice,.56*flood,true);
    }
    if(!front) return;
    if(t<0) {
        const elapsed=f-187;
        const progress=q=>q<=0?0:.11*q+.89*pow(q,1.7);
        const head=progress(elapsed/11);
        const tail=progress((elapsed-10)/11);
        meteor(route,tail,head,1,1.2+1.15*S(elapsed/9),274,elapsed,1);
        return;
    }
    if(t===0) {
        shade([.19,.11,.07][phase],ink);
        glow(X,Y,292,76,pale,[.45,.32,.38][phase],theta);
    }
    // 投影从不同高度撕开。断口偏离命中点，向两侧退出一条黑色裂隙。
    if(t>=0&&t<56) {
        // 首尾两条长边受不同拉力，折射残像在两边之间翻转。
        const cuts=[
            [[-5,-25],[-49,-91],[-46,-111],[-111,-183],[-68,-100],[-52,-76]],
            [[8,-67],[23,-106],[34,-111],[49,-161],[14,-123],[15,-108]],
            [[9,-11],[57,-30],[72,-52],[172,-102],[101,-52],[91,-33]],
            [[42,-6],[74,-17],[90,-15],[119,-21],[94,-9],[62,-7]],
            [[5,16],[44,35],[49,53],[122,102],[73,55],[68,36]],
            [[8,56],[22,83],[21,108],[51,143],[42,103],[26,73]],
            [[-6,8],[-35,55],[-56,59],[-121,127],[-81,64],[-46,42]],
            [[-22,-7],[-71,-6],[-78,1],[-181,15],[-118,-6],[-82,-16]]
        ];
        const projected=[];
        const flash=W(t,3,28,5,14);
        for(let i=0;i<8;i++) {
            const seed=i*117+311,c=cuts[i],dir=unit(c[0],c[3]);
            const pivot=at(c[0],c[3],.55);
            const end=[42,29,56,23,36,34,47,32][i];
            if(t>=end) continue;
            const age=max(0,t-R(seed+1)*1.2),u=age/end;
            const out=1-pow(1+age*.095,-1.58), lift=S(age/12);
            const drift=out*(52+65*R(seed+3))+lift*12;
            const depth=(R(seed+4)-.48)*.58*out;
            const pivot2=v(center,pivot[0]+drift*(dir[0]+Math.sign(dir[0])*.22),
                pivot[1]+.69*drift*dir[1]+35*u*u);
            const turns=(i%2?-1:1)*([1.35,3.73,1.77,3.35,1.82,2.7,1.3,3.8][i]+R(seed+7)*.49);
            const phi=(out*.27+.16*lift+.65*S(u))*turns;
            const theta=[-.18,.38,.17,-.31,-.26,.24,-.23,.29][i]*(out+u);
            const axis=atan2(dir[1],dir[0])+.52*(R(seed+15)-.5),h=cos(axis),k=sin(axis);
            const proj=p=>{
                const x=p[0]-pivot[0],y=p[1]-pivot[1];
                const along=h*x+k*y,norm=-k*x+h*y;
                const scale=1/(1-depth-norm*sin(phi)/510),m=norm*cos(phi);
                return v(pivot2,(along*cos(axis+theta)-m*sin(axis+theta))*scale,
                    (along*sin(axis+theta)+m*cos(axis+theta))*scale);
            };
            // 打开两侧切面，投影破口保留锋利长边，断根在翻面时显出厚度。
            const shape=c.map((p,j)=>{
                const w=[16,6,17,6,14,8,12,10][i]*(1+.45*lift);
                const spread=[0,-.88,-.59,0,.73,1.05][j]*w;
                return proj([p[0]-dir[1]*spread,p[1]+dir[0]*spread]);
            });
            const fade=1-S((t-end*.36)/(end*.64));
            const face=abs(cos(phi));
            const spec=pow(abs(cos(phi-(i%2?-1:1)*(.64+R(seed+9)*.85))),10);
            const skew=9+16*out+4*spec;
            if(face>.08) refract(shape,skew*(dir[0]+.17),skew*(dir[1]-.29),fade*.93);
            projected.push({shape,dir,fade,spec,face,i,age});
        }
        // 初裂只留几根分叉。放射压痕在目标身上停留几帧便断开。
        for(const i of [0,2,4,6,7]) {
            const [p,q,r,s]=cuts[i];
            const needle=[v(center,0,p[1]*.48),v(center,...q),v(center,...r),v(center,...s)];
            const a=1-S((t-1)/8);
            if(a<=0) continue;
            const d=unit(needle[2],needle[3]);
            const tip=offset(needle[2],d,16+23*E(t/8),i%3===0?24:-19);
            const joint=at(needle[2],tip,.42);
            line(needle,3.8,ink,.97*a);
            beam(needle,1.15,pale,.83*a,5);
            line([needle[2],joint,offset(joint,d,8,-2),tip],.82,pale,.86*a,true);
            const chip=[at(needle[1],needle[2],.61),joint,offset(joint,d,14,9)];
            const shift=E(t/9);
            const shards=chip.map((p,j)=>offset(p,d,(23+j*4)*shift,(i%3-1.7)*shift*14));
            glass(shards,shards[0],shards[2],[[0,pale,.7],[.6,ice,.18],[1,white,.9]],a);
        }
        for(const {shape,dir,fade,spec,face,i,age} of projected) {
            const [a,b,c,d,e,h]=shape;
            const shine=fade*(.61+.39*flash+.32*hit);
            const glintPos=.15+.63*pos(.5+.54*sin(.184*age+i*1.9));
            // 保留透光面。反射只扫过一条狭亮边，在断口留下更窄的复影。
            poly(shape,ink,fade*(.22+.21*face),false);
            glass(shape,b,h,[[0,ice,.39],[.1,pale,.075],[glintPos-.02,ice,.01],
                [glintPos,white,.41+.47*spec],[glintPos+.047,pale,.1],[1,ice,.18]],shine);
            glass([c,d,e,h],d,h,[[0,pale,.65],[.22,ice,.36],[.65,ink,0],[1,ice,.37]],shine);
            const edge=[a,b,c,d],side=[a,h,e,d];
            line(edge,2.8,ink,.93*fade);
            line(edge.map(p=>v(p,-1.3*dir[1],1.3*dir[0])),1.28,ice,.7*shine,true);
            line(edge,1.08,white,shine,true);
            line(side,.86,pale,(.32+.33*flash+.3*spec)*fade,true);
            line([at(a,h,.45),at(b,h,.72),e],.7,pale,.52*shine,true);
            line([c,at(e,h,.25),at(e,h,.59)],.64,ice,.68*shine,true);
            const sweep=S((age-i*.32)/14);
            const ray=at(c,d,sweep);
            const gleam=fade*(.23*hit+.48*flash+.29*spec);
            if(gleam>.06) {
                beam([at(c,d,max(0,sweep-.35)),ray,at(c,d,min(1,sweep+.12))],1.24,white,gleam,6);
                if(i%3!==1) glint(ray,3+21*spec,gleam,atan2(dir[1],dir[0]),.31);
            }
            if(t<12&&i%2===0) {
                const ex=offset(d,dir,42+56*E(t/14),i===6?15:-7);
                poly([d,offset(d,dir,-7,1.55),ex],pale,.7*hit,true);
            }
        }
    }
    // 撞击后星核停在敌人身上，尾迹仍按飞行顺序从远端抽尽。
    // 同一块棱片在三帧顿点间不移动，只有落星的亮芒继续弹动。
    if(t<12) {
        const drain=S((t+phase*.16)/12),a=1-S((t-1)/10);
        const amp=t===0?[1,.86,.94][phase]:1-S(t/8);
        const atHit=offset(center,axis,[0,3.3,1.4][phase],[0,-1.2,.6][phase]);
        meteor(route,.027+.967*drain,1,a,(2.04+.35*amp)*(1-.52*drain),274,11+t+phase*.31,amp);
        const spill=E((t+phase*.16)/6);
        const after=offset(atHit,axis,73+74*spill);
        glass([offset(atHit,axis,-3,10),after,offset(atHit,axis,0,-7)],atHit,after,
            [[0,white,.92],[.28,pale,.63],[1,ice,0]],hit);
        const back=offset(atHit,axis,-43);
        const side=[back,offset(atHit,axis,1,4),offset(atHit,axis,54+61*spill,8)];
        beam(side,2.1,white,.75*hit,10);
        const r=amp*141+23*hit;
        glint(atHit,r,hit,-.037+phase*.012,.21);
        glow(...atHit,r*1.27+1,8,pale,.48*amp,-.037);
        for(const s of [-1,1]) {
            const reach=(s>0?1.36:.92)*(r+63*spill);
            const fissure=[atHit,v(atHit,s*reach*.34,-s*4),
                v(atHit,s*reach*.4,-s*1.4),v(atHit,s*reach*.49,-s*6),
                v(atHit,s*reach,-s*9)];
            line(fissure,1.08,white,.94*hit,true);
            poly([fissure[1],v(fissure[1],-s*17,s*3),fissure[3]],pale,amp*.9,true);
        }
    }
}
