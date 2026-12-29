// 幻梦境与护佑。所有路径在角色坐标系中生成，透明烘焙时也可独立绘制。
function Sanctum(P,layer){
    const {g,id,f,phase,R,S,E,W,pos,line,beam,glow,poly,brush,spark,refract}=P;
    const {PI,sin,cos,pow,sqrt,min,max,hypot}=Math;
    const t=f+(phase||0),h=t-(id===33?126:56),back=layer<0;
    const X=325,Y=546,party=[[205,546],[445,539]];
    const white='#f1ffff',sky='#a6dfee',teal='#669fae',navy='#0b192e',blue='#5589de';
    const gold='#d5ac61',cream='#fff2be',coal='#1c1010';
    const impact=h===0?1:h===1? .76:.43*W(h,-4,12,4,10);
    const life=W(t,0,id===33?209:95,9,id===33?20:13);
    if(life<.001)return;
    function samples(n,sample,lo=0,hi=1){
        const points=[];
        for(let i=0;i<=n;i++)points.push(sample(lo+(hi-lo)*i/n));
        return points;
    }
    function ribbon(pts,w,col,a,add=true){
        if(a<.002||pts.length<2)return;
        const l=[],r=[];
        for(let i=0;i<pts.length;i++){
            const [x,y]=pts[i],A=pts[max(i-1,0)],B=pts[min(i+1,pts.length-1)];
            const dx=B[0]-A[0],dy=B[1]-A[1],u=i/(pts.length-1);
            const d=(typeof w==='function'?w(u):w*sin(PI*u))/max(.01,hypot(dx,dy));
            l.push([x-dy*d,y+dx*d]);r.push([x+dy*d,y-dx*d]);
        }
        poly(l.concat(r.reverse()),col,a,add);
    }
    function fog(q,time,a){
        if(a<.005)return;
        const z=q===0?1:q===1? .65:.37;
        const sign=q===1?-1:1;
        const x=sign*((time-38)*(4+3*z))+X;
        const y=Y-12-44*z;
        // 三股不同层高的卷雾以各自的速度平流，水平方向的大轮廓和细丝相互错开。
        for(let i=0;i<6;i++){
            const key=1201+i*19+q*63;
            const dx=(R(key)-.5)*265,dy=(R(key+1)-.46)*77;
            const pts=samples(38,u=>{
                const p=10*u-.057*time+key;
                return [x+dx+(u-.5)*(403+209*z),y+dy+13*sin(p)+6*cos(2*p+.11*time+key)+9*sin(7*u+key)];
            });
            const w=11+R(key+3)*22;
            ribbon(pts,u=>sin(PI*u)*w*(.91+.28*sin(12*u+key+.1*time)),'#84acb6',a*.125);
            ribbon(pts,u=>sin(PI*u)*w*.43*(.76+.32*cos(16*u+key+.12*time)),sky,a*.084);
            const mid=pts[16];
            glow(mid[0],mid[1],160,39+14*z,teal,a*.22,.08*sin(key+.085*time));
            if(i%2===0)ribbon(pts.slice(8,30),1.63,white,a*.17);
        }
    }

    // 石阵幻境。左右脚下地脉先连通，裂缝按各自的岩层方向分叉。
    if(id===33){
        const rise=W(t,3,196,38,44),lock=W(h,-4,27,4,22);
        const stones=[
            [135,502,291,66,29,-.11],[505,501,321,73,43,.096],
            [318,492,387,91,55,.047],[51,553,212,58,69,-.13],
            [591,549,244,64,79,.092],[326,567,152,47,97,-.08]
        ];
        if(back){
            glow(X,362,383,339,navy,rise*.79,0,false);
            glow(X,385,355,270,'#3965a4',rise*.41);
        }
        const arcOnGround=(u)=>[X+285*cos(u),528+46*sin(u)];
        const angle=back?PI:0;
        const arc=samples(58,u=>arcOnGround(angle+PI*u),0,E((t-4)/43));
        line(arc,4.7,navy,rise);
        beam(arc,1.21,blue,rise,8);
        for(let i=0;i<stones.length;i++){
            if((i<3)!==back)continue;
            const [x,y,H,w,delay,lean]=stones[i],k=701+i*193;
            const age=t-delay,thrust=S(age/26),press=E((age-25)/6);
            const ground=W(age,-18,183,16,47)*rise;
            if(ground<.001)continue;
            const contact=age-29;
            const q=E((age+18)/16);
            const fault=samples(18,u=>[x+(u-.51)*w*2.54,y+(R(k+Math.round(u*18))-.5)*9],0,q);
            ribbon(fault,6,navy,ground,false);
            line(fault,1.76,sky,ground,true);
            for(let j=0;j<4;j++){
                const s=j%2===0?1:-1,m=k+9*j;
                const fissure=samples(7,u=>[x+s*u*(57+R(m)*56),
                    y+(R(m+Math.round(u*7))-.5)*17+u*(j<2?-21:18)],0,q);
                ribbon(fissure,u=>4*(1-u),navy,ground,false);
                line(fissure,1.08,blue,ground,true);
            }
            if(age<=0)continue;
            const a=life*(1-S((t-167-i*2)/28));
            const height=(H+12)*thrust-12*press+W(contact,-3,7,3,7)*3;
            const shake=sin(age*1.71)*W(age,1,37,9,10)*3+impact*(i%2?1:-1)*2;
            const p=(u,v)=>[x+u*w+(H*v-H+height)*lean+shake,y-height+(1-v)*H];
            if(a>.005){
                glow(x,y-3,w*1.7,33,blue,(.29+.59*impact)*a);
                // 每座石碑从地表裁开。岩石的斜顶、折面和断口随岩芯一起上移。
                g.save();g.beginPath();g.rect(x-w*1.9,y-H-42,w*3.8,H+42);g.clip();
                const split=.47+.23*R(k);
                const face=[p(-.44,0),p(-.49,split),p(-.37,.96),p(-.14,1),
                    p(.24,.94),p(.29,.36),p(.18,0)];
                const side=[p(.18,0),p(.29,.36),p(.24,.94),p(.47,.89),p(.52,.19),p(.42,0)];
                poly(face,'#111c33',a);poly(side,'#050912',a);
                poly([p(-.37,.96),p(-.14,1),p(.29,.98),p(.47,.89),p(.24,.94)],'#405573',a);
                poly([p(-.49,split),p(-.37,.96),p(-.22,.88),p(-.38,.21)],'#263d58',a);
                poly([p(-.44,0),p(-.47,.42),p(-.06,.55),p(.18,0)],'#0b1225',a*.92);
                poly([p(-.23,.92),p(.24,.94),p(.27,.57)],'#243856',a*.69);
                line(face.slice(0,5),1.59,'#7799bf',a*.84,true);
                line(side.slice(0,4),1.24,'#324b68',a*.85,true);
                for(let j=0;j<17;j++){
                    const n=k+j*17,u=R(n)*.64-.39,v=.09+.76*R(n+1),d=.014+.068*R(n+4);
                    const chip=[p(u,v),p(u+.043,v+.42*d),p(u+.013,v+d)];
                    poly(chip,j%3===0?'#475776':'#040714',.66*a);
                }
                // 六处断开的刻槽沿石纹自下而上通电。每根石柱各自错开一拍。
                for(let j=0;j<6;j++){
                    const n=k+j*13,v=.105+j*.13,s=j%2?1:-1;
                    const glyph=[p(-.09,v),p(-.09+s*.13,v+.044),p(-.09,v+.113)];
                    const spur=[glyph[1],p(-.09+s*.21,v+.091),p(-.09+s*.19,v+.035*R(n))];
                    const dt=h-3-j*3.67-i*.94,A=W(dt,0,43,4,26)*a;
                    line(glyph,3.7,'#030811',a);
                    line(spur,1.94,'#020510',a);
                    if(A>.01){
                        const [gx,gy]=glyph[1];
                        glow(gx,gy,36,46,blue,.48*A);
                        beam(glyph,2.46,sky,A,8);
                        line(spur,1.43,sky,A,true);
                        line(glyph,1.04,white,W(dt,1,15,3,9)*a,true);
                    }
                }
                g.restore();
            }
            // 首批碎土被向上喷出，落定时又有更扁的一阵崩沙向两旁射出。
            for(let j=0;j<29;j++){
                const n=k+j*37,loose=j<13?age-4:contact;
                const z=(loose-8*R(n))/(17+24*R(n+1));
                if(z<=0||z>=1)continue;
                const side=j%2?1:-1,D=2+R(n+2)*6;
                const dx=x+side*(w*.31+E(z)*(21+63*R(n+3)));
                const dy=y-4*z*(1-z)*(16+R(n+4)*(j<13?95:32))+4;
                const u=D*sin(8*z+n),v=D*cos(8*z+n);
                const chip=[[dx-u,dy-v],[dx+v,dy-u],[dx+u,dy+v],[dx-v*.4,dy+u*.4]];
                poly(chip,'#090d18',sin(z*PI));
                line(chip.slice(0,2),1,'#6388a6',.8*sin(z*PI),true);
            }
        }
        for(const [x,y] of party){
            if(back)glow(x,y-37,126,96,blue,.46*lock);
            else{
                glow(x,y-27,121,63,navy,W(h,0,76,15,21)*.68,0,false);
                const pts=samples(24,u=>[x-81+u*162,y+4-8*sin(PI*u)+sin(6*u+h*.13)*3]);
                ribbon(pts,2.37,sky,lock);
            }
        }
        if(h>-6)fog(back?0:2,h*.87,W(h,-5,80,22,28)*(back? .73:.93));
        return;
    }
    if(id===5){
        // 琉璃穹顶从足底沿两侧掀起，中央不填色。两束折光在顶点合拢。
        const span=E((t-4)/48)*.71+.29*S((t-23)/33),fade=1-S((h-10)/29);
        const foot=W(t,2,81,16,22),shine=life*fade;
        if(back){
            const lip=samples(44,u=>[X+283*cos(u),Y-10-35*sin(u)],0,PI*E(t/22));
            ribbon(lip,2.17,sky,foot*.68);
            glow(X,528,308,47,teal,.54*foot);
        }
        for(const s of [-1,1]){
            const edge=(u,d=0)=>{
                const a=u*PI*.61;
                return [X+s*(284+d)*sin(a),447-(258+d)*cos(a)];
            };
            const arc=samples(58,u=>edge(u),1-span,1);
            const trailing=samples(46,u=>edge(u,-4-15*sin(PI*u)),1-span,1);
            if(back){
                ribbon(trailing,4.6,teal,.48*shine);
                line(arc,1.03,white,.74*shine,true);
                continue;
            }
            const [x,y]=arc[0];
            const edgeBand=samples(32,u=>edge(u,-7),1-span,min(1,1.34-span));
            ribbon(edgeBand,5.61,sky,shine*.54);
            line(arc,1.53,sky,shine*.84,true);
            const glint=samples(31,u=>edge(u,-.9),1-span,min(1,1-span+.19));
            ribbon(glint,2.6,white,shine*.9);
            glow(x,y,37,34,sky,shine*.61);
            if(!P.bake&&refract&&span>.08)
                refract(arc.slice(0,21).concat(edgeBand.slice(0,28).reverse()),-s*6,3,.86*shine);
            const sweep=E((h+4)/29);
            if(h>-4)ribbon(samples(25,u=>edge(u,-2),sweep*.68,sweep*.95),2.36,white,shine*.88);
        }
        if(!back){
            glow(X,190,142,19,sky,.93*impact);
            ribbon([[X-115,193],[X,189],[X+115,193]],2.39,white,impact);
            spark(X,189,16+13*impact,white,impact,.1);
        }
        return;
    }

    if(id===7){
        const a=W(t,2,95,26,24);
        if(back)fog(0,t,a);
        else{
            fog(1,t-6,a*.81);
            for(const [x,y] of party){
                const veil=W(h,-25,24,17,14);
                glow(x,y-84,116,97,teal,.42*veil);
                const points=samples(30,u=>[x-94+196*u,
                    y-38-127*E((h+16)/36)+14*sin(7*u+t*.092)]);
                ribbon(points,14,'#88b5c2',.16*veil);
                ribbon(points,2.16,white,.23*veil);
            }
            fog(2,t-10,a*.95);
        }
        return;
    }

    if(id===21){
        // 梦液的后半圈在腕后，前半圈和悬浮星屑从水面上掠过。
        const x=410,y=351;
        const fall=pow(pos((t-31)/25),2.33);
        const grow=E((t-3)/27),r=15*grow;
        if(!back&&t<=56){
            const cy=240+11*sin(.079*t)+108*fall;
            const drip=samples(69,u=>{
                const a=2*PI*u;
                return [x+r*sin(a)*(.83+.31*cos(a)),cy+r*(cos(a)-.84*pow(1-cos(a),2)*(.36+.32*fall))];
            });
            glow(x,cy,68,89,'#6d4fc8',.61*grow);
            poly(drip,'#281653',grow);
            line(drip,1.72,'#b59bf4',grow,true);
            ribbon(drip.slice(4,19),2.63,white,grow*.87);
            g.save();g.beginPath();g.moveTo(...drip[0]);
            for(const p of drip)g.lineTo(...p);
            g.closePath();g.clip();
            glow(x-7,cy-8,23,21,'#8e50d8',grow);
            glow(x+6,cy+12,15,16,sky,grow);
            for(let i=0;i<26;i++){
                const q=(R(i+41)+t*.009)%1;
                const sx=x+11*sin(i+5*q),sy=cy+13-37*q;
                line([[sx,sy],[sx+1.4,sy-.87]],1.34,white,grow*.89,true);
            }
            g.restore();
        }
        for(let i=-1;i<=1;i++){
            const dt=i===-1?t-4:h-4*i;
            if(dt<0)continue;
            const a=i===-1?W(t,4,63,23,9):W(dt,-1,29,3,20);
            const size=i===-1?56*E(t/23):18+E(dt/30)*(134-31*i);
            const ring=samples(42,u=>[x+size*cos(u),y+size*.16*sin(u)],back?PI:0,back?PI*2:PI);
            ribbon(ring,i===-1?1.17:3.4,i===-1?white:'#946bde',a);
            line(ring,1.16,sky,a*.83,true);
            if(i>=0){
                for(let j=0;j<11;j++){
                    const k=109+37*i+7*j,p=R(k)*PI+(back?PI:0);
                    const dx=x+size*cos(p),dy=y+size*.16*sin(p)-R(k+3)*46*E(dt/26);
                    spark(dx,dy,1.64+R(k+2)*3.85,white,a*.74,p*.49);
                }
            }
        }
        if(!back){
            const q=S((h-13)/20),a=W(h,-6,39,5,10);
            const sx=x+32*sin(PI*q),sy=y+25*q-17*sin(PI*q);
            glow(x,y,91,17,'#c099ed',impact);
            glow(sx,sy,28,32,'#a996fb',a);
            spark(sx,sy,10+13*impact,white,a,.3+1.35*q);
        }
        return;
    }

    if(id===24){
        // 垂直的两股古金弦分次绷直，十字锚印压低落到脚下。
        for(const [x,y] of party){
            const rise=E(t/18),a=W(t,4,93,21,20),fall=pow(pos((t-20)/36),2.9);
            if(back){
                glow(x,y-25,176,69,teal,a*.53);
                glow(x,y-3,143,17,gold,.83*impact);
            }
            for(const s of [-1,1]){
                const dx=x+s*72,top=y-331+(h>0?235*E(h/27):0);
                const bottom=y-278+278*fall;
                const string=samples(26,u=>[dx+s*29*(1-fall)*sin(PI*u),
                    top+(bottom-top)*u]);
                if(back)ribbon(string,6.64,gold,.22*a);
                else{
                    line(string,1.24,gold,a,true);
                    ribbon(string.slice(15),1.96,cream,a);
                    const length=9+9*impact;
                    poly([[dx-length*.28,bottom-21],[dx,bottom],[dx+length*.28,bottom-21],
                        [dx,bottom-36]],gold,a);
                    glow(dx,bottom,42,16,cream,a*.73);
                }
            }
            if(!back){
                const cy=y-43*(1-fall),spread=rise*(.48+.52*fall);
                for(const [dx,dy] of [[111,0],[13,31]]){
                    const pts=[[x-dx*spread,cy-dy*spread],[x,cy],[x+dx*spread,cy+dy*spread]];
                    ribbon(pts,3.46,coal,a,false);
                    ribbon(pts,1.92,gold,a);
                    line(pts,.85,cream,a,true);
                }
                const edge=samples(4,u=>[x+19*cos(u),cy+7*sin(u)],0,PI*2);
                line(edge,1.16,gold,a,true);
                glow(x,cy,93,12,cream,.69*impact);
            }
        }
        return;
    }

    if(id===27){
        // 仅以肩、颈、胸、手臂的断续边光勾勒剥离的灵影，轮廓在腰下溶为细雾。
        const separate=S((t-11)/34)*.49+.51*E((t-44)/12);
        const drift=E(h/38),a=W(t,4,95,23,32);
        const cx=X-84*separate-28*drift,cy=436-47*separate-37*drift;
        const shoulder=()=>[[4,-112],[16,-108],[21,-98],[18,-83],[13,-72],
            [15,-65],[36,-56],[44,-47],[51,-27],[54,-1],[67,16],[69,26]];
        if(back){
            glow(cx,cy-42,83,128,'#70a4cf',a*.64,-.21);
            glow(cx,cy-55,51,87,white,a*.27);
        }
        for(const s of [-1,1]){
            const edge=shoulder(s).map(([x,y])=>[cx+s*x-9+y*.064,cy+y]);
            const chest=[[cx+s*32-12,cy-54],[cx+s*26-11,cy-31],[cx+s*19-8,cy-13],
                [cx+s*24,cy+7],[cx+s*42,cy+36],[cx+s*22,cy+82]];
            if(back){
                poly(edge.concat(chest.slice().reverse()),'#769aba',.17*a,true);
                ribbon(edge,5.6,sky,a*.34);
                line(edge,1.54,white,a,true);
                ribbon(chest,2.2,sky,.88*a);
                line(chest,.98,white,a,true);
            }
            for(let i=0;i<4;i++){
                const k=17*i+42+s,dx=17+19*R(k),dy=-64+i*23;
                const push=E((h-i)/23);
                const flow=samples(24,u=>[cx+s*(dx+8*sin(5*u+.088*t+i))+u*37,
                    cy+dy+u*(132+34*R(k+2))],0,1);
                if(back)ribbon(flow,.91+R(k+1),sky,a*.61);
                else if(s===1){
                    const A=[cx+dx*.61,cy+dy],B=[X+dx*.4,436+dy];
                    const snap=W(h,-20,22,12,15);
                    const piece=(lo,hi)=>samples(12,u=>[A[0]+(B[0]-A[0])*u,
                        A[1]+(B[1]-A[1])*u+sin(PI*u)*(13*(1-impact)+push*28*sin(i*3))],lo,hi);
                    const seam=.41+.22*R(k+4);
                    const split=piece(0,seam*(1-push)),right=piece(seam+(1-seam)*push,1);
                    beam(split,1.44,white,snap,5);
                    line(right,1.24,white,snap,true);
                    const [x,y]=split[12];
                    glow(x,y,14,9,white,impact);
                }
            }
        }
        return;
    }

    if(id===28){
        // 晨光沿高窗斜射。光束收细时，肩头的金尘仍沿气流逆光漂起。
        const a=W(t,2,94,28,29),grow=.49*S(t/34)+.51*E((t-33)/23);
        const low=-18+grow*402;
        const ray=y=>X+24+.53*(384-y);
        const width=(.3+.7*E(t/19))*(1-S((h-2)/36));
        if(back){
            const shaft=(w,c,A)=>{
                const p=ray(-18),q=ray(low);
                poly([[p-w*.28,-18],[p+w*.28,-18],[q+w,low],[q-w,low]],c,A,true);
            };
            shaft(width*51,gold,a*.11);
            shaft(width*23,gold,a*.16);
            shaft(width*7,cream,a*.36);
            glow(ray(low),low,71,173,gold,a*.42,.48);
            glow(X,490,92,193,gold,.32*W(h,-4,35,7,23),.48);
        }else{
            const light=samples(32,u=>[ray(-18+u*(low+18)),-18+u*(low+18)]);
            ribbon(light,width*2.12,cream,a*.84);
            glow(ray(low),low,72,22,gold,a*.64,-.2);
            glow(ray(low),low,29,27,white,impact);
            spark(ray(low),low,13+12*impact,white,impact,.44);
        }
        for(let i=0;i<58;i++){
            if((i%3===0)!==back)continue;
            const k=617+i*83,dir=R(k)*2-1;
            const q=(h+6-11*R(k+4))/(21+27*R(k+1));
            if(q<=0||q>=1)continue;
            const x=X+24+dir*E(q)*(27+48*R(k+5))+q*22;
            const y=384-E(q)*(14+93*R(k+3))+sin(q*8+i)*5;
            const pulse=sin(PI*q)*life;
            line([[x,y],[x+1.14,y-2.17]],1.1+R(k+2),cream,pulse,true);
            if(i%5===0)glow(x,y,9,9,gold,pulse*.69);
        }
    }
}
