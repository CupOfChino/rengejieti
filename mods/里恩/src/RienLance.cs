using System;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 坐标以人物切图像素为单位。枪尖朝左，黑锥长约 506，根部半径约 60。
            sealed class LanceAir : IDisposable
            {
                readonly int id;
                readonly SpriteRenderer air;
                readonly SpriteRenderer[] front,back;

                // 从根到尖收窄的风刃。长枪和环的坐标轴互换，复用同一条轮廓。
                static float Spike(float x,float y,float start,float from,float end,float to,float width){
                    float p=(x-start)/(end-start);
                    if(p<0||p>=1)return 0;
                    float d=Math.Abs(y-(from+(to-from)*p))-width*(1-p);
                    return Mathf.Clamp01(1-d*.46f);
                }
                // 锥面外的薄气层、枪尖两侧的碎风和沿枪脊延伸的蓝白亮线。
                static Color Skin(float x,float y){
                    float u=x/506,d=Math.Abs(y)-(5+65*u);
                    float fade=RienTiming.Ease((x+22)/45)*(1-RienTiming.Ease((x-422)/287));
                    float shell=Mathf.Clamp01(1-Math.Abs(d-3)/(11+26*u));
                    float rim=Mathf.Clamp01(1-Math.Abs(d-3)/11);
                    float spine=Mathf.Clamp01(1-Math.Abs(y)/(9+26*RienTiming.Ease(x/240)));
                    float blade=y>0?
                        Math.Max(Spike(x,y,313,73,69,37,18),Spike(x,y,253,59,421,93,13)):
                        Math.Max(Spike(x,y,297,-72,43,-26,21),Spike(x,y,217,-48,399,-99,12));
                    float shard=blade*RienTiming.Ease((x-30)/60)*(1-RienTiming.Ease((x-294)/42));
                    float white=Mathf.Clamp01(1.45f*rim+.9f*shard+spine*(1.36f-.86f*RienTiming.Ease(x/486)));
                    return new Color(.44f+.56f*white,.75f+.25f*white,1,
                        fade*Mathf.Clamp01(.41f*shell+1.4f*rim+shard+1.42f*spine));
                }

                // 前后半环分层，后弧被枪身遮住。原片 3226 和 2555 帧的环口上下带尖锋。
                static void RingRow(Color32[] colors,int row,int w,float y,bool near,int scale=1){
                    float v=y/116,a=Math.Abs(v);
                    if(a>=1.08f)return;
                    float arc=Mathf.Sqrt(Mathf.Clamp01(1-v*v));
                    float bevel=Math.Abs(Mathf.Sin(y*.13f+.9f*Mathf.Sin(y*.09f)));
                    float edge=10*v*v+(near?-16:11)*arc+2.6f*Mathf.Sin(y*.12f)+(near?3:-2)*bevel;
                    float waist=1-RienTiming.Ease(a/.48f);
                    float width=(near?6:9)+6*waist+2*a+3*bevel;
                    for(int i=0;i<w;i++){
                        float x=(i+.5f-w*.5f)/scale,dx=x-edge;
                        float end=1-RienTiming.Ease((a-.88f-.004f*x)/.14f);
                        float d=Math.Abs(dx)-width;
                        float core=Mathf.Clamp01(.52f-d*.21f)*end;
                        float fog=Mathf.Clamp01(1-d/11)*end;
                        // 上下两端各自破开，避免把环画成两条平行的波浪线。
                        float shard=near?
                            Math.Max(Math.Max(Spike(y,x,92,-1,62,-35,11),Spike(y,x,75,-8,40,-28,6)),
                                     Math.Max(Spike(y,x,-94,-1,-63,-36,13),Spike(y,x,-108,7,-74,-24,10))):
                            Math.Max(Math.Max(Spike(y,x,95,15,116,32,10),Spike(y,x,43,12,27,33,7)),
                                     Math.Max(Spike(y,x,-96,11,-112,32,12),Spike(y,x,-28,15,-13,39,9)));
                        float bridge=near?waist*Mathf.Clamp01((27-Math.Abs(x))/14):0;
                        float white=Mathf.Clamp01(Math.Max(core,shard)+bridge);
                        colors[row*w+i]=new Color(.48f+.52f*white,.78f+.22f*white,1,
                            Mathf.Clamp01(.76f*fog*fog+white+bridge));
                    }
                }
                static Color32[] AirPixels(int slot,int scale){
                    bool skin=slot==11;
                    int w=(skin?384:112)*scale,h=(skin?144:256)*scale;
                    var colors=new Color32[w*h];
                    for(int j=0;j<h;j++){
                        if(!skin){RingRow(colors,j,w,(j+.5f-h*.5f)/scale,slot==13,scale);continue;}
                        for(int i=0;i<w;i++)colors[j*w+i]=Skin((2*i+1f)/scale-36,(2*j+1f)/scale-144);
                    }
                    return colors;
                }
                static Sprite ArtFor(int slot){
                    if(Arts[slot]!=null)return Arts[slot];
                    bool skin=slot==11;
                    var tex=LightTexture(slot);
                    if(tex==null){
                        tex=new Texture2D(skin?384:112,skin?144:256,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                        tex.SetPixels32(AirPixels(slot,1));tex.Apply(false,true);
                    }
                    return Arts[slot]=SpriteOf(tex,new Vector2(skin?36f/768:.5f,.5f),tex.width/(skin?768f:112f));
                }
                internal LanceAir(SpriteRenderer root,int index){
                    id=index;
                    front=new SpriteRenderer[RienTiming.LanceRings(id)];
                    back=new SpriteRenderer[front.Length];
                    air=Layer(root,"lance-air",2);
                    air.gameObject.SetActive(false);
                    air.sprite=ArtFor(11);
                    for(int i=0;i<front.Length;i++){
                        front[i]=Layer(root,"lance-front",3);
                        back[i]=Layer(root,"lance-back",-1);
                        front[i].transform.SetParent(air.transform,false);
                        back[i].transform.SetParent(air.transform,false);
                        front[i].sprite=ArtFor(13);back[i].sprite=ArtFor(14);
                    }
                }
                internal void Paint(float t,SpriteRenderer person){
                    var (flow,alpha)=RienTiming.LanceWind(id,t);
                    var sprite=person.sprite;
                    bool visible=alpha>0&&sprite!=null&&sprite.rect.width>=800;
                    if(air.gameObject.activeSelf!=visible)air.gameObject.SetActive(visible);
                    if(!visible)return;
                    // 收臂、伸臂两张切图宽度不同。用原画枪尖定位，不能跟靶心或放大的底片走。
                    float sign=person.flipX?-1:1,pixel=1/sprite.pixelsPerUnit;
                    var q=person.transform.rotation;
                    var tip=new Vector3(sign*(43-sprite.pivot.x),sprite.pivot.y-(sprite.rect.width>900?122:118),0);
                    air.transform.SetPositionAndRotation(person.transform.position+q*(tip*pixel),q);
                    air.transform.localScale=new Vector3(sign*pixel,pixel,1);
                    air.color=new Color(1,1,1,alpha);
                    for(int i=0;i<front.Length;i++){
                        var (x,radius,light)=RienTiming.LanceRing(id,i,flow,alpha);
                        float size=radius/116;
                        var a=front[i];var b=back[i];
                        a.transform.localPosition=b.transform.localPosition=new Vector3(x,0,0);
                        a.transform.localScale=b.transform.localScale=new Vector3(size*(.72f+.19f*alpha),size,1);
                        a.color=b.color=new Color(1,1,1,light);
                    }
                }
                public void Dispose(){
                    if(air!=null){air.gameObject.SetActive(false);Drop(air.gameObject);}
                }
            }
        }
    }
}
