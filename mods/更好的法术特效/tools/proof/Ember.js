// 炎之精召唤术。地缝中的火先分流腾起，三股同时折返，熔成落地的火灵。
function Ember(P,layer){
    const {g,f,phase,R,S,E,W,pos,line,beam,glow,poly,brush,shade,refract}=P;
    const {PI,sin,cos,pow,sqrt,hypot,min,max}=Math;
    const t=f+(phase||0),h=t-147,X=605,Y=546,back=layer<0;
    const red='#eb3011',amber='#ff8115',honey='#ffcc46',white='#ffffe6',coal='#240914';
    const flash=h===0?1:h===1? .82:W(h,-4,13,4,12)*.63;
    const heat=W(t,7,190,53,35),vent=W(t,22,168,42,21),updraft=W(t,51,156,39,16);
    const seam=x=>Y-.063*(x-X);
    function cubic(A,B,C,D,q){
        const u=1-q;
        return [0,1].map(i=>u*u*u*A[i]+3*u*u*q*B[i]+3*u*q*q*C[i]+q*q*q*D[i]);
    }
    function strip(pts,widths,col,a,add=false){
        if(a<.003||pts.length<2)return;
        const L=[],U=[];
        for(let i=0;i<pts.length;i++){
            const [x,y]=pts[i],A=pts[max(0,i-1)],B=pts[min(i+1,pts.length-1)];
            const dx=B[0]-A[0],dy=B[1]-A[1],z=widths[i]/max(.01,hypot(dx,dy));
            L.push([x-dy*z,y+dx*z]);U.push([x+dy*z,y-dx*z]);
        }
        poly(L.concat(U.reverse()),col,a,add);
    }
    // 火舌的外缘卷入冷空气，焰心与外层沿不同速度往上走，亮边只出现在迎风面。
    function tongue(pts,widths,seed,a,hot=1){
        if(a<.012)return;
        const lip=[],edge=[],core=[],w1=[],w2=[],w3=[];
        for(let i=0;i<pts.length;i++){
            const u=i/(pts.length-1),[x,y]=pts[i],w=widths[i];
            const wind=sin(13*u-t*.237+seed)+.42*cos(21*u-.157*t-seed);
            const drag=sin(11*u-.17*t+seed*.8);
            lip.push([x+w*.24*wind,y]);
            edge.push([x+w*(.18*wind+.13*drag),y+w*.13]);
            core.push([x+w*(.05*wind+.35*drag),y+w*.26]);
            w1.push(w*(1.08+.24*wind+.12*cos(u*35-.29*t)));
            w2.push(w*(.74+.21*drag));
            w3.push(w*(.3+.14*wind)*max(0,1-u*u));
        }
        strip(lip,w1.map(w=>w*1.42),'#ae1717',a*.41,true);
        strip(lip,w1,red,a*.93);
        strip(edge,w2,amber,a);
        strip(core,w2.map(w=>w*.69),honey,a*hot);
        strip(core,w3,white,a*hot,true);
        if(pts.length>10){
            const spall=lip.map(([x,y],i)=>[x-w1[i]*.83,y]);
            const start=Math.floor((.25+.23*sin(t*.11+seed))*pts.length);
            line(spall.slice(start,start+8),1.15,honey,a*.8,true);
        }
    }
    // 入场只有一道直且锋利的白线。两侧熔边错开后再打开细窄火口。
    const draw=E((t-11)/21),seal=S(h/19);
    const L=X-245+251*seal,Rx=L+(506*draw)*(1-seal);
    if(back){
        shade(.32*heat,'#190914');
        glow(X,414,384,325,'#bf2d13',updraft*.53);
        glow(X,537,391,119,'#ff5415',vent*.64,-.07);
        glow(X,Y,127,21,coal,E(t/28)*.89,0,false);
        if(t>=11&&t<168){
            const a=W(t,10,168,4,19),w=(2+8*vent+11*flash)*(1-seal);
            const path=[[L,seam(L)],[Rx,seam(Rx)]];
            const right=[],left=[];
            for(let j=0;j<=47;j++){
                const q=j/47,x=L+(Rx-L)*q;
                const height=w*pow(sin(PI*q),.72);
                right.push([x,seam(x)+height*(.58+R(201+j))]);
                left.push([x,seam(x)-height*(.57+R(571+j))]);
            }
            poly(right.concat(left.slice().reverse()),'#b6140d',a);
            line(right,2.1,red,a,true);
            line(left,1.39,honey,a,true);
            beam(path,1.23+w*.38,amber,a,24);
            beam(path,1.18+w*.19,white,a,8);
            glow(Rx,seam(Rx),43,8,white,a*(1-vent),-.063);
            for(let i=0;i<19;i++){
                const q=R(229+i),x=L+(Rx-L)*q;
                const y=seam(x)+8+R(241+i)*96,dx=8+R(992+i)*24;
                strip([[x-dx,y+1],[x,y],[x+dx,y-1]],[0,1.42,0],
                    i%4===1?honey:amber,(.41+.34*sin(.16*t+i))*vent,true);
            }
        }
    }else{
        const call=W(t,3,36,8,12);
        if(call>.01){
            const pts=[];
            for(let j=0;j<15;j++){
                const q=S((t-12)/24)+(E((t-3)/16)-S((t-12)/24))*j/14;
                pts.push(cubic([351,376],[367,371],[374,483],[360,seam(360)],q));
            }
            beam(pts,1.17,honey,call,7);
            glow(351,376,19,28,amber,.69*call);
        }
        // 把地缝上方的图像切成斜面，热浪上行时错开采样。
        if(vent>.02&&refract){
            for(let i=0;i<7;i++){
                const q=(R(i+1)+t*.014)%1,x=417+59*i+14*sin(q*7+i),y=531-q*205;
                const w=45+18*R(i+8),d=sin(q*PI)*vent;
                refract([[x-w,y-12],[x+19,y-17],[x+w,y-7],[x+22,y-4],
                    [x-11,y+9],[x-w,y+3]],d*(4+3*sin(t*.27+i)),d*4,.83*d);
            }
        }
    }
    // 沿裂口先后喷出的短焰先伏着走，等长焰出地才向中间倒伏。
    for(let i=0;i<25;i++){
        if((i%4!==0)!==back)continue;
        const n=97+i*43,x=X-221+454*R(n);
        const a=W(t,25+34*R(n+2),147+12*R(n+4),21,21);
        if(a<.01)continue;
        const life=(R(n+3)+t*(.014+.014*R(n+1)))%1,phase1=sin(PI*life);
        const H=(18+65*R(n+6))*a*(.5+.67*phase1);
        const tilt=(X-x)*.23*S((t-73)/41);
        const pts=[],widths=[];
        for(let j=0;j<=14;j++){
            const u=j/14,z=pow(u,1.16),bend=sin(7*u-.17*t+n)*9*z;
            pts.push([x+z*tilt+u*(bend+13*cos(.081*t+n)),seam(x)+3-H*u]);
            widths.push((4+10*R(n+5))*pow(1-u,.72)*(.59+.58*sin(PI*u)));
        }
        tongue(pts,widths,n,a*(.43+.54*phase1),.87);
    }

    // 三条主焰与两条更细的侧流。头部先冲出，再拧向同一落点，尾部逐渐脱开地缝。
    const gather=S((t-101)/36),land=pow(pos((t-129)/18),2.4);
    const settle=E(h/14),rest=S((h-7)/27),breath=sin(t*.163);
    const chestX=X+14*sin(t*.086)*(1-gather);
    const chestY=251-21*S((t-110)/15)+242*land+12*flash-8*settle+6*rest+breath*3;
    for(let i=0;i<5;i++){
        if((i!==3&&i!==4)!==back)continue;
        const side=[0,-1,1,-1,1][i],n=i*97+51;
        const start=[56,65,71,76,83][i],rise=E((t-start)/(i<3?45:39));
        const a=W(t,start,149-i,11,17);
        if(a<.01)continue;
        const retreat=S((t-99-i*1.3)/(39-i));
        const birth=X+side*(i<3?140:67);
        const A=[birth,seam(birth)+4];
        const top=[X+side*(i<3?205:98)+43*sin(t*.09+i),[71,141,119,213,171][i]];
        const target=[top[0]+(chestX-top[0])*gather,top[1]+(chestY-top[1])*gather];
        const B=[birth-side*(81+19*sin(.07*t))+41*cos(i+t*.087),442-151*rise];
        const C=[X+side*(251-173*gather)+77*sin(i+t*.093),221+37*cos(t*.105+i)-96*gather];
        const pts=[],widths=[];
        for(let j=0;j<=42;j++){
            const u=j/42,q=retreat+(rise-retreat)*u;
            const p=cubic(A,B,C,target,q);
            const bend=sin(q*8-t*.138+n)*22+sin(q*18-t*.21)*7;
            p[0]+=bend*sin(PI*q)*(1-.64*gather);
            const width=[34,28,24,13,17][i];
            const surge=.52+.27*sin(q*8-t*.19+n)+.31*pow(sin(PI*u),2);
            widths.push(width*(.38+.62*rise)*pow(sin(PI*u),.71)*surge*(1-.56*retreat));
            pts.push(p);
        }
        const tip=pts[34];
        glow(tip[0],tip[1],89,128,red,a*.52);
        tongue(pts,widths,n,a);
        // 从长焰上撕下来的轻薄炭片，沿外弧翻飞，底端先燃尽。
        const ribbon=pts.slice(9,39).map(([x,y],j)=>[x+(side||1)*(widths[j+9]*1.15+11*sin(j*.14)),y]);
        strip(ribbon,ribbon.map((_,j)=>sin(PI*j/29)*(2.6+1.4*sin(j*.37-.14*t))),
            i%2?amber:red,a*.9,true);
    }

    // 火流交织成一个无面的长焰。以高度决定前后遮掩，尖端比根部晚卷过半圈。
    const coil=W(t,102,152,13,13);
    if(coil>.005){
        const tighten=S((t-115)/31);
        for(let j=0;j<3;j++){
            const n=12+j*71,start=j*2.094+(t-102)*.183;
            const pts=[],widths=[];
            for(let i=0;i<=43;i++){
                const u=i/43,a=start+u*5.41;
                const radius=(27+83*pow(sin(PI*u),.77))*(1-.87*tighten);
                const X1=chestX+radius*sin(a)+u*17*sin(8*u-t*.23);
                const Y1=chestY+(103-224*u)*(1-.46*tighten)+27*cos(a)*(1-tighten);
                pts.push([X1,Y1]);
                widths.push(pow(sin(PI*u),.55)*(7+6*cos(14*u-.26*t+n))*(1-.47*tighten));
            }
            // 只在焰带穿过中轴时改变前后次序。
            let k=0;
            while(k<43){
                const far=cos(start+5.41*k/43)<0;
                let l=k+1;
                while(l<43&&(cos(start+5.41*l/43)<0)===far)l++;
                if(far===back)tongue(pts.slice(k,l+1),widths.slice(k,l+1),n,coil);
                k=l;
            }
        }
    }
    const shape=W(t,111,186,19,31);
    if(shape>.002){
        const fall=S((t-128)/19);
        const foot=chestY+(Y-chestY)*fall+56*(1-fall);
        const recoil=E(h/12),out=S((h-9)/32);
        const H=(201+51*fall-46*flash-24*recoil+8*breath)*(1-.81*out);
        if(back){
            const dim=W(h,-7,14,6,12);
            if(dim>.01){
                glow(X,382,594,472,'#09030b',dim*.93,0,false);
                glow(X,469,431,292,'#080107',dim*.78,0,false);
            }
            glow(chestX,foot-H*.41,142,183,red,shape*.81);
            glow(chestX,foot-H*.32,79,146,amber,shape*.83);
        }
        for(let j=0;j<6;j++){
            if((j<4)!==back)continue;
            const seed=21+j*43;
            const height=H*[.61,.89,.73,.53,1,.69][j];
            const drift=[-51,-22,39,67,7,-37][j]*(1-.76*out);
            const pts=[],widths=[];
            for(let i=0;i<=34;i++){
                const u=i/34,wave=sin(u*10-.228*t+seed)+.38*cos(19*u-.194*t+j);
                const lean=drift*(u+.7*flash*sin(PI*u));
                const x=chestX+lean+wave*(7+14*u)*(.23+.77*u)+u*u*14*sin(.17*t);
                pts.push([x,foot-height*u]);
                const pressure=(1+.46*flash)*(1-.72*out);
                widths.push((j===4?30:14)*pow(1-u,.71)*(.19+.64*sin(PI*sqrt(u))+.15*wave)
                    *pressure*(.58+.52*E(u*8)));
            }
            tongue(pts,widths,seed,shape,j===4?1:.92);
            if(j===4||j===1){
                const ds=pts.slice(11,31).map(([x,y],i)=>[x+(j===4?1:-1)*(widths[i+11]+5*sin(i*.13)),y]);
                strip(ds,ds.map((_,i)=>pow(sin(i*PI/19),.7)*2),amber,shape,true);
            }
        }
        if(!back&&flash>.02){
            const spear=[[X,Y+2],[X-4,Y-47],[X+9,Y-116],[X+3,Y-H*.91]];
            strip(spear,[2,21,9,0],white,flash,true);
            glow(X,Y-78,50,167,white,flash);
        }
    }
    if(!back&&h>=0&&h<35){
        const pulse=1-E(h/34),push=E((h+3)/22);
        for(const s of [-1,1]){
            const pts=[];
            for(let i=0;i<=18;i++){
                const u=pos(i/18*.91+.09),x=X+s*(61+212*push)*u;
                pts.push([x,seam(x)-pow(u,4)*(11+63*push)-12*sin(u*PI)]);
            }
            strip(pts,pts.map((_,j)=>sin(j*PI/18)*(18+9*flash)),red,pulse,true);
            brush(pts,12,white,pulse,418+s,.36);
            beam(pts,1.53,amber,pulse,11);
        }
        glow(X,Y-19,342,86,amber,pulse*.95);
        glow(X,Y-53,135,152,white,flash*.92);
        glow(X,Y-4,281,18,white,flash);
    }
    // 收束时青灰色残烟从裂口两端飘起，热流越薄越容易被横风折弯。
    if(back&&h>6){
        for(let i=0;i<5;i++){
            const n=473+i*8,q=(h-6-R(n)*13)/(57+25*R(n+1));
            if(q<=0||q>=1)continue;
            const x=X+(i%2?1:-1)*(75+97*R(n+5)),a=sin(q*PI);
            const pts=[],widths=[];
            for(let j=0;j<=22;j++){
                const u=j/22,z=q*.59+u*.41;
                const y=seam(x)-z*(91+117*q)+38*(1-u)*(1-q);
                const drift=13*sin(z*12-.117*h+n)+22*cos(z*7-.078*h+n)+z*25;
                pts.push([x+drift,y]);
                widths.push(sin(PI*u)*(4+9*q)*(1+.51*cos(13*u-h*.08)));
            }
            strip(pts,widths,'#739196',a*.25,true);
            strip(pts,widths.map(w=>w*.32),'#abccd2',a*.23,true);
        }
    }
    for(let j=0;j<59;j++){
        if((j%3===0)!==back)continue;
        const n=279+j*53;
        const birth=j<19?27+R(n)*61:j<44?86+R(n)*58:145+R(n)*39;
        const q=(t-birth)/(27+54*R(n+2));
        if(q<=0||q>=1)continue;
        const a=sin(q*PI);
        const spread=(j<19?164:j<44?88:118);
        const x=X+(R(n+4)*2-1)*(spread+E(q)*94)+18*sin(q*7+n);
        const y=seam(x)-(j<19?34:92)*R(n+3)-E(q*.76)*(85+R(n+6)*258);
        const w=1+R(n+1)*1.11,dx=2.4*sin(n+11*q);
        strip([[x-dx,y+7],[x,y],[x+dx,y-4]],[0,w,0],j%4===2?white:honey,a,true);
        glow(x,y,8,12,red,a*.67);
    }
}
