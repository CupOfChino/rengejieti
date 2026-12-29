// 失神与劫难。时间停顿由剧场统一处理，两次调用之间不保留状态。
function Eclipse(P,layer){
    const {g,f,b,R,S,E,W,pos,line,beam,glow,poly,brush,shade,refract}=P;
    const {sin,cos,PI,pow,min,max,sqrt,acos}=Math;
    const ink='#06030a', red='#df1330', rust='#8e1020', wine='#3b0b19';
    const gold='#ff7678', pearl='#fff1df', silver='#f2e9e8';
    const back=layer<0, victims=[[850,436],[1080,429]];
    if(f<=0||f>=426)return;

    // 沿一条折线切出具有变化宽度的实心刀口。左右轮廓可分别开裂。
    function stroke(points,widths,color,alpha,add=false){
        if(alpha<.003||points.length<2)return;
        const l=[],r=[];
        for(let i=0;i<points.length;i++){
            const [x,y]=points[i],a=points[max(0,i-1)],c=points[min(i+1,points.length-1)];
            const dx=c[0]-a[0],dy=c[1]-a[1],k=widths[i]/max(.001,sqrt(dx*dx+dy*dy));
            l.push([x-dy*k,y+dx*k]);r.push([x+dy*k,y-dx*k]);
        }
        poly(l.concat(r.reverse()),color,alpha,add);
    }
    function thread(ax,ay,bx,by,cx,cy,dx,dy,lo,hi,steps){
        const pts=[];
        for(let j=0;j<=steps;j++){
            const u=lo+(hi-lo)*j/steps,v=1-u;
            pts.push([v*v*v*ax+3*v*v*u*bx+3*v*u*u*cx+u*u*u*dx,
                      v*v*v*ay+3*v*v*u*by+3*v*u*u*cy+u*u*u*dy]);
        }
        return pts;
    }
    // 天空与地面分区压暗。保留教堂的建筑轮廓和人物逆光。
    function wash(y1,y2,stops,a){
        if(a<.003)return;
        g.save();
        g.globalAlpha*=a;
        const gradient=g.createLinearGradient(0,y1,0,y2);
        for(const [at,col] of stops)gradient.addColorStop(at,col);
        g.fillStyle=gradient;g.fillRect(0,0,1280,720);
        g.restore();
    }
    const phase=f===180?(P.phase||0):0,flash=f===180&&phase===0;
    const clock=f+phase*.26,shock=b+phase*.26;
    const pulse=phase===1? .89:phase===2? .66:phase===3? .83:.76;
    const hush=W(f,0,422,17,114),totality=W(f,103,399,62,105);
    const blow=W(b,-1.2,11,1.2,11),quiet=W(b,-16,0,10,3);
    if(flash){
        if(back)shade(1,'#000000');
    }else if(back){
        shade(.48*hush+.09*totality+.08*quiet,'#070410');
        wash(0,670,[[0,'rgba(5,2,12,.19)'],[.57,'rgba(11,4,14,.06)'],
            [1,'rgba(2,2,7,.94)']],hush);
        wash(0,692,[[0,'#04020d'],[.36,'#260728'],[.62,'#4b071e'],[1,'#0d0316']],
            totality*.48);
    }else{
        shade(.10*hush+.08*quiet,'#050207');
        wash(450,725,[[0,'rgba(5,2,10,0)'],[1,'rgba(4,2,9,.92)']],hush);
        if(totality>.003){
            wash(15,710,[[0,'#170522'],[.6,'#610920'],[1,'#0e071b']],.092*totality);
            // 相机中央留出明度，边缘深紫色雾层随蚀口呼吸。
            g.save();
            g.translate(655+13*sin(f*.035),367);
            g.scale(1.7,1);
            const fog=g.createRadialGradient(0,0,154,0,0,532+13*cos(f*.057));
            fog.addColorStop(0,'rgba(30,2,23,0)');
            fog.addColorStop(.41,'rgba(23,3,29,.19)');
            fog.addColorStop(.71,'rgba(7,1,12,.73)');
            fog.addColorStop(1,'rgba(0,0,4,1)');
            g.globalAlpha*=totality;
            g.fillStyle=fog;g.fillRect(-480,-460,960,930);g.restore();
            for(const s of [-1,1]){
                for(let i=0;i<5;i++){
                    const x=640+s*(663+24*sin(i*11+.035*f));
                    glow(x,45+154*i,186+41*sin(f*.049+i),165,'#07010c',.44*totality,0,false);
                }
            }
        }
    }

    // 第一幕。掌中先抽出细线刺向祭品，胸口沿斜向裂开，最后十余帧才加速升空。
    function offering(){
        const x=445,y=427;
        const nick=W(f,21,118,8,19),tension=S((f-27)/51),pull=pos((f-59)/38);
        const jerk=pow(pull,4),snap=W(f,91,108,6,10),out=E((f-97)/17);
        const sx=x+3*sin(.28*f)*tension,sy=y-(18*pull+20*pull*pull+368*jerk);
        const strand=W(f,5,77,13,19);
        if(back){
            glow(x,415,207,246,wine,.78*nick,-.3);
            glow(x,413,112,157,rust,.39*nick,.22);
            glow(x,487,121,28,'#a0182d',nick*.4,-.07);
            glow(290,375,48,30,red,.5*strand,-.25);
            // 背光收成向上的窄束，底端与祭品接触。
            if(pull>0&&f<110){
                const r=20+pull*34;
                poly([[x-r,sy],[x-6,y],[x+5,y],[x+r,sy]],'#b62c3c',.13*pull*nick,true);
                glow(x,sy,29,99,red,.41*pull*nick,.04);
            }
            return;
        }
        if(strand>.001){
            const end=E((f-7)/22),start=S((f-43)/31);
            if(end>start){
                const points=thread(290,376,327,340+13*sin(f*.11),369,451-24*tension,
                    x,y,start,end,17);
                line(points,4.7,ink,.77*strand);
                beam(points,1.05,red,strand,5);
                const head=points[points.length-1];
                glow(head[0],head[1],9,6,pearl,strand*.95);
            }
        }
        if(nick>.002){
            // 祭品胸前的苍白裂芒不是十字星，线头逐一生长再往裂口收拢。
            const tear=E((f-21)/23)*(1-out),width=(1.3+tension*3.5+7*snap)*(1-out);
            const cut=[[x-17*tear,y+26*tear],[x-4*tear,y+11*tear],[x-2*tear,y+3*tear],
                [x+5*tear,y-4*tear],[x+6*tear,y-11*tear],[x+13*tear,y-23*tear]];
            brush(cut,8+width*2,ink,nick,191,.22);
            stroke(cut,[0,width*.56,width,.51*width,.24*width,0],red,nick);
            beam(cut,1.25+snap*1.6,silver,nick,5+3*snap);
            for(let i=0;i<5;i++){
                const k=61+i*9,s=i%2===0?-1:1,life=W(f,25+i*4,108-i,14,13);
                if(life<.01)continue;
                let a=x+s*3,h=y+14*(R(k)-.5);
                const pts=[[a,h]];
                for(let j=1;j<5;j++){
                    const q=E((f-25-i*4-j*2)/11);
                    a+=s*(4+9*R(k+j))*q;h+=(R(k+j+4)-.64)*21*q;
                    pts.push([a,h]);
                }
                line(pts,2.6,ink,life);
                stroke(pts,[1.1,1.5,.7,.45,0],i===2?silver:red,life);
            }
            glow(x,y,31+29*snap,12+8*snap,red,.86*nick,-1.04);
            glow(x,y,6+11*snap,4+3*snap,silver,nick,-1.04);
        }

        const lift=W(f,56,115,13,12);
        if(lift<.001)return;
        // 各股魂丝有不同的阻尼。根部先绞紧，顶端扯直，断口紧随其后。
        const H=max(1,y-sy),lower=y-(H+47)*out,upper=sy-92*S((f-97)/11);
        if(upper<lower){
            for(let j=-1;j<=1;j++){
                const pts=[],widths=[];
                for(let i=0;i<=31;i++){
                    const q=i/31,depth=sin(PI*q),a=5*q+.117*f;
                    const r=(7+12*pull)*(1-.61*jerk);
                    const dx=j*r*cos(a+j*.84)*depth+(.31*sin(a*2)+.41*cos(9*q-f*.19))*depth*r;
                    pts.push([x+(sx-x)*q+dx,lower+(upper-lower)*q]);
                    widths.push((.37+3.5*pow(depth,1.65))*(.53+.42*cos(a*2+j)));
                }
                if(j===0){
                    stroke(pts,widths.map(v=>v*2.4),wine,lift);
                    stroke(pts,widths,red,lift);
                    beam(pts,1.6,silver,lift,7);
                }else line(pts,1+j*.3,j===1?'#ff9d94':red,lift*.9,true);
            }
            // 贯顶那一小段是被拽出的亮白梭形，不是一个悬停光球。
            const length=min(72,H*.32+5),w=2+3.8*pull+snap*2;
            poly([[sx,upper-15],[sx+w,upper+6],[sx+1,upper+length],
                [sx-1,upper+length*.57],[sx-w,upper+14]],pearl,lift,true);
            glow(sx,upper+7,13,36+snap*41,red,lift);
            for(let j=0;j<7;j++){
                const q=pos((f-68-15*R(j+39))/19),a=sin(q*PI);
                const X=x+(R(j+4)-.5)*(46-26*q),Y=lower-(lower-upper)*q;
                line([[X,Y],[X+2*a,Y+2+q*18]],.65,j%3===0?silver:red,a*lift,true);
            }
        }
        if(snap>.01){
            const points=[[x-3,428],[x-4,308],[x+3,102],[x,0]];
            beam(points,1.4,pearl,snap,11);
            brush([[404,12],[446,19],[548,8]],5,silver,snap,299,.57);
            if(f>=95&&f<103)
                refract([[420,398],[465,382],[456,404],[416,419]],5*snap,-5*snap,.8);
        }
    }
    if(f<121)offering();
    if(f<103)return;

    // 第二幕。天穹的两道切边沿同一段球面分离。上边越出画幅后，黑蚀进入全食。
    const mouth=pos((f-108)/58),closing=S((f-249)/150);
    const descent=S(mouth)*.72+E(mouth)*.28;
    const sink=E((f-167)/12)*(1-E(max(0,b)/31));
    const cx=929+17*descent+11*sin(.012*(f-122))*totality-28*closing;
    const radius=353+8*sin(.02*f)+10*sink;
    const bottom=45+222*descent+14*sink-191*closing+9*sin((f-173)*.047)*S(b/30);
    const cy=bottom-radius;
    const half=acos(-cy/radius);
    const open=E((f-108)/42)*(1-S((f-343)/61));
    const v=W(f,106,411,15,36),depth=(1.44*descent+.016)*(1-S((f-288)/109));
    const start=half*(-1+.96*S((f-332)/73));
    const end=start+2*half*open;
    const onArc=(a,dr=0)=>[cx+(radius+dr)*sin(a),cy+(radius+dr)*cos(a)];
    function rimY(x){
        const r=radius*radius-(x-cx)*(x-cx);
        return cy+sqrt(max(0,r));
    }
    // 黑蚀中渗出的烟先翻边，散开时被地面压扁，内部始终有未散尽的墨心。
    function soot(x,y,rx,ry,seed,a,shear=0){
        if(a<.01||rx<.5||ry<.5)return;
        const rim=[],core=[];
        for(let j=0;j<24;j++){
            const u=PI*j/12,dx=cos(u),dy=sin(u);
            const r=.84+.16*sin(3*u+seed+.046*clock)+.12*sin(6*u+seed-.072*clock)
                +.07*cos(9*u+seed+.105*clock);
            rim.push([x+dx*r*rx+dy*shear,y+dy*r*ry]);
            core.push([x+dx*r*.74*rx+dy*shear*.7,y+dy*r*.67*ry]);
        }
        glow(x,y,rx*1.55,ry*1.51,'#08030c',a*.94,0,false);
        poly(rim,'#10050f',a*.48);
        poly(core,'#010003',a*.61);
        P.vapor(x,y,rx*1.72,ry*1.58,clock,seed,a*.84,.008*shear,true);
    }
    function eclipse(){
        if(f<108||end-start<.0001)return;
        const after=E(max(0,b)/20);
        const light=v*(.55+.42*descent+.22*sink-.07*after);
        const lower=[],upper=[],slag=[],widths=[],ash=[];
        const flow=open*descent*(1+.14*sink);
        const rip=(a)=>.44*sin(a*11+clock*.063)+.28*sin(a*19-clock*.048)
            +.16*cos(a*41+clock*.071)+.11*sin(77*a-clock*.16);
        // 尽量保持黑蚀的大弧，在暗面外侧叠三层渗漏。外圈黑烟最慢，炽热断层最快。
        for(let i=0;i<=188;i++){
            const q=i/188,a=start+(end-start)*q,h=pow(sin(PI*q),.48);
            const r=rip(a),rough=2.1*sin(96*a+.22*clock)+1.4*cos(145*a-.19*clock);
            const drip=flow*h;
            const pool=(11+31*r+rough)*drip;
            const [x,y]=onArc(a,pool*.28);
            lower.push([x,y]);
            upper.push([x,y-depth*h*max(34,bottom+14)]);
            slag.push(onArc(a,pool*.64+(.9+rough)*drip));
            ash.push(onArc(a,pool+15*drip));
            widths.push((3.2+3.6*r+.39*rough)*drip);
        }
        if(flash){
            // 反白帧只剩蚀口的断齿、雷、地面断层。
            line(lower,2.4,'#ffffff',.99);
            stroke(slag,widths.map(w=>max(.2,w*.69)),'#ffffff',.75);
            return;
        }
        if(open>.08){
            g.save();
            g.globalAlpha*=light*open*open;
            g.beginPath();
            g.moveTo(cx,cy);
            g.arc(cx,cy,radius+218,PI*.5-end,PI*.5-start);
            g.closePath();
            g.clip();
            const corona=g.createRadialGradient(cx,cy,radius-27,cx,cy,radius+217);
            corona.addColorStop(0,'rgba(73,0,20,0)');
            corona.addColorStop(.14,'rgba(231,4,22,.92)');
            corona.addColorStop(.27,'rgba(153,6,31,.81)');
            corona.addColorStop(.52,'rgba(75,6,36,.52)');
            corona.addColorStop(1,'rgba(39,3,27,0)');
            g.fillStyle=corona;
            g.fillRect(cx-radius-220,0,2*radius+440,bottom+220);
            g.restore();
        }
        // 暗红的日珥从不同深度喷出。相邻峰谷会随渗出的黑气偏折。
        for(let i=0;i<41;i++){
            const k=701+i*13,q=(i+.81*R(k))/41,a=start+q*(end-start);
            const life=(R(k+3)+(clock-108)*(.006+.012*R(k+6)))%1;
            const strength=sin(life*PI)*light*flow;
            if(strength<.04)continue;
            const height=(25+83*pow(R(k+5),2))*sin(PI*life)*(1+sink*.31);
            const [X,Y]=onArc(a,4),s=(R(k+4)-.5)*height,pts=[],w=[];
            for(let j=0;j<=10;j++){
                const u=j/10,m=sqrt(1-u);
                const drift=s*u+u*(11*sin(u*6+.083*clock+k)+6*cos(u*13-.16*clock+k));
                pts.push([X+drift+sin(a)*u*height*.49,Y+u*height*(.63+.37*cos(a))]);
                w.push(m*(4+R(k+1)*14)*(1+.52*sin(13*u+clock*.12+k)));
            }
            stroke(pts,w,'#710315',strength);
            stroke(pts,w.map(t=>t*.46),'#d40a1e',strength*.91,true);
            if(i%3===0)line(pts.slice(1,8),1.38,'#fb2631',strength,true);
        }
        stroke(ash,widths.map(r=>max(.1,r*4.3)),rust,light*.81,true);
        for(let i=0;i<28;i++){
            const k=819+i*19,a=start+((i+.28+.43*R(k))/28)*(end-start);
            const life=.5+.5*sin(.058*clock+k);
            const [x,y]=onArc(a,(5+18*life+22*rip(a))*flow);
            const h=(19+34*R(k+1))*flow;
            soot(x,y,17+25*R(k+3),h*(.76+.63*life),k,.87*flow,10*sin(.061*clock+k));
        }
        poly(lower.concat(upper.slice().reverse()),'#000000',min(1,open*6));
        if(depth<1.08)line(upper,.94,rust,light*.85,true);
        stroke(slag,widths.map(w=>max(.1,w)),red,.65*v,true);
        line(lower,1.35+sink,'#d41327',v*.84,true);
        // 墨脊不闭合为卷纹，向下沉积、扭动、撕碎，间断遮断日珥。
        // 日珥透过烟层断续漏光，涡流在外缘一侧发亮。
        for(let i=0;i<21;i++){
            const seed=1043+i*47;
            const t=(clock*(.004+.007*R(seed)) + R(seed+1))%1;
            const u=(i+.32+.25*sin(5*t+seed))/21,angle=start+u*(end-start);
            const w=36+37*R(seed+2),k=flow*pow(sin(PI*t),.67);
            const [x,y]=onArc(angle,(41*t+9)*flow);
            glow(x,y+22,w*1.2,55,'#a10f19',light*k*.67,-angle);
            P.vapor(x,y,w,52+45*t,clock,seed,k*.92,.13-angle);
            P.vapor(x-12,y-16,w*1.36,57+17*t,-clock*.82,seed+1,k*.88,-angle,true);
            const base=onArc(angle,1),h=24+47*R(seed+7);
            const flame=thread(base[0],base[1],x-11,y+32,x+16,y+18,x+sin(.08*clock+seed)*26,y+h*t,0,1,11);
            stroke(flame,flame.map((_,j)=>(1-j/11)*(2+5*sin(.09*clock+j*.38+seed)**2)),'#e40c28',k*light*.86,true);
        }
        for(let j=0;j<24;j++){
            const k=913+j*37;
            const q=(j+.21+.74*R(k))/24,a=start+q*(end-start);
            const life=(R(k+1)+clock*(.0031+.0048*R(k+7)))%1;
            const strength=sin(PI*life)*flow;
            if(strength<.045)continue;
            const [X,Y]=onArc(a,-10*flow);
            const h=(47+102*pow(R(k+2),2))*strength;
            const pts=[],w=[];
            for(let i=0;i<=14;i++){
                const u=i/14;
                const twist=(sin(k+.067*clock-8*u)*14+cos(k-.053*clock+u*11)*7)*u;
                pts.push([X+u*(sin(a)*25+39*(R(k+8)-.5))+twist,Y+h*u]);
                w.push((8+18*R(k+4))*pow(1-u,.86)*(.89+.33*sin(12*u+k+.11*clock)));
            }
            stroke(pts,w,'#000002',min(1,strength*1.73));
            if(j%2===0){
                const ember=pts.map(([x,y],n)=>[x+w[n]*.81,y-1]);
                stroke(ember,w.map(d=>d*.13),'#b30926',strength*.87,true);
            }
            if(j%3===1)stroke(pts.slice(8),w.slice(8).map(r=>r*.22),wine,strength*.87);
        }
    }

    // 第一幕被抽走的光贯通顶部；随着视线移向敌阵，亮线只在末梢存留。
    if(back){
        const race=W(f,103,131,4,12);
        if(race>.01){
            const [x,y]=onArc(start);
            const pts=thread(445,20,536,7,653,37,x,y,S((f-112)/18),E((f-103)/10),23);
            brush(pts,7,ink,race,171,.25);
            beam(pts,1.23,'#ffb78e',race,5);
        }
        if(!flash){
            wash(0,655,[[0,'#0b020d'],[.49,'#68031b'],[.81,'#a0091c'],[1,'#180411']],pulse*blow);
            const flare=W(b,-6,40,6,37);
            if(flare>.01)glow(968,457,524,390,red,.7*flare);
            for(const [x,y] of victims){
                const a=W(f,138,330,38,135),mark=W(f,151,214,27,30);
                glow(x,y+111,194,43,'#a70a1b',a*.5);
                glow(x,y+112,116,5+17*flare,red,mark*.8);
                glow(x,y-86,26+119*flare,216+81*flare,'#f61e2b',.19*mark+.7*flare);
                // 台阶仅在受光的棱面上留断续的纵向反射。
                for(let j=0;j<16;j++){
                    const k=x+j*17,h=R(k),t=R(k+1)*2-1;
                    const X=x+t*(47+93*h),Y=y+114+h*137;
                    const w=(1+R(k+3)*31)*(.35+.65*flare);
                    stroke([[X-w,Y+1],[X,Y],[X+w*.6,Y-1]],
                        [0,(.4+R(k+4)*3)*(1-h),0],j%3===1?'#f03742':red,
                        (.2*a+.72*flare)*(1-h*.63),true);
                }
            }
        }
        eclipse();
        if(!flash&&f>137&&f<310){
            const force=W(f,137,310,29,81);
            for(const s of [-1,1]){
                const x=cx+187*s,y=rimY(x)+15*sin(clock*.12+s);
                refract([[x-65,y+s*22],[x+48,y-s*17],[x+42,y-s*21+10],[x-66,y+s*19+27]],
                    5*sin(clock*.19+s),6*cos(clock*.13-s),.64*force);
            }
        }
    }

    // 断层局部错位，角色轮廓仅在墨柱两侧撕裂。
    function fracture(x,y,side){
        const force=W(b,-1,18,1,17);
        if(force<.01)return;
        for(let j=0;j<3;j++){
            const s=side*(j===1?-1:1),h=y-101+j*81;
            const tilt=s*(j===0?-28:23)+phase*1.65,dx=x+s*99;
            refract([[x,h],[dx,h+tilt],[dx+17*s,h+tilt+9],[x,h+32]],
                s*(18-3*j-phase)*force,(-7+phase)*force,.96*force);
        }
    }

    // 雷根上方先渗出一团向内塌陷的黑气，起雷后沿断口喷溅。
    function omen(x,y,side){
        const tension=W(f,145,222,33,38);
        if(tension<.001||flash)return;
        const heat=W(b,-12,20,11,19);
        const length=12+tension*25+37*heat;
        glow(x,y+12,49+27*heat,41+16*heat,red,tension*.87);
        // 两处积墨顺着烟流接触雷根，形状与落点各自分开。
        const seed=side>0?651:863;
        for(let i=0;i<4;i++){
            const n=seed+i*37,swell=sin(clock*.09+n);
            const X=x+42*(R(n+7)-.5)+swell*9,Y=y+length*.32*(1+.81*R(n));
            P.vapor(X,Y,36+27*R(n+1),32+25*R(n+6),clock,n,tension,.3*swell);
            if(i===1||i===3)continue;
            const pts=[],w=[];
            for(let j=0;j<10;j++){
                const q=j/9;
                pts.push([X+17*swell*q+sin(q*9+.127*clock+n)*6+(R(j+n+5)-.5)*7,
                    y-8+q*(length+8)*(i?.72:1.12)]);
                w.push((1-q)**.75*(5+10*R(n+j))*(.93+.16*cos(clock*.16+n+j)));
            }
            stroke(pts,w,'#09030a',tension);
            const lip=pts.map(([a,b],j)=>[a+w[j]*.78*side,b]);
            stroke(lip,w.map(r=>r*.19),'#c20821',tension*.95,true);
        }
    }

    // 闪电撕开烟柱。灰雾向外鼓起，与刃口之间留出一道血红背光。
    function thunderSmoke(x,top,foot,k){
        if(flash||b<=-5||b>98)return;
        const travel=pow(pos((shock+6)/6),1.74);
        for(let j=0;j<15;j++){
            const n=k+j*39,u=(j+.83*R(n))/15;
            if(u>travel)continue;
            const t=pos((shock+5-5*u)/(51+42*R(n+1)));
            const a=W(t,0,1,.1,.55)*(.65+.31*R(n+2));
            const dir=j%2===1?-1:1;
            const X=x+dir*(17+E(t)*66)+17*sin(n+t*7);
            const Y=top+(foot-top)*u+min(foot-top-u*(foot-top),t*t*178);
            const w=(16+27*R(n+6))*(.77+t);
            glow(X,Y,1.78*w,w*2.02,'#960620',a*.27);
            soot(X,Y,w,w*(1.71-t),n,a,15*sin(n+7*t));
        }
    }

    // 每个折点记录横移、贯穿深度、笔锋半宽。主笔穿胸，岔笔沿肩背翻出；
    // 刃口按深度揭开，折点不会随劈落被纵向拉伸。
    function strike(x,y,foot,side,k){
        if(b<=-6||b>=37)return;
        const cut=1.075*pow(pos((b+6)/6),1.74);
        const retract=1.08*pow(pos((b-4)/33),1.23);
        const pressure=(.88*(1-E(shock/24))+.12*(1-S(shock/37)))*(phase===2? .91:1);
        const strength=W(b,-6,37,2,16);
        const hit=W(b,-3,19,3,18);
        const H=foot-y;
        const paths=side<0?[
            [[84,-.035,0],[73,.082,19],[43,.215,7],[61,.206,15],
             [29,.398,21],[4,.486,5],[21,.47,11],[-8,.606,16],
             [-31,.713,6],[-16,.709,9],[-48,.93,12],[-61,1.069,0]],
            [[49,.193,6],[2,.246,8],[-38,.387,2],[-42,.365,5],
             [-74,.436,2],[-109,.587,0]],
            [[27,.404,4],[45,.518,9],[44,.573,1],[58,.586,5],
             [65,.75,2],[101,.866,0]],
            [[-23,.681,5],[-77,.777,6],[-91,.888,1],[-133,.962,0]]
        ]:[
            [[-59,-.031,0],[-29,.104,11],[-38,.117,5],[-2,.284,14],
             [-26,.247,9],[-14,.413,5],[9,.542,20],[36,.589,7],
             [13,.601,14],[44,.846,10],[37,.875,5],[55,1.055,0]],
            [[-32,.107,3],[24,.151,6],[39,.229,1],[65,.25,5],
             [54,.271,3],[119,.48,0]],
            [[-11,.418,5],[-55,.559,8],[-54,.616,3],[-86,.687,5],
             [-82,.803,1],[-105,.883,0]],
            [[33,.589,4],[75,.647,10],[94,.762,3],[138,.83,0]]
        ];
        if(!flash&&blow>.001)glow(x,(y+foot)/2,65,208,'#f70c24',pulse*blow,-side*.09);
        for(let n=3;n>=0;n--){
            const fork=n!==0,life=fork?W(b,-6,14+n*3,4,14):strength;
            if(life<.01)continue;
            const low=retract+(fork?S(b/22)*.47:0),high=cut-(fork ? .026 : 0);
            const left=[],right=[],spine=[],widths=[];
            const nodes=paths[n];
            const addPoint=(dx,q,w,j)=>{
                const front=pos((high-q)*19),tail=pos((q-low+.04)*18);
                const sweep=fork?side*(n===2?-1:1)*E(b/18)*29:0;
                const r=(R(k+41*j+12*n)-.5)*4;
                // 扣掉由蚀边连到落脚点的斜率，保留墨雷自身的参差折角。
                const lean=side<0?(-68+115*q):(46-86*q);
                const X=x+dx+lean+sweep+sin(shock*.17+r)*E(shock/12)*7+r+(phase?sin(r+phase)*1.9:0);
                const Y=y+q*H;
                const size=w*pressure*front*tail*(fork?.92:1.13);
                left.push([X-size*(.69+.61*R(k+16*j)),Y]);
                right.push([X+size*(.71+.53*R(k+7*j)),Y]);
                spine.push([X,Y]);widths.push(size);
            };
            for(let i=1;i<nodes.length;i++){
                const [X,q,r]=nodes[i-1],[X2,t,s]=nodes[i];
                if(max(q,t)<low||min(q,t)>high)continue;
                const from=pos(((q<t?low:high)-q)/(t-q));
                const to=pos(((q<t?high:low)-q)/(t-q));
                if(from>=to)continue;
                if(spine.length===0)addPoint(X+(X2-X)*from,q+(t-q)*from,r+(s-r)*from,i*3-3);
                for(let j=1;j<=3;j++){
                    const u=from+(to-from)*j/3;
                    const fray=j===3?1:.58+.73*R(k+n*91+i*7+j);
                    addPoint(X+(X2-X)*u,q+(t-q)*u,(r+(s-r)*u)*fray,i*3-3+j);
                }
            }
            if(spine.length<2)continue;
            if(flash){
                poly(left.concat(right.slice().reverse()),'#ffffff',1);
                for(const edge of [left,right])line(edge,fork?1.3:2.6,'#ffffff');
                continue;
            }
            for(const s of [-1,1]){
                const edge=s===-1?left:right;
                const rim=edge.map(([X,Y],i)=>[X+s*pressure*(1+5*R(k+i*3+s)),Y]);
                stroke(rim,widths.map(w=>w*.69+1.5),red,hit*.69,true);
                if(fork)line(edge,2.65,red,life*.95,true);
                else beam(edge,1.3+pressure*4.6,red,life,10);
                const accent=edge.map(([X,Y])=>[X+s*(.56+1.48*pressure),Y]);
                for(let j=1;j<accent.length-1;j+=7){
                    const bright=(j%2===1)===(s===side);
                    const chip=accent.slice(j,j+(bright?6:3));
                    line(chip,fork?1.05:2.3,bright?'#ffad9f':'#fd2337',life,true);
                }
            }
            poly(left.concat(right.slice().reverse()),'#010003',life);
            for(let j=1;j<spine.length-4;j+=9){
                const s=(j%2===1?-1:1)*side;
                const hair=spine.slice(j,j+5).map(([X,Y],i)=>[X+s*widths[j+i]*(.23+i*.12),Y]);
                stroke(hair,[0,.7,1.1,.48,0],fork?red:'#ff6b72',hit*.78);
            }
            if(!fork&&b<0){
                const [X,Y]=spine[spine.length-1];
                glow(X,Y,14,42,red,cut,-side*.39);
            }
        }
    }

    // 冲击沿地缝传递，湿墨扇面先起，细碎的赤光稍后才脱离。
    function ground(x,y,side,k){
        if(b<0||b>=193)return;
        if(flash){
            for(const s of [-1,1]){
                const pts=[[x,y],[x+s*24,y-6],[x+s*52,y-4],[x+s*149,y-21]];
                stroke(pts,[4,7,2,0],'#ffffff',1);
                brush([[x,y+2],[x+s*41,y-29],[x+s*93,y-74]],9,'#ffffff',1,k+s,.46);
            }
            return;
        }
        const fresh=1-E(shock/30),decay=1-S((b-62)/131),reach=.46+.54*E(shock/11);
        for(const s of [-1,1]){
            const pts=[],widths=[],extent=(s===side?182:107)*reach;
            for(let i=0;i<=12;i++){
                const q=i/12,j=k+3*i+s;
                const h=(R(j)-.47)*10+q*(s===side?-8:20);
                pts.push([x+s*q*extent,y+(i===0?0:h)]);
                widths.push((1-q)*(1.6+R(j+1)*2.5+9*fresh)*decay);
            }
            stroke(pts,widths,ink,decay);
            stroke(pts,widths.map(w=>w*.34),red,decay,true);
            if(fresh>.01)line(pts,1+fresh,gold,fresh,true);
            // 墨锋拍在砖面，外侧扇开一大一小两笔，留出脚下撞击的缺口。
            if(fresh>.01){
                const push=E(shock/14),far=s===side;
                const w=s*(far?198:120)*(.57+.47*push),h=(far?71:39)*(.51+push);
                const pts=thread(x,y+3,x+w*.19,y-h*.48,x+w*.46,y-h*.25,x+w,y-h,
                    .06+.57*push,1,15);
                const widths=pts.map((_,j)=>sin(PI*j/15)*(1-j/15)*(8+5*sin(j*.7+s)));
                stroke(pts,widths,ink,fresh);
                brush(pts,far?7:4,pearl,.89*fresh,k+91*s,.68);
                line(pts.slice(2,11),1.26,gold,.91*fresh,true);
                const mist=thread(x,y+3,x+w*.17,y+2,x+w*.51,y+5,
                    x+w*1.19,y-13-h*.17,.08+.57*push,1,11);
                brush(mist,4.62,'#ff7050',fresh,k-95*s,.65);
            }
            if(b>43)continue;
            for(let j=0;j<5;j++){
                const seed=k+33*j+17*s;
                const t=pos((shock+3-4*R(seed+1))/(17+24*R(seed+3)));
                const a=1-S(t),h=E(t*2.4),tail=S((t-.19)*1.2);
                if(a<.01||h<=tail)continue;
                const w=s*(25+145*R(seed+4)),dy=24+89*R(seed+2);
                const fall=47*t*t;
                const path=thread(x,y+6,x+w*.35,y-dy*.24,x+w*.52,y-dy*.8,
                    x+w,y-dy+fall,tail,h,9);
                brush(path,4+11*R(seed+6),ink,a,seed,.51);
                line(path,j%4===1?1.35:.83,j%4===1?gold:red,a*.93,true);
            }
        }
        if(fresh>.01){
            glow(x,y,209,13,'#f51e21',fresh);
            glow(x,y-3,71,6,gold,fresh);
            brush([[x-96,y+8],[x-13,y-4],[x+99,y+4]],5,pearl,fresh,k,.67);
        }
    }

    // 湿重烟灰从雷柱上剥落，先掀起，再沿地面摊开，黑蚀闭合后仍留一层薄烟。
    function aftermath(x,y,side,k){
        if(flash||b<0||f>=424)return;
        const spread=E(shock/82),fall=S((shock-28)/154);
        const life=W(shock,0,244,18,64);
        if(back){
            glow(x,y-23,189+72*spread,112-67*fall,'#6b0a24',.83*life);
            glow(x+36*side,y-52+22*fall,236,83-45*fall,'#862134',life*.47);
            glow(x,y+3,162,15,'#340614',.41*life);
        }
        for(let i=0;i<15;i++){
            if((i%3!==0)!==back)continue;
            const n=k+i*31;
            const t=pos((shock-i*2)/(182+49*R(n+1)));
            const a=W(t,0,1,.12,.32)*life;
            if(a<.01)continue;
            const h=6+pow(1-t,1.73)*(41+115*R(n))*E(t*7.4);
            const dir=i%2===1?side:-side;
            const X=x+dir*(18+R(n+2)*131)*E(4*t)+22*sin(t*6+n);
            const Y=y-h+(R(n+4)-.44)*13;
            const w=(25+25*R(n+3))*(.61+1.18*t);
            const r=9+(1-t)*(23+28*R(n+6));
            soot(X,Y,w,r,n,a*.91,dir*12*(1-t));
            if(i%2===0){
                const pts=thread(X-dir*w,Y+r*.18,X,Y-r*.69,X+dir*w*.31,Y+r*.34,
                    X+dir*w*1.8,Y+r*.12,0,1,11);
                stroke(pts,pts.map((_,j)=>r*.29*sin(PI*j/11)),ink,a*.65);
                line(pts.slice(3,9),1.32,'#b51b32',a*.6*(1-t),true);
            }
        }
        for(let i=0;i<43;i++){
            if((i%3===0)!==back)continue;
            const n=k+193+i*19;
            const start=i<17?R(n)*9:12+R(n)*91;
            const t=(shock-start)/(54+61*R(n+6));
            if(t<=0||t>=1)continue;
            const a=sin(PI*t),dir=(2*R(n+4)-1);
            const X=x+dir*(35+139*R(n+3))*E(t*2.6)+15*t*sin(t*8+n);
            const H=i<17?(53+142*R(n+2))*4*t*(1-t):(63+133*R(n+2))*(1-t*t);
            const Y=y-H+7*R(n+5);
            const h=1+R(n+8)*3.7,w=h*(.29+.5*sin(t*7+n));
            const axis=[[X-w,Y-h],[X,Y],[X+w,Y+h]];
            stroke(axis,[0,1.51,0],ink,a);
            if(i%4!==2)line(axis,.89+R(n+9)*1.42,i%3===0?'#fb6651':red,a,true);
        }
    }

    for(let i=0;i<victims.length;i++){
        const [x,y]=victims[i],foot=y+110,side=i===0?-1:1,k=1307+2359*i;
        const source=x+(side===-1?16:-13),top=rimY(source);
        const impact=x+(side===-1?-11:10);
        if(back){
            omen(source,top,side);
            thunderSmoke(x,top,foot,k);
        }else{
            fracture(x,y,side);
            ground(impact,foot,side,k);
            strike(x,top,foot,side,k);
        }
        aftermath(x+side*26,foot,side,k);
    }

    // 收束时最后一寸光沿弧线追上缺口，留下极短的向内回弹。
    if(back&&f>346){
        const a=W(f,346,424,35,32),q=S((f-371)/52);
        const u=(start+end)*.5;
        const [x,y]=onArc(u);
        const w=(32+86*open)*(1-q);
        glow(x,y,w*2+1,5+11*a,red,.58*a,-u);
        const pts=thread(x-w,y+w*sin(u)-4,x-w*.29,y+2,x+w*.39,y+1,
            x+w,y-w*sin(u)-5,0,1,17);
        stroke(pts,pts.map((_,i)=>sin(PI*i/17)*1.82),red,a,true);
    }
}
