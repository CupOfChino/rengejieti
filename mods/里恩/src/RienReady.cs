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
                const float Zoom=1.5f;
                public static float FootX(bool unmasked)=>unmasked?520f:426f;
                SpriteRenderer back,front;
                Texture2D texture;
                Film reader;
                long[] offsets;
                int frame=-1;
                float start;

                void Load(SpriteRenderer body,bool looping)
                {
                    Dispose();
                    texture=ShowTexture();
                    front=Layer(body,"ready-front",1);
                    back=Layer(body,"ready-back",-1);
                    offsets=new long[133];
                    // 只有冲步人物分镜 11 的原点是 520。共用墨焰始终以 12 的脚点对齐当前人物。
                    var pivot=new Vector2(FootX(false)/800f,1-369f/480f);
                    reader=new Film("ready-mask.frames",offsets.Length,pivot,480f*184/800,front,back,
                        loop:looping?RienMoves.LoopFrames:0);
                    var stream=reader.BaseStream;
                    for(int i=0;!reader.Indexed&&i<offsets.Length;i++){
                        offsets[i]=stream.Position;
                        int size=reader.ReadInt32();
                        stream.Seek(size,SeekOrigin.Current);
                    }
                    start=Time.time;
                }

                public void Show(SpriteRenderer body,Vector3 foot,float h,bool flip,int stageFrame=-1,float opacity=1f)
                {
                    if(front==null)Load(body,stageFrame<0);
                    int next=stageFrame<0?(int)((Time.time-start)*30f)%RienMoves.LoopFrames:stageFrame;
                    if(next>=offsets.Length){Hide();return;}
                    if(next!=frame){
                        if(!reader.Indexed)reader.SeekFrame(next,offsets[next]);
                        reader.Draw(texture,next);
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
