using System;
using System.Threading.Tasks;
using BusCombat;
using Game;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            internal static Task RecoilOnly()=>Task.CompletedTask;

            // 每次接触都单独起振，连续命中可叠加前一下的余震。托起、击退只作用于显示模型。
            sealed class Response
            {
                readonly CombatMotion.Actor body;
                readonly BattleRole role;
                readonly int index,first,last,end;
                readonly float height;
                readonly Vector3 right,up;
                readonly int[] beats,directions;
                Vector3 lastLocal;
                bool active;
                int passed;
                internal Response(BattleRole target,int id,int count,float h,Vector3 axis,Vector3 vertical){
                    role=target;body=new CombatMotion.Actor(target);
                    index=id;beats=RienTiming.Beats(id);directions=new int[beats.Length];
                    first=beats[0];last=beats[beats.Length-1];end=count-1;
                    height=h;right=axis;up=vertical;
                    lastLocal=role.Model.transform.localPosition;
                }
                bool Owns=>body.IsCurrent&&role.Model.transform.localPosition==lastLocal;
                internal void Touch(int side,bool missed){
                    if(!Owns||!Alive(role)){active=false;return;}
                    // 闪避挑刺时只升降。即使跨过起跳帧，也在首个打点进入悬空段。
                    if(!missed)directions[passed++]=-side;
                    active=true;
                }
                internal void Restore(){
                    if(active&&Owns)body.Restore();
                    active=false;
                }
                internal static float Reach(float age)=>1-Mathf.Pow(1-Mathf.Clamp01(age/4.5f),3);
                internal void Step(float frame,float push){
                    // 挑刺从压身末段托起，首个亮峰已在空中。
                    bool upper=index==15;
                    if(upper&&passed==0&&frame>first-2&&frame<first)active=true;
                    if(!active)return;
                    if(!Owns){active=false;return;}
                    if(!Alive(role)||frame>=end){Restore();return;}
                    float dt=frame-first;
                    float offset=0,rattle=0;
                    for(int j=0;j<passed;j++){
                        float age=frame-beats[j];
                        float life=Math.Min(12,end-beats[j]);
                        if(age<0||age>=life)continue;
                        float fade=1-RienTiming.Ease((age-2)/(life-2));
                        float kick=upper?0:.21f*Reach(age+.35f)*(push>0?.36f:1);
                        float shake=.085f*Mathf.Cos(age*2.12f)*Mathf.Exp(-age*.24f);
                        offset+=directions[j]*(kick+shake*(upper?.44f:1))*fade;
                        rattle+=.041f*Mathf.Sin(age*2.34f+.32f)*Mathf.Exp(-age*.23f)*fade;
                        if(upper)rattle+=.055f*Mathf.Cos(age*1.6f)*Mathf.Exp(-age*.52f)*fade;
                    }
                    if(push>0)offset+=directions[0]*push*Reach(dt)*(1-RienTiming.Ease((frame-end+8)/8));
                    float apex=RienTiming.Lift(index);
                    float landing=Math.Min(end,last+13);
                    float air=Mathf.Clamp01(dt/(landing-first));
                    float lift=upper?RienTiming.UpperLift(frame):apex*4*air*(1-air);
                    body.Move(body.OriginalWorld+height*(right*offset+up*(lift+rattle)));
                    lastLocal=role.Model.transform.localPosition;
                }
            }

            // 细白刃芯、蓝色锋面和断开的墨边共用一张小纹理，随越身前后推进、收尖。
            static Sprite CutArt(){
                if(Arts[7]!=null)return Arts[7];
                const int w=512,h=112;
                var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                var pixels=new Color32[w*h];
                for(int i=0;i<w;i++){
                    float x=2f*i/(w-1)-1,e=1-x*x;
                    float mid=23+9*x*x,edge=5*e;
                    for(int j=0;j<h;j++){
                        float y=(j+.5f)*.5f-.5f-mid,d=Math.Abs(y);
                        float noise=Mathf.PerlinNoise(i*.0305f,j*.135f);
                        Color color=new Color(.06f,.26f,1,.45f*e*Mathf.Exp(-.009f*y*y));
                        if(y<-edge&&y>-edge*(1+noise*3.2f))color=new Color(.016f,.02f,.063f,.91f*e);
                        if(d<edge+1)color=Color.Lerp(new Color(.025f,.16f,.83f,.94f),new Color(.5f,.89f,1,1),.52f+y/(edge*2+2));
                        if(d<.6f+edge*.38f||Math.Abs(y-edge-3)<.75f&&noise>.42f)color=new Color(.95f,1,1,1);
                        if(Math.Abs(y+edge*2.7f)<1.4f&&noise>.56f)color=new Color(.23f,.5f,1,.88f);
                        color.a*=Mathf.Clamp01(e*7);
                        pixels[j*w+i]=color;
                    }
                }
                texture.SetPixels32(pixels);texture.Apply(false,true);
                return Arts[7]=SpriteOf(texture,new Vector2(.5f,.42f),w);
            }
            static void PaintCut(SpriteRenderer r,int id,float t,int side,Vector3 center,Quaternion view,float h){
                float age=t-RienTiming.Slash(id);
                r.enabled=age>=-2.4f&&age<6.5f;
                if(!r.enabled)return;
                float enter=RienTiming.Ease((age+2.4f)/2.4f),fade=1-RienTiming.Ease(age/6.5f);
                float width=id==43?1.68f:1.98f;
                float length=width*(.18f+.82f*enter)*(.82f+.18f*fade);
                var q=view*Quaternion.Euler(0,0,side*(id==43?63f:id==33?48f:32f));
                r.transform.rotation=q;
                r.transform.position=center+(q*Vector3.right)*(side*h*.5f*(width-length)*Mathf.Clamp(-age,-1,1));
                r.transform.localScale=new Vector3(length,.58f+.82f*fade,1)*h;
                r.color=new Color(1,1,1,enter*fade);
            }
        }
    }
}
