function Veil(P,layer) {
    const {g,f,b,phase=0,R,S,E,W,pos,poly,line,beam,glow,spark,shade,refract}=P;
    const {sin,cos,pow,hypot,min,max,PI}=Math;
    const moon='#baf8ec',pearl='#effff9',aqua='#6cd7ca',abyss='#03161f',night='#070a1b';
    const fore=layer===1, t=b>0?b-2:b, part=t===0?phase:0;
    const lift=S((f-8)/72),draw=S((f-71)/94),tension=W(f,151,240,56,17);
    const opening=S((f-197)/36),rush=pow(pos((f-218)/40),2.08);
    const release=1-S((t-7)/25),hush=W(f,0,332,76,75);
    const strike=W(t,-3,16,3,15),glare=[1,.72,.87][part]*strike;
    const now=f+part*.16, touch=(p,x,y)=>[p[0]+x,p[1]+y];
    const lerp=(a,c,u)=>a+(c-a)*u, mix=(a,c,u)=>[lerp(a[0],c[0],u),lerp(a[1],c[1],u)];
    function arc(path,from=0,to=1,count=36) {
        const pts=[];
        for(let j=0;j<=count;j++) pts.push(path(lerp(from,to,j/count)));
        return pts;
    }
    function fill(pts,o,p,colors,a,add=true) {
        if(a<.002) return;
        const grad=g.createLinearGradient(...o,...p);
        for(const [u,col,alpha] of colors) grad.addColorStop(u,col+Math.round(255*alpha).toString(16).padStart(2,'0'));
        g.save();
        g.globalAlpha*=pos(a);
        g.globalCompositeOperation=add?'lighter':'source-over';
        g.beginPath();g.moveTo(...pts[0]);
        for(let i=1;i<pts.length;i++) g.lineTo(...pts[i]);
        g.closePath();g.fillStyle=grad;g.fill();g.restore();
    }
    // 细缎两端渐窄，倒影与雾丝沿自身切线游动。
    function silk(path,u0,u1,width,color,opacity,n=26) {
        if(opacity<.004||u1-u0<.001) return;
        const pts=arc(path,u0,u1,n),a=[],c=[];
        for(let j=0;j<=n;j++) {
            const p=pts[max(0,j-1)],q=pts[min(n,j+1)];
            const dx=q[0]-p[0],dy=q[1]-p[1],w=width*sin(PI*j/n)/(hypot(dx,dy)||1);
            a.push(touch(pts[j],-dy*w,dx*w));c.push(touch(pts[j],dy*w,-dx*w));
        }
        poly(a.concat(c.reverse()),color,opacity,true);
    }

    const rect=[[0,0],[1280,0],[1280,720],[0,720]];
    if(!fore) {
        shade(.18*hush+.14*tension,night);
        fill(rect,[0,0],[1280,0],[[0,night,.88],[.27,abyss,.09],[.49,abyss,.01],
            [.94,night,.66],[1,night,.89]],.72*hush,false);
        // 初生的月光从友方足下聚到阵前，抵消敌意时反向流回两人身后。
        for(let i=0;i<3;i++) {
            const q=E((f-i*19)/58),rev=E((t+3-i*4)/46);
            const a=W(f,i*19,120+i*18,10,52)+W(t,i*4-5,74,19,38);
            const reflected=u=>[49+481*u,542+(i-1)*7+(11+7*i)*sin(u*PI)*sin(u*4+now*.043+i*.86)];
            const head=t<0?q:1,tail=t<0?0:1-rev;
            silk(reflected,tail,head,2+i*.48,aqua,.43*a);
            silk(reflected,tail,head,.85,pearl,.83*a);
            const p=reflected(t<0?head:tail);
            glow(...p,92,8,moon,.7*a);
        }
        const soft=W(t,-12,77,23,38);
        if(soft>.001) {
            for(const [x,y] of [[205,436],[445,429]]) {
                glow(x,y-13,148,232,aqua,.34*soft);
                glow(x,y+107,123,14,moon,.47*soft);
                fill([[x-38,147],[x+70,112],[x+58,y+106],[x-89,y+106]],
                    [x,167],[x,y+107],[[0,moon,0],[.58,aqua,.17],[1,moon,.33]],.61*soft);
            }
        }
    }

    // 月线从水面拔起。两端的惯性落后于中段，收紧时由弯月退回一道薄锋。
    const bow=draw*(1-.59*tension),fly=S((f-222)/35);
    const drift=t>0?604*(1-pow(max(0,1-t/40),2.04)):0;
    const lead=530+78*bow-43*tension+509*rush+drift+[0,1.46,-.62][part];
    const crown=549-487*lift+18*sin(now*.043)*draw-40*fly-47*E(max(0,t)/31);
    const base=548+60*draw+45*fly;
    const bend=141*bow+196*fly+106*E(max(0,t)/19);
    const breadth=5+50*draw-29*tension+65*fly;
    const wet=W(f,6,305,28,31)*release;
    const point=(q,r=0)=>{
        const s=max(0,sin(q*PI)),h=cos(q*PI);
        const y=lerp(crown,base,(1-h)*.5);
        const tip=lead-bend*(1-s)-h*(17*draw+54*fly);
        const wave=sin(8*q+now*.054)*.076+sin(15*q-now*.094)*.046;
        const thick=pow(s,1.19)*breadth*(1+wave+.13*h);
        return [tip-thick*r+(3.2*draw+2.1*fly)*s*sin(q*5.8+now*.062),y];
    };
    const edge=u=>point(u,0);
    function strip(a,c,lo=0,hi=1,n=46) {
        const bound=(q,v)=>point(q,typeof v==='function'?v(q):v);
        return arc(q=>bound(q,a),lo,hi,n).concat(arc(q=>bound(q,c),hi,lo,n));
    }
    if(!fore) {
        if(wet<.002) return;
        const axis=edge(.5);
        glow(...axis,78+96*draw,90+321*lift,aqua,wet*(.24+.17*fly+.23*glare));
        // 从月面背后透过来的浅色光裙，翼尖在水面上折回。
        const skirt=strip(.02,2.48);
        fill(skirt,[axis[0]-2.8*breadth,axis[1]],axis,[[0,aqua,0],[.58,aqua,.07],[1,moon,.39]],wet);
        const foot=edge(.962);
        glow(foot[0],548,138+158*fly,15+13*fly,moon,.56*wet);
        glow(axis[0]-16,547,107,11,aqua,.48*wet);
        for(let i=0;i<2;i++) {
            const wave=u=>[axis[0]-348*u,546+6*i+(i?1:-1)*sin(PI*u)*(10+11*fly)*sin(u*2.8-now*.045)];
            silk(wave,0,1,1.35+.69*i,moon,.49*wet*draw);
        }
        return;
    }

    // 两组敌意有各自的受力方向。帷幕先截断前排的尖锋，最后一个打断点
    // 将尚悬在空中的红色断芯一并洗白。余烟被同一股气流向右牵走。
    for(let j=0;j<2;j++) {
        const x=[850,1080][j],y=[436,429][j],cut=j?258:247;
        const born=103+j*21,age=t+258-cut,ember=W(f,born,cut+1,35,2);
        if(ember>0) {
            for(let i=0;i<3;i++) {
                const q=E((f-born-6*i)/34);
                if(q<=.001) continue;
                const l=68+q*(37+36*(i===1?1:.33))+13*sin(f*.105+i);
                const root=[x-16+i*5,y-46+i*15+5*sin(f*.08+i)];
                const pinch=pos((f-cut+7)/7);
                const spike=u=>touch(root,-l*u*(1-.74*pinch),
                    (i-1)*28*u+sin(PI*u)*(7*sin(.09*f+i)-5)-21*u*pinch);
                const a=ember*q*(i===1?1:.78);
                silk(spike,0,q,4,'#9c2536',.41*a);
                silk(spike,.08,q,1.44,'#eb4653',.92*a);
                line(arc(spike,.29*q,.9*q,12),.9,'#ff927e',.83*a,true);
                const pivot=spike(.42);
                glow(...pivot,44,12,'#db2737',.49*a,(1-i)*.25);
                const notch=spike(.66);
                poly([spike(.91),notch,touch(notch,12,(i-1)*13-5)],'#df4f56',.79*a,true);
                // 短小的余火随尖锋收紧，避免静止的红色符号。
                const z=(f*.034+.29*i+j*.51)%1;
                const tipW=touch(spike(.64+z*.28),-12*z,(i===1?-1:1)*17*z);
                spark(...tipW,4+3*sin(z*PI),'#ff715b',a*sin(z*PI),-.45);
            }
        }
        if(age<0||t>=60) continue;
        const fade=1-S((t-2)/26),whiteout=S((t+2+part*.38)/3);
        const gone=E(max(0,t)/28);
        for(let i=0;i<13;i++) {
            const seed=981+i*29+j*713,s=R(seed),angle=(s-.54)*3.23;
            const dist=(24+78*R(seed+1))*(.3+.7*E(age/10))*(1+.42*gone);
            const p=[x-67+dist*cos(angle)+gone*115,y-31+(R(seed+3)-.47)*28+dist*sin(angle)-gone*20];
            const shatter=(1-whiteout)*fade;
            const icy=fade*(.32+.68*whiteout)*(.84+.16*cos(i+part));
            const d=3.8+R(seed+5)*10;
            const tail=touch(p,-d*cos(angle),-d*sin(angle));
            if(shatter>.01) {
                line([tail,p],1.38,'#eb5b63',shatter,true);
                glow(...p,7,7,'#d94145',shatter*.78);
            }
            line([mix(tail,p,.25+.52*whiteout),p],1.48,pearl,icy,true);
            if(i%3===0) spark(...p,6+4*glare,moon,icy,angle);
        }
        const vapor=W(t,-2,59,12,35);
        for(let i=0;i<3;i++) {
            const p=u=>[x-76+u*(108+86*gone)+118*gone,
                y-38+17*i-57*gone*u+sin(PI*u)*sin(6*u+i-now*.088)*(9+17*gone)];
            silk(p,.34*gone,1,5.8+i,aqua,vapor*.075);
            silk(p,.22*gone,1,1.34,moon,vapor*.21);
        }
    }

    if(wet>.001) {
        // 只折射月牙内部。沿弧长分段改变法线，玻璃后方的角色随刃面滑过。
        if(draw>.01) for(let i=0;i<8;i++) {
            const q=(i+.5)/8;
            const shift=draw*(8+21*fly+5*sin(PI*3*q-now*.075));
            refract(strip(.035,1.13,i/8,(i+1)/8,10),shift*sin(PI*q),-shift*.47*cos(PI*q),wet*.82);
        }
        // 明暗带随月面曲率分开，内缘有一道深而薄的反射层，外缘收成银丝。
        const r=q=>.46+.21*sin(6*q-now*.066)+.126*sin(12*q+now*.073);
        const inner=q=>.89+.18*cos(8*q-now*.048);
        poly(strip(0,inner),abyss,.58*wet);
        poly(strip(.13,.36),aqua,.19*wet,true);
        const ripple=q=>.73+.21*sin(q*9+now*.046);
        poly(strip(ripple,q=>ripple(q)+.06+.04*cos(q*14+now*.085)),moon,.15*wet,true);
        poly(strip(q=>ripple(q)-.045,ripple),abyss,.33*wet);
        poly(strip(.025,.13),moon,.57*wet,true);
        poly(strip(.13,.155),abyss,.73*wet);
        poly(strip(.165,.22),pearl,.48*wet,true);
        poly(strip(.265,r),aqua,.15*wet,true);
        poly(strip(r,q=>r(q)+.042),pearl,.44*wet,true);
        poly(strip(q=>r(q)+.055,inner),aqua,.085*wet,true);
        poly(strip(q=>inner(q)-.068,inner),moon,.29*wet,true);
        const edgeStrength=wet*(.77+.18*fly+.05*glare);
        line(arc(q=>point(q,inner(q)),0,1,72),1.22,moon,.63*wet,true);
        line(arc(q=>point(q,-.041),0,1,72),2.5,abyss,.84*wet);
        beam(arc(edge,0,1,90),1.66+1.8*fly+glare,pearl,edgeStrength,16+8*fly);
        for(let i=0;i<3;i++) {
            const path=q=>point(q,1.13+i*.36+.23*cos(q*(6+i)-now*.051+i)+.09*sin(q*12+now*.047+i));
            const start=.1+.082*sin(i+now*.041);
            const w=wet*draw*(.55-.145*i);
            silk(path,start,.98-start,1.16+.39*fly,moon,w,48);
        }
        // 月光逐次沿帷缝上行。冲击时闪过的银白反光只留在真实接触的位置。
        const wake=W(f,6,101,17,32);
        const bulb=edge(.085*(1-lift));
        glow(...bulb,57,13,moon,.66*wake);
        spark(...bulb,25*wake,pearl,wake,.08);
        for(let i=0;i<3;i++) {
            const p=((now-10)/102+.35*i)%1;
            if(p<0) continue;
            const center=1-p;
            const a=sin(p*PI)*wet*(i===1?1:.64);
            const path=q=>point(q,i===1 ? .014 : r(q)+.012);
            const lo=pos(center-.127),hi=pos(center+.136);
            silk(path,lo,hi,2.3+.92*fly,pearl,a);
            const light=path(center);
            glow(...light,32,78,moon,a*.51,(.48-center)*1.2);
            spark(...light,11+9*fly,pearl,a,.05);
        }
        if(f>218) {
            // 掠过后的水银丝被拖向原来阵前的月线，顶部和地面速度不一致。
            for(let i=0;i<4;i++) {
                const q=[.28,.43,.69,.82][i],p=point(q,.67);
                const len=max(0,p[0]-493);
                const path=u=>[p[0]-len*u,p[1]+(i-1.5)*21*sin(PI*u)+
                    (14+22*fly)*sin(PI*u)*sin(3*u+i-now*.056)];
                silk(path,0,1,1.7+1.2*i,aqua,wet*.11*opening);
                silk(path,0,.77,1.1,moon,wet*.53*opening);
            }
        }
        for(let j=0;j<2;j++) {
            const u=t+258-(j?258:247);
            if(u< -3||u>11) continue;
            const p=[j?1068:833,j?397:415];
            const a=W(u,-3,11,3,10)*[1,.78,.92][part];
            glow(...p,133,20,moon,a*.77);
            spark(...p,41*a,pearl,a,.1);
            poly([touch(p,-142,-1),touch(p,0,-2.5),touch(p,162,3),touch(p,0,2)],pearl,a,true);
        }
    }

    // 敌方余烟散去时，回落到友方一侧的月膜顺着地表铺开。
    // 上缘的明点从阵前退到后排，经过人物时只让肩部和脚边留光。
    if(t>=-7&&t<78) {
        const wide=E((t+7)/41),seal=W(t,-7,77,17,36);
        const curtain=u=>[542-529*u,523-261*pow(max(0,sin(PI*u)),.68)+14*sin(now*.071+u*6)];
        const ribbon=arc(curtain,0,wide,48);
        const end=curtain(wide);
        fill([...ribbon,[end[0],553],[542,553]],[0,257],[0,553],
            [[0,moon,.11],[.28,moon,.036],[.7,moon,.029],[1,moon,.21]],seal);
        silk(curtain,0,wide,1.34,pearl,.7*seal,48);
        silk(u=>touch(curtain(u),6*sin(PI*u),-9*sin(5*u)*sin(PI*u)),0,wide,.74,moon,.63*seal,48);
        spark(...end,21*seal,pearl,seal,.08);
        for(let j=0;j<2;j++) {
            const p=[j?198:432,j?548:541];
            const age=t+2-j*9,light=W(age,0,65,12,34);
            const hem=u=>[p[0]-111+222*u,p[1]+9*sin(u*PI)+6*sin(5*u-now*.057)];
            glow(...p,112,11,moon,light*.43);
            silk(hem,0,1,1.07,pearl,light*.77);
        }
    }
}
