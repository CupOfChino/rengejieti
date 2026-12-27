using System;

namespace Vergil945
{
    // 位置相对场景中心（按地图宽度）或角色脚点（按角色高度），不接触战斗随机源。
    internal static class FieldMotion
    {
        internal const int GroundCount=54, MaxFlies=18, Trail=36, Flare=37, Drop=38;
        internal const float BreakTime=.38f, FadeTime=.19f;
        const float Pi=3.14159265f,Tau=2*Pi;
        static float Sin(float x)=>(float)Math.Sin(x);
        static float Cos(float x)=>(float)Math.Cos(x);
        static float Fraction(float x)=>x-(float)Math.Floor(x);
        static float Seed(int i)=>Fraction(Sin(i*13.7123f+31.731f)*772.771f);
        static float Smooth(float x){x=Math.Min(1,Math.Max(0,x));return x*x*(3-2*x);}
        static float Angle(float x,float y)=>(float)Math.Atan2(y,x)*180/Pi;

        internal readonly struct Mark
        {
            public readonly int Tile;
            public readonly float X,Y,Width,Degrees,Alpha;
            public Mark(int tile,float x,float y,float width,float angle,float alpha){
                Tile=tile;X=x;Y=y;Width=width;Degrees=angle;Alpha=Math.Min(1,Math.Max(0,alpha));
            }
        }

        // 每只单独把匀速路程切成快走和停顿；转向取路径切线，重新入场时从透明过渡。
        internal static Mark Ground(int i,float seconds){
            float a=Seed(i+52),b=Seed(i+134);
            float cycle=seconds/(3.8f+3.2f*a)+Seed(i+41);
            int turn=(int)cycle;
            float t=Fraction(cycle),pace=Tau*(t*4+b),u=t-.030f*Sin(pace),v=4.8f*u+8*a;
            int seed=i*61+turn*17;
            float span=.095f+.128f*b,sign=Seed(seed)<.5f?1:-1;
            float x=(Seed(seed+25)-.44f)*.46f+sign*span*(u-.5f);
            float depth=Seed(seed+33);
            float y=.016f-.121f*depth+.008f*Sin(v)+.003f*Sin(13*u+b);
            float angle=Angle(sign*span,.0384f*Cos(v)+.039f*Cos(13*u+b));
            int frame=(int)(u*86+i)%6;
            return new Mark(24+(frame+6)%6,x,y,(.0087f+.0061f*depth)*(.83f+.34f*a),
                angle,(.70f+.29f*depth)*Smooth(t*8)*Smooth((1-t)*8));
        }

        // 三档视觉密度可单独调节。每回合自然收甲时沿用上一帧，防止误触发破甲。
        internal static int Count(int layers,bool defense){
            if(layers<=0)return 0;
            int tier=layers<=15?0:layers<=30?1:2;
            return defense?6+tier*6:2+tier;
        }
        internal static int Pests(int previous,int current,bool closed)=>closed?previous:Math.Max(0,current);

        internal static void Fly(int i,float seconds,bool defense,float phase,float scatter,
            out Mark bug,out Mark streak,out Mark spark,out bool front){
            float a=Seed(i+83),b=Seed(i+131);
            float speed=(1.45f+a*1.4f)*(i%4==1?-1:1);
            float theta=seconds*speed+i*2.39996f+phase;
            float depth=Sin(theta),cx=Cos(theta),bob=seconds*4.1f+i*1.9f;
            float radius=defense?.60f+.49f*b:.36f+.14f*b;
            float x=cx*radius,y=(defense?.26f:.34f)+b*(defense?.49f:.24f)
                +depth*(.064f+.084f*a)+.034f*Sin(bob);
            float vx=-depth*radius*speed,vy=cx*speed*(.064f+.084f*a)+.1394f*Cos(bob);
            if(scatter>0){
                float burst=scatter*(2-scatter);
                x+=burst*(cx*.4f+(i%2==0?.54f:-.54f));
                y+=burst*(.14f+.55f*a)-.38f*scatter*scatter;
            }
            float zoom=.86f+.14f*depth,alpha=(1-Smooth(scatter))*(defense?.95f:.8f);
            float angle=Angle(vx,vy);
            float glint=Smooth((Sin(4.6f*seconds+6*i)-.56f)*2.35f);
            bool warm=i%3==0;
            float trailAlpha=warm?alpha*(.86f+glint*.14f):alpha*glint*.72f;
            bug=new Mark(30+(int)(seconds*(33+13*b)+i)%6,x,y,(defense?.172f:.123f)*zoom,angle,alpha);
            streak=new Mark(Trail,x,y,(.23f+Math.Abs(vx)*.2f)*zoom,angle,trailAlpha);
            spark=new Mark(Flare,x,y,.062f+.052f*glint,0,alpha*(warm?.68f+.32f*glint:glint));
            front=depth>0;
        }

        internal static Mark Veil(float time,float offset,float sinceGrant,float sinceHit,float fade){
            float pulse=1-Smooth(sinceGrant/.30f),hit=1-Smooth(sinceHit/.18f);
            float size=1.66f*(1-.055f*pulse+.015f*hit+.008f*Sin(time*3+offset)+.072f*fade);
            return new Mark((int)(time*16+offset*24)%24,0,.46f,size,3*Sin(time*1.9f+offset),
                (.83f+.15f*pulse+.17f*hit)*(1-Smooth(fade)));
        }
        internal static Mark Droplet(int i,float time,float offset,float fade){
            float t=Fraction(time*(.62f+.19f*Seed(i+53))+Seed(i+94)+offset);
            float a=i*2.4f+offset*Tau+.46f*t+time*.33f;
            float r=.67f+.066f*t+.09f*fade;
            return new Mark(Drop,Cos(a)*r,.46f+Sin(a)*r,.035f+.039f*Seed(i+18),
                0,Sin(t*Pi)*.86f*(1-Smooth(fade)));
        }
    }
}
