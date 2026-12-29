// 夜魇召唤术。月弧只有一笔，翼骨先上提，长翎在关节反向后才跟着折回。
function Nightmare(P,layer){
    const {g,f,phase,R,S,E,W,pos,line,beam,glow,poly,brush,shade,refract}=P;
    const {PI,sin,cos,pow,hypot,max,min}=Math;
    const X=605,Y=546,t=f+(phase||0),h=t-165,back=layer<0;
    const black='#030209',dark='#100b20',rim='#8364ad',jade='#74ffc9',pale='#ebfff5';
    const rise=S((t-65)/64),drop=S((t-140)/25);
    const open=E((t-103)/34),fold=.26*E((t-167)/8)+.74*S((t-167)/26),show=W(t,5,202,52,32);
    const hit=W(h,-1,17,1,15),lash=W(h,-9,13,9,13);
    const beat=(phase===1? .83:phase===2? .94:1)*hit;

    function arc(A,B,C,D,lo=0,hi=1,n=16){
        const pts=[];
        for(let i=0;i<=n;i++){
            const a=lo+(hi-lo)*i/n,u=1-a;
            pts.push([0,1].map(j=>u*u*u*A[j]+3*u*u*a*B[j]+3*u*a*a*C[j]+a*a*a*D[j]));
        }
        return pts;
    }
    function taper(points,w,col,a,add=false){
        const l=[],r=[];
        for(let i=0;i<points.length;i++){
            const [x,y]=points[i],A=points[max(0,i-1)],B=points[min(points.length-1,i+1)];
            const dx=B[0]-A[0],dy=B[1]-A[1],z=w(i/(points.length-1))/max(.01,hypot(dx,dy));
            l.push([x-dy*z,y+dx*z]);r.push([x+dy*z,y-dx*z]);
        }
        poly(l.concat(r.reverse()),col,a,add);
    }
    if(back){
        shade(.48*show+.19*beat,'#07041b');
        glow(X,310,491,365,'#553672',(.45+.17*open)*show);
        glow(X,355,324,248,'#72b1be',.26*open*show);
        glow(X,512,407,87,'#52336e',show*.8);
    }else{
        shade(.065*show+.19*beat,'#08041c');
        const call=W(t,2,70,17,20);
        if(call>.01){
            const trail=arc([351,376],[405,327],[443,344+36*sin(t*.064)],[556,195],
                S((t-25)/39),E((t-3)/47));
            taper(trail,u=>sin(PI*u)*4.8,black,call);
            line(trail,.9,pale,.79*call,true);
            glow(351,376,22,13,jade,call*.58);
        }
    }
    if(back&&t>13&&t<162){
        const a=W(t,13,162,28,33);
        const moon=[],light=[];
        const through=E((t-13)/48),away=S((t-116)/46);
        const r=114+8*a;
        for(let i=0;i<=54;i++){
            const q=away+(through-away)*i/54,p=-1.75+3.22*q;
            const x=X+5+r*sin(p-.27),y=91+r*cos(p-.27);
            moon.push([x,y]);light.push([x,y-3]);
        }
        glow(X,189,181,85,'#b7cfea',.22*a,.22);
        taper(light,u=>sin(PI*u)*4.9,black,a);
        taper(moon,u=>sin(PI*u)*2.42,pale,a,true);
        beam(moon,.86,pale,.95*a,7);
        const [x,y]=moon[54];glow(x,y,12,8,pale,a*.83);
    }
    // 墨在石缝里铺开，表面反光被向上吸走。
    const pool=W(t,28,207,49,34),presence=P.bake?1-S((h-5)/26):1;
    if(back){
        glow(X,Y,136+192*pool,21+42*pool,black,.82*E(t/49)*presence,0,false);
        if(pool>.001){
            for(let j=0;j<3;j++){
                const pts=[];
                for(let i=0;i<110;i++){
                    const q=2*PI*i/110;
                    const edge=1+.07*cos(7*q+t*.08)+.03*sin(q*19-t*.09)+R(190+j*113+i)*.071;
                    const d=pool*edge*(1+.26*lash);
                    pts.push([X+(205-j*27)*cos(q)*d,Y+(36-j*4)*sin(q)*d]);
                }
                poly(pts,j===0?'#180d2c':black,pool);
                if(j===1)line(pts,1.14,rim,pool*.53,true);
            }
            for(let j=0;j<16;j++){
                const k=j*49+19,q=(R(k)+.013*t)%1,s=j%2?1:-1;
                const x=X+s*(32+121*R(k+1))*pool,y=Y+21*(R(k+4)-.5);
                const r=(8+24*R(k+2))*sin(q*PI);
                taper([[x-s*r,y],[x,y-1],[x+s*r,y+1]],u=>1.33*sin(PI*u),
                    j%3?rim:jade,.53*pool*(1-rise),true);
            }
        }
    }
    // 身体抬升时腿部折叠，冲击后回弹，随后转为可靠地支撑地面的低伏姿态。
    const landed=E(h/13),rest=S((t-170)/35),size=1.21+.13*rise-.22*drop-.39*rest;
    const breath=sin(.121*t)*rest;
    const height=pos((t-65)/32)*68+rise*155-115*drop+21*landed-24*rest;
    const eyeY=Y-height+breath*3;
    const body=W(t,58,300,25,5);
    const root=eyeY+27*size;
    // 翼腕与翼尖分别取样，翼尖晚七帧才进入下压段。
    function wing(side){
        const seed=side<0?59:321;
        const q=pos((t-94)/22);
        if(q<.001)return;
        const stroke=S((t-135)/33),trail=S((t-144)/31);
        const fan=E((t-108)/37),curl=.32*E((t-167)/8)+.68*S((t-167)/27);
        const wristX=30+207*open-54*stroke-117*fold;
        const wristY=-28-157*open+133*stroke-23*fold;
        const tipX=61+370*fan+23*trail-334*curl+side*14*fan*(1-curl);
        const tipY=-22-199*fan+269*trail-66*curl+side*21*fan*(1-curl);
        const flap=breath*4.8+sin(.18*t+side)*4;
        const p=(x,y)=>[X+side*x,root+y+flap*x/190];
        const A=p(14,5),B=p(.53*wristX,-5+wristY*.15),C=p(.72*wristX,wristY+5),D=p(wristX,wristY);
        const leading=arc(A,B,C,D),E1=p(wristX+24,wristY-8);
        const long=arc(D,E1,p(.85*tipX,tipY+23),p(tipX,tipY));
        const verts=leading.concat(long.slice(1));
        const alpha=q*min(1,.56+open);
        const flick=W(t,108,183,14,15);
        if(flick>.01){
            const end=p(tipX+24,tipY+12);
            const wake=arc(p(wristX*.53,-91),p(tipX*.63,-293),p(tipX+98,-207),end,
                .12+.24*stroke,.68+.32*stroke,28);
            taper(wake,u=>sin(PI*u)*6.8,'#a4a8c9',.36*flick,true);
            brush(wake,4,pale,.84*flick,seed,.65);
            const prev=wake.map(([x,y],i)=>[x+side*9,y+17*cos(i*.11)]);
            line(prev,1.15,jade,.46*flick,true);
            const [x,y]=end;
            refract([[x-side*103,y-94],[x+side*24,y-54],[x+side*32,y],
                [x-side*99,y-63]],side*8*flick,6*flick,.81*flick);
        }
        // 翼膜上缘用整段剪影保证力量。下缘由十根有独立滞后的飞翎切开负形。
        const elbow=p(wristX*.83,wristY+61-19*fold);
        poly(verts.concat([p(tipX*.67,tipY*.42+54-27*fold),elbow,p(62,57),A]),black,alpha);
        for(let j=9;j>=0;j--){
            const z=j/9,flex=S((t-138-7*z)/34);
            const fray=seed+71*j,drag=R(fray+2),flare=(.43+.57*open)*(1-.74*fold);
            const base=leading[4+Math.round(z*12)];
            const rootX=(base[0]-X)*side,rootY=base[1]-root;
            const length=(34+132*z)*(1-.59*fold)*(.31+.69*open);
            const dx=rootX+length*(.69+.31*z)+17*z+(R(fray)-.44)*(53+41*z)*flare;
            const dy=rootY+(75+39*(1-z)+52*flex-56*fold)*(1-.51*pow(z,4))
                +11*sin(j*3.7+t*.074)+23*flex+(drag-.49)*(59+43*z)*flare;
            const tip=p(dx,dy);
            const bend=(R(fray+1)-.5)*51*flare;
            const shaft=arc(base,p(rootX+31,rootY+3+bend),p(dx-24-bend,dy-18+28*z),tip);
            const spread=(17+13*z+R(seed+j)*11)*(1-.43*fold)*(.41+.59*open);
            taper(shaft,u=>spread*pow(1-u,.74)*(.63+.64*sin(u*PI)),black,alpha);
            line(shaft.slice(6),1.1,j%4===0?'#927ba4':'#554270',
                (.24+.24*z)*alpha,true);
            // 飞翎之间的墨被拉成细丝。外侧的翎锋先裂开，下面的两缕墨仍在回流。
            const [x,y]=tip;
            if(j%3!==1){
                const reach=(19+34*drag)*flare;
                const rip=arc(shaft[7],shaft[10],[x-side*19,y+13],
                    [x+side*reach,y+reach*(.21+.62*(1-z))]);
                taper(rip,u=>(1-u)*(7+3*sin(u*13+t*.11)),black,alpha);
                brush(rip.slice(6),4,black,alpha,fray,.58);
            }
            if(j===2||j===5||j===8){
                const length=(34+47*R(fray+9))*(1-.91*fold);
                const leak=arc(shaft[6],[x-side*47,y+length*.31],
                    [x+side*(31+16*sin(t*.083+j)),y+length*.47],
                    [x-side*29,y+length]);
                taper(leak,u=>pow(1-u,.84)*(10+6*cos(u*10-t*.13)),black,alpha*flare);
                const tail=leak.slice(5).map(([X,Y],i)=>[X+side*(10-i*.48),Y-8]);
                line(tail,1.28,black,alpha*flare);
                line(leak.slice(8,14),.86,rim,.65*alpha*flare,true);
            }
        }
        line(verts,1.65,'#a388ca',alpha*.66,true);
        line(long.slice(7),1.05,pale,.78*alpha,true);
        const spur=arc(D,p(wristX-3,wristY-28),p(wristX+14,wristY-41),p(wristX+33,wristY-51));
        taper(spur,u=>(1-u)*12,black,alpha);
        line(spur,.83,'#af94c6',alpha*.76,true);
    }
    if(back){
        g.save();g.globalAlpha*=presence;
        wing(-1);wing(1);g.restore();
        const shadeHeight=Y-root;
        if(body>.01&&rest<1){
            for(let j=0;j<7;j++){
                const k=39+j*61,d=(R(k)-.5)*267;
                const pts=arc([X+d,Y],[X+d*.34,Y-shadeHeight*.14],[X-d*.23,root+28],[X,root]);
                taper(pts,u=>(9+26*R(k+1))*(.29+sin(PI*u)),black,body*(1-rest)*presence);
            }
        }
    }
    if(!back&&body>.01){
        const gaze=E((t-86)/5)*(1-.87*W(t,224,232,4,4));
        g.save();g.globalAlpha*=presence;g.beginPath();g.rect(310,0,570,Y+6);g.clip();
        for(const s of [-1,1]){
            const p=(x,y)=>[X+s*x*size,eyeY+y*size];
            const end=Y-4-(1-drop)*rise*85;
            const foot=[X+s*(45+21*drop-18*rest),end];
            const knee=[X+s*(57+19*drop-16*rest),end-41+12*drop];
            const thigh=arc(p(22,47),p(48,43),[knee[0]+s*13,knee[1]],knee);
            taper(thigh,u=>12+6*sin(u*PI),black,body);
            taper([knee,[foot[0]-s*18,end-15],foot],u=>11-6*u,black,body);
            line(thigh.slice(3,14),1.6,rim,.54*body,true);
            for(let j=0;j<3;j++){
                const claw=arc(foot,[foot[0]+s*5,end-8],[foot[0]+s*(16+j*6),end-9],
                    [foot[0]+s*(14+j*8),end+3-j*2]);
                taper(claw,u=>4.6*(1-u),black,body);
                line(claw.slice(9),1.16,'#c2bbb9',body*.75,true);
            }
            poly([p(-3,-33),p(13,-23+5*s),p(17,8),p(29,39),p(20,71),
                p(9,82),p(0,96),p(-8,57)],black,body);
            const horn=arc(p(8,-13),p(28,-38),p(27,-57+17*s),p(41+9*rise-10*s,-105+21*rest+16*s));
            taper(horn,u=>8*pow(1-u,.94),black,body);
            line(horn.slice(5),.94,rim,.52*body,true);
            for(let j=0;j<4;j++){
                const quill=arc(p(3,27+j*8),p(21,26+j*11),p(37,19+j*15),
                    p(53-j*7+3*sin(t*.12+j),13+4*s+j*19));
                taper(quill,u=>12*(1-u),j===0?dark:black,body);
                line(quill.slice(4),1.1,'#514065',.77*body,true);
            }
            // 光只从无面轮廓上斜切一丝，两侧留出高差，亮部随视线游移。
            const slit=arc(p(3,2+2*s),p(8,2),p(12,-3),p(20,-7+2*s));
            const [x,y]=p(11,-2);
            const wake=W(t,85,112,4,18);
            glow(x,y,19*size,4.7,jade,gaze*(.38+.32*wake),-.41*s);
            taper(slit,u=>sin(PI*u)*(.82+.44*wake),jade,gaze,true);
            line(slit.slice(4,12),.68,pale,gaze*.86,true);
            if(wake>.01)line([p(9,0),p(22,-7),p(39,-9)],.77,jade,wake*.64,true);
        }
        g.restore();
        // 触地压住三帧，第三帧后爪痕向前撕开，根部先崩断。
        if(h>=0&&h<23){
            const release=E((h-2)/8),tear=S((h-3)/14);
            const bite=.47+.034*min(2,h)+.46*release,hold=W(h,-1,23,1,14);
            for(const s of [-1,1]){
                glow(X+s*(74+69*release),Y+16,147,37,'#593985',hold*.79);
                for(let j=0;j<3;j++){
                    const x=X+s*(45+j*13);
                    const pts=arc([x,Y-6],[x+s*35,Y+22],[x+s*97,Y+34],
                        [x+s*(124+64*j),Y+99-j*23],tear*.97,bite);
                    brush(pts,19-j*2,black,hold,94+j,.42);
                    taper(pts,u=>sin(u*PI)*(6-j),'#8751cc',hold,true);
                    beam(pts.slice(1,16),2.5,jade,hold,6);
                    const [a,b]=pts[15];
                    if(release>.01)brush([[a,b],[a+s*9,b-5],[a+s*(11+36*release),b-27*release]],
                        5,black,hold*release,78+j,.46);
                }
            }
        }
    }
    // 翼尖碎落，羽片绕羽轴各自翻面，末端受阻比根部略迟。
    for(let j=0;j<41;j++){
        if((j%3===0)!==back)continue;
        const k=47*j+707,s=j%2===1?1:-1;
        const born=j<8?124+R(k)*26:166+R(k)*8;
        const q=(t-born)/(37+49*R(k+2));
        if(q<=0||q>=1)continue;
        const a=W(q,0,1,.09,.33);
        const d=R(k+5),dx=s*(104+247*d);
        const x=X+dx*(.87-.61*fold*(1-q))+s*E(q)*(58+111*R(k+4))+19*sin(k+q*7);
        const y=(j<8?229:453)-d*97+q*q*(161+R(k+1)*108)-77*sin(PI*q);
        const angle=s*(q*5+k+.26*sin(t*.07)),r=12+26*R(k+3);
        const vx=r*cos(angle),vy=r*sin(angle);
        const path=arc([x-vx*.43,y-vy*.43],[x,y],[x+vx*.71+vy*.29,y+vy*.71-vx*.29],
            [x+vx,y+vy],0,1,8);
        taper(path,u=>r*.19*sin(PI*u)*(.73+.35*cos(q*17+k)),black,a);
        line(path,.82,rim,a*.74,true);
    }
}
