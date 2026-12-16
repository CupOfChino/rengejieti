using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 高速动作只保留两帧解包数据。原片的空白区不读，透明边缘按预乘颜色插值。
            sealed class Film : BinaryReader
            {
                const int Size=480*576*4;
                sealed class Buffers {
                    public byte[] a=new byte[Size],b=new byte[Size],mix=new byte[Size];
                }
                static readonly Stack<Buffers> Pool=new();
                internal static void ClearCache()=>Pool.Clear();
                Buffers pixels;
                int decoded=-1,baseFrame=-1;
                int loA=Size,hiA,loB=Size,hiB;
                readonly int height;
                internal bool Packed=>pixels!=null;
                internal Film(Stream stream,bool paired,bool separateImpact):base(stream){
                    height=separateImpact?864:paired?576:288;
                    if(ReadUInt32()==0x31464952){
                        if(height!=576)throw new InvalidDataException("高速分镜需要前后两层");
                        pixels=Pool.Count==0?new Buffers():Pool.Pop();
                        Array.Clear(pixels.a,0,Size);Array.Clear(pixels.b,0,Size);
                    }else stream.Position=0;
                }
                protected override void Dispose(bool disposing){
                    if(pixels!=null&&Pool.Count<2)Pool.Push(pixels);
                    pixels=null;
                    base.Dispose(disposing);
                }
                int Advance(int next){
                    if(next<=decoded)throw new InvalidDataException("分镜倒放 "+next);
                    while(++decoded<next)BaseStream.Seek(ReadInt32(),SeekOrigin.Current);
                    return ReadInt32();
                }
                void Load(int frame,byte[] dest,ref int lo,ref int hi){
                    if(hi>lo)Array.Clear(dest,lo,hi-lo);
                    lo=Size;hi=0;
                    int bytes=Advance(frame);
                    long end=BaseStream.Position+bytes;
                    while(BaseStream.Position<end){
                        int start=ReadInt32(),count=ReadInt32();
                        if(start<hi||count<=0||start>Size-count||BaseStream.Read(dest,start,count)!=count)
                            throw new InvalidDataException("分镜数据损坏 "+frame);
                        lo=Math.Min(lo,start);hi=start+count;
                    }
                }
                internal void Draw(Texture2D tex,int frame,float fraction=0){
                    if(!Packed){
                        if(!ImageConversion.LoadImage(tex,ReadBytes(Advance(frame)),false)||
                            tex.width!=480||tex.height!=height)throw new InvalidDataException("分镜帧 "+frame);
                        return;
                    }
                    if(frame!=baseFrame){
                        if(frame==decoded){
                            (pixels.a,pixels.b)=(pixels.b,pixels.a);
                            (loA,loB)=(loB,loA);(hiA,hiB)=(hiB,hiA);
                        }else Load(frame,pixels.a,ref loA,ref hiA);
                        baseFrame=frame;
                    }
                    var data=pixels.a;
                    int t=Mathf.RoundToInt(fraction*256);
                    if(t>0){
                        if(decoded==frame)Load(frame+1,pixels.b,ref loB,ref hiB);
                        var a=pixels.a;var b=pixels.b;data=pixels.mix;
                        Array.Clear(data,0,Size);
                        int end=Math.Max(hiA,hiB);
                        for(int i=Math.Min(loA,loB);i<end;i+=4){
                            int u=a[i+3]*(256-t),v=b[i+3]*t,total=u+v;
                            if(total<128)continue;
                            data[i+3]=(byte)((total+128)>>8);
                            data[i]=(byte)((a[i]*u+b[i]*v)/total);
                            data[i+1]=(byte)((a[i+1]*u+b[i+1]*v)/total);
                            data[i+2]=(byte)((a[i+2]*u+b[i+2]*v)/total);
                        }
                    }
                    tex.LoadRawTextureData(data);
                    tex.Apply(false,false);
                }
            }
        }
    }
}
