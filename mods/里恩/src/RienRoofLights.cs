using System;
using System.IO;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 跟随当前身体的脚点与绘制层，不挂到 HUD 上。独行时同一人可以同时带两种光。
            sealed class RoofLights : IDisposable
            {
                static readonly Sprite[] art=new Sprite[4];
                internal static Sprite Mist=>Image(1);
                readonly SpriteRenderer[] layers=new SpriteRenderer[8];
                static Sprite Image(int id){
                    if(art[id]!=null)return art[id];
                    Texture2D tex;
                    if(id==0){
                        tex=ShowTexture();
                        using var stream=typeof(Plugin).Assembly.GetManifestResourceStream("Rien.Cinema.ira.png");
                        using var buffer=new MemoryStream();
                        stream.CopyTo(buffer);
                        tex.LoadImage(buffer.ToArray(),true);
                    }else{
                        // 1 为软雾，2/3 是前后两组错开的细金光。每场只烘一次，逐帧仅改变位置和亮度。
                        const int n=96;
                        tex=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
                        var pixels=new Color32[n*n];
                        for(int i=0;i<n;i++){
                            float x=(i+.5f)/n,v=x*2-1;
                            float line=Mathf.Pow(Mathf.Abs(Mathf.Sin(37*x+id*4+Mathf.Sin(17*x))),14);
                            float length=.43f+.46f*(.5f+.5f*Mathf.Sin(81*x+id));
                            for(int j=0;j<n;j++){
                                float y=(j+.5f)/n,u=2*y-1;
                                float fog=Mathf.Clamp01(1-v*v-u*u);
                                float mote=Mathf.PerlinNoise(4*x,4*y);
                                float alpha=id==1?fog*fog*(.42f+.8f*mote):
                                    (1-v*v)*(.08f+.9f*line)*Mathf.Clamp01(1-y/length)*Mathf.Clamp01(y*16);
                                pixels[i+n*j]=new Color(1,1,1,alpha);
                            }
                        }
                        tex.SetPixels32(pixels);tex.Apply(false,true);
                    }
                    return art[id]=SpriteOf(tex,new Vector2(.5f,.5f),tex.width);
                }
                public static void ReleaseArt(){
                    for(int i=0;i<art.Length;i++)if(art[i]!=null){Drop(art[i].texture);Drop(art[i]);art[i]=null;}
                }
                public void Hide(){foreach(var layer in layers)if(layer!=null&&layer.enabled)layer.enabled=false;}
                public void Dispose(){foreach(var layer in layers)if(layer!=null)Drop(layer.gameObject);}
                public void Render(SpriteRenderer body,Vector3 foot,float h,bool blade,bool crown){
                    float t=Time.time;
                    var rot=ScreenRotation();
                    void Paint(int i,int id,int order,float dx,float dy,float w,float height,Color color){
                        var r=layers[i];
                        if(r==null){
                            r=layers[i]=Layer(body,"RoofLight"+i,order);
                            r.sprite=Image(id);
                        }
                        if(!r.enabled)r.enabled=true;
                        r.sortingLayerID=body.sortingLayerID;
                        r.sortingOrder=body.sortingOrder+order;
                        r.transform.SetPositionAndRotation(foot+rot*new Vector3(dx*h,dy*h,0),rot);
                        r.transform.localScale=new Vector3(w*h,height*h,1);
                        color.a*=body.color.a;r.color=color;
                    }
                    if(blade){
                        float pulse=Mathf.Sin(3.7f*t);
                        Paint(0,1,-2,0,.40f,1.21f,.90f,new Color(.60f,.015f,.04f,.56f));
                        Paint(1,1,1,.09f*Mathf.Sin(t*2),.41f,.93f,.58f,new Color(.94f,.05f,.09f,.27f));
                        Paint(2,1,1,-.14f*Mathf.Cos(2.7f*t),.36f+.07f*pulse,.67f,.42f,new Color(1,.18f,.09f,.24f));
                        float size=.31f+.008f*pulse;
                        Paint(3,0,4,0,.39f,size,size,new Color(1,.94f,.90f,.80f+.09f*pulse));
                    }else for(int i=0;i<4;i++)if(layers[i]!=null)layers[i].enabled=false;
                    if(crown){
                        Paint(4,1,-1,0,.11f,.59f,.55f,new Color(1,.62f,.13f,.40f));
                        Paint(5,1,1,0,.022f,.47f,.071f,new Color(1,.80f,.37f,.79f));
                        for(int i=0;i<2;i++){
                            float u=Mathf.Repeat(.52f*t+.5f*i,1);
                            Paint(6+i,2+i,2,0,.24f+.052f*u,.33f,.50f+.08f*u,
                                new Color(1,.79f,.38f,.14f+.86f*Mathf.Sin(u*Mathf.PI)));
                        }
                    }else for(int i=4;i<8;i++)if(layers[i]!=null)layers[i].enabled=false;
                }
            }
        }
    }
}
