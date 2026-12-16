using System;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 连刺的锋线逐次前伸，鞭梢由高弧向下压。所有光都沿固定的攻击平面推进。
            sealed class StrikeLight:IDisposable
            {
                readonly SpriteRenderer beam,glint,charge;
                readonly int id;
                readonly int[] hits;
                static bool Lash(int n)=>n is 7 or 23 or 29;
                internal static bool Supports(int n)=>Lash(n)||RienTiming.SpaceCut(n)||RienTiming.Pierce(n);
                const int w=384,h=128;
                static Color32[] TracePixels(int slot){
                    var rgba=new Color32[w*h];
                    bool lash=slot==9,cut=slot==10;
                    for(int i=0;i<w;i++){
                        float x=i*2f/(w-1)-1,e=1-x*x;
                        float middle=lash?19+83*e:64;
                        float edge=(cut?6.1f:lash?4.6f:3f)*e+.35f;
                        float steel=cut?Mathf.Pow(.5f+.5f*Mathf.Cos(14*x+2*Mathf.Sin(6*x)),5):0;
                        for(int j=0;j<h;j++){
                            float y=j-middle,d=Mathf.Abs(y);
                            float strength=Mathf.Clamp01(1-d/(edge*(cut?8:6)));
                            Color c=new Color(.16f,.5f,1,.72f*strength*strength);
                            if(d<edge*2.2f)c=Color.Lerp(new Color(.12f,.36f,1,.52f),new Color(.69f,.94f,1),1-d/(edge*2.2f));
                            if(lash&&y< -edge*1.8f&&y> -edge*(3.3f+.6f*Mathf.Sin(i*.33f)))c=new Color(.018f,.025f,.086f,.87f);
                            if(d<edge)c=Color.white;
                            if(d>edge*2&&Math.Abs(y-edge*(3+.35f*Mathf.Cos(x*16)))<.76f)c=new Color(.78f,.97f,1,.86f);
                            // 白热刃芯两侧留一明一暗的斜面，外缘是冷银色反光。
                            if(cut){
                                if(d<edge*1.74f)c=Color.Lerp(new Color(.10f,.26f,.48f),new Color(.72f,.91f,1),steel);
                                if(d<edge*1.43f)c=y<0?new Color(.78f,.94f,1):new Color(.43f+.43f*steel,.74f+.21f*steel,1);
                                if(d<edge*(.84f+.27f*steel)||Math.Abs(d-edge*1.8f)<.64f)c=Color.white;
                            }
                            c.a*=Mathf.Clamp01(e*6);
                            rgba[j*w+i]=c;
                        }
                    }
                    return rgba;
                }
                internal static Sprite Trace(int slot){
                    if(Arts[slot]!=null)return Arts[slot];
                    var tex=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                    tex.SetPixels32(TracePixels(slot));tex.Apply(false,true);
                    return Arts[slot]=SpriteOf(tex,new Vector2(.5f,.5f),w);
                }
                static Sprite ChargeArt(bool scythe){
                    int slot=scythe?11:12;
                    if(Arts[slot]!=null)return Arts[slot];
                    using var file=Open(scythe?"charge.png":"thrust-charge.png");
                    using var input=new System.IO.BinaryReader(file);
                    var tex=new Texture2D(2,2,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                    ImageConversion.LoadImage(tex,input.ReadBytes((int)file.Length),true);
                    // 镰刀原工程的聚光，亮芯位于图中 (155,154)。
                    return Arts[slot]=SpriteOf(tex,new Vector2(155f/338,1-154f/270),338);
                }
                internal StrikeLight(SpriteRenderer actor,int index){
                    id=index;hits=RienTiming.Beats(id);
                    if(!Lash(id)){
                        charge=Layer(actor,"charge",5);
                        charge.sprite=ChargeArt(RienTiming.SpaceCut(id));charge.enabled=false;
                    }
                    if(id==15)return;
                    // 突刺的锋线压在穿身停顿白闪（第 6 层）上，避免亮芯被盖住。
                    int edgeOrder=RienTiming.Pierce(id)?7:4;
                    beam=Layer(actor,"edge",edgeOrder);
                    beam.sprite=Trace(RienTiming.SpaceCut(id)?10:Lash(id)?9:8);
                    glint=Layer(actor,RienTiming.SpaceCut(id)?"sheen":"edge-tip",edgeOrder+1);
                    glint.sprite=Trace(8);
                }
                internal void PaintCharge(float t,Vector3 eye,Quaternion view,float horizontal,float unit){
                    if(charge==null)return;
                    float age=1+(t-RienTiming.WindupEnd(id,t))/RienTiming.WindupFrames;
                    charge.enabled=age>=0&&age<1;
                    if(!charge.enabled)return;
                    // 按切图的眼部锚点量到握柄。折腕的刺剑上移到护手，举镰时在两手之间。
                    bool scythe=RienTiming.SpaceCut(id),foil=id is 24 or 32||id==3&&t>=21;
                    float x=scythe?3:foil?40:id==15?7:28;
                    float y=scythe?18:foil?-61:id==15?-25:-46;
                    float power=RienTiming.Ease(age);
                    charge.transform.position=eye+view*new Vector3(x*horizontal,y*unit,0);
                    charge.transform.rotation=scythe?view*Quaternion.Euler(0,0,Mathf.Sign(horizontal)*(age*38-19)):view;
                    charge.transform.localScale=Vector3.one*(unit*(scythe?152:142)*(.35f+.65f*power));
                    charge.color=new Color(1,1,1,.35f+.65f*power);
                }
                void PaintSpace(float flashAge,int side,Vector3 chest,Quaternion view,float h){
                    // 闪到背后即留下完整细线。滑步时刃光骤宽，银色高光沿同一条刀线扫过。
                    float age=flashAge-RienTiming.StopFrames;
                    float fade=RienTiming.Remaining(age);
                    beam.enabled=flashAge>=0&&fade>0;
                    glint.enabled=age>0&&age<11;
                    if(!beam.enabled)return;
                    float burst=RienTiming.Ease(age/2);
                    float width=.78f+burst*(7.6f-2.65f*RienTiming.Ease((age-2)/8));
                    beam.transform.position=chest;
                    beam.flipX=side>0;
                    beam.transform.rotation=view*Quaternion.Euler(0,0,side*RienRift.Slope);
                    // 收束只减薄刃面和亮度，两端始终留在原切线上。
                    beam.transform.localScale=h*new Vector3(5.4f,width*fade,1);
                    beam.color=new Color(1,1,1,(.76f+.24f*burst)*fade);
                    if(!glint.enabled)return;
                    float sweep=age/11;
                    glint.transform.rotation=beam.transform.rotation;
                    glint.transform.position=chest+beam.transform.rotation*new Vector3(side*(1-2*sweep)*1.92f,.052f,0)*h;
                    glint.transform.localScale=h*new Vector3(1.5f,3.7f,1);
                    glint.color=new Color(1,1,1,Mathf.Sin(sweep*Mathf.PI));
                }
                internal void Paint(float t,int side,Vector3 chest,Quaternion view,float h,float flashAge){
                    if(RienTiming.SpaceCut(id)){PaintSpace(flashAge,side,chest,view,h);return;}
                    if(beam==null)return;
                    bool lash=Lash(id);
                    int k=hits.Length-1;
                    if(!lash)while(k>0&&t<hits[k]-3.6f)k--;
                    float age=t-hits[k];
                    float start=lash?-6:-3.6f,end=lash?10:6;
                    beam.enabled=glint.enabled=age>start&&age<end;
                    if(!beam.enabled)return;
                    float p=RienTiming.Ease(1-age/start),fade=1-RienTiming.Ease(age/end);
                    var q=lash?view*Quaternion.Euler(0,0,side*Mathf.Lerp(-24,23,RienTiming.Ease((age+6)/8))):view;
                    var forward=q*Vector3.right*(-side);
                    var up=view*Vector3.up;
                    if(lash)chest+=up*h*(.72f*(1-p)+.25f*fade-.22f);
                    bool single=RienTiming.SingleThrust(id,k);
                    float length=(lash?2.28f:id is 6 or 20 or 36?2.7f:2.05f)*(single?1.28f:1);
                    float size=length*(.18f+.82f*p);
                    float slide=lash?-.66f:-.38f+.68f*(1-fade);
                    beam.transform.position=chest+forward*h*(slide-(length-size)*.5f);
                    beam.transform.rotation=q;
                    float spark=RienTiming.Ease(1-Math.Abs(age)/(age<0?2.4f:4f));
                    float exposure=p*fade*(.32f+.68f*spark);
                    float width=(lash?2.15f:(.6f+.59f*fade)*(single?1.55f:1))*(.76f+.61f*spark);
                    beam.transform.localScale=new Vector3(size,width,1)*h;
                    beam.color=new Color(1,1,1,exposure);
                    glint.transform.position=chest+forward*(h*(p-1));
                    glint.transform.rotation=q*Quaternion.Euler(0,0,side*(lash?52:19));
                    glint.transform.localScale=new Vector3(lash?.94f:single?.78f:.59f,single?1.32f:1,1)*h;
                    glint.color=new Color(.86f,.98f,1,exposure*fade);
                }
                public void Dispose(){
                    if(charge!=null){charge.gameObject.SetActive(false);Drop(charge.gameObject);}
                    if(beam!=null){beam.gameObject.SetActive(false);Drop(beam.gameObject);}
                    if(glint!=null){glint.gameObject.SetActive(false);Drop(glint.gameObject);}
                }
            }

            // 普通穿身的短白闪只在停顿处播放，不调用 OnHit，也不移动目标。
            sealed class ContactFlash:IDisposable
            {
                readonly SpriteRenderer[] rays=new SpriteRenderer[3];
                readonly bool pierce;
                internal ContactFlash(SpriteRenderer root,bool pierce){
                    this.pierce=pierce;
                    for(int i=0;i<rays.Length;i++){
                        var r=rays[i]=Layer(root,"contact-"+i,6);
                        r.enabled=false;r.sprite=StrikeLight.Trace(8);
                    }
                }
                internal void Paint(float age,int side,Vector3 center,Quaternion view,float h){
                    float burst=RienTiming.Ease(age/1.6f);
                    float fade=1-RienTiming.Ease((age-2)/(RienTiming.StopFrames+1));
                    for(int i=0;i<rays.Length;i++){
                        var r=rays[i];r.enabled=age>=0&&fade>0;
                        if(!r.enabled)continue;
                        r.transform.position=center;
                        r.transform.rotation=view*Quaternion.Euler(0,0,side*(i==0?32:i==1?-53:5));
                        float length=i==0?1.67f:i==1?1.14f:.82f;
                        r.transform.localScale=h*(pierce?.6f:1)*new Vector3(length*(.56f+.44f*burst),.55f+2.3f*fade,1);
                        r.color=new Color(1,1,1,fade*(pierce?.68f:1));
                    }
                }
                public void Dispose(){
                    foreach(var r in rays)if(r!=null){r.gameObject.SetActive(false);Drop(r.gameObject);}
                }
            }
        }
    }
}
