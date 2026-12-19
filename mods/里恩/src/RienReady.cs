using System;
using System.IO;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 待机循环和出手共用前后墨焰。戴面具最后九帧的余焰只在冲步时播放。
            sealed class ReadyFlame : IDisposable
            {
                const int Width=360,Rows=216;
                const float Zoom=1.5f;
                public static float FootX(bool unmasked)=>unmasked?520f:426f;
                SpriteRenderer back,front;
                Texture2D texture;
                BinaryReader reader;
                long[] offsets;
                bool open;
                int frame=-1;
                float start;

                void Load(SpriteRenderer body,bool unmasked)
                {
                    Dispose();
                    open=unmasked;
                    reader=new BinaryReader(Open(open?"ready-open.frames":"ready-mask.frames"));
                    var stream=reader.BaseStream;
                    offsets=new long[open?36:133];
                    for(int i=0;i<offsets.Length;i++){
                        offsets[i]=stream.Position;
                        int size=reader.ReadInt32();
                        stream.Seek(size,SeekOrigin.Current);
                    }
                    texture=ShowTexture();
                    front=Layer(body,"ready-front",1);
                    back=Layer(body,"ready-back",-1);
                    start=Time.time;
                }

                public void Show(SpriteRenderer body,Vector3 foot,float h,bool unmasked,bool flip,int stageFrame=-1,float opacity=1f)
                {
                    if(front==null||open!=unmasked)Load(body,unmasked);
                    int next=stageFrame<0?(int)((Time.time-start)*30f)%RienMoves.LoopFrames(open):stageFrame;
                    if(next>=offsets.Length){Hide();return;}
                    if(next!=frame){
                        reader.BaseStream.Position=offsets[next];
                        var bytes=reader.ReadBytes(reader.ReadInt32());
                        if(!ImageConversion.LoadImage(texture,bytes,false))return;
                        if(frame<0){
                            // 站姿脚底在原 800×480 工程中的位置，和出手分镜的镜头中心不同。
                            var pivot=new Vector2(FootX(open)/800f,1-369f/480f);
                            Sprite Half(int row)=>Sprite.Create(texture,new Rect(0,row*Rows,Width,Rows),pivot,
                                Rows*184f/480,0,SpriteMeshType.FullRect);
                            front.sprite=Half(0);
                            back.sprite=Half(1);
                        }
                        frame=next;
                    }
                    front.enabled=back.enabled=true;
                    front.flipX=back.flipX=flip;
                    front.color=back.color=new Color(1,1,1,opacity);
                    front.transform.rotation=back.transform.rotation=ScreenRotation();
                    // 两层都在人物层级之外，按阵位最外层的排序组夹住人物。
                    var depth=Depth(body);
                    Sort(front,depth,1);
                    Sort(back,depth,-1);
                    front.transform.position=back.transform.position=foot;
                    front.transform.localScale=back.transform.localScale=Vector3.one*(h*Zoom);
                }

                public void Hide(){
                    if(front!=null)front.enabled=false;
                    if(back!=null)back.enabled=false;
                }
                public void Dispose(){
                    Hide();
                    if(front!=null){Drop(front.sprite);Drop(front.gameObject);}
                    if(back!=null){Drop(back.sprite);Drop(back.gameObject);}
                    Drop(texture);
                    reader?.Dispose();
                    reader=null;front=back=null;texture=null;frame=-1;
                }
            }
        }
    }
}
