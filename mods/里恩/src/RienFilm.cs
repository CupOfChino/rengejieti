using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace RienPartner
{
    internal static partial class Rien
    {
        static partial class Aura
        {
            // 后台只开独立的资源流，不碰 Unity。每个分镜最多预读下一块，慢盘、跳帧和中断均不等待任务。
            sealed class ReadAhead : IDisposable
            {
                readonly object gate=new();
                bool closed;
                string key;
                Stream data;
                internal ReadAhead(string name,int start=-1){
                    _=Task.Run(()=>{
                        Stream stream=null;
                        try{
                            lock(gate)if(closed)return;
                            stream=Open(name);
                            if(start>=0){
                                // 超过分块阈值时主表仅几百字节，提前读出真正用到的首块（冲步从中间开始）。
                                using var r=new BinaryReader(stream,System.Text.Encoding.UTF8,true);
                                if(r.ReadUInt32()==0x32584952){
                                    stream.Position=12+start*10;
                                    name+="."+r.ReadUInt16()+".part";
                                    stream.Dispose();
                                    lock(gate)if(closed)return;
                                    stream=Open(name);
                                }else stream.Position=0;
                            }
                            lock(gate){
                                if(closed)return;
                                key=name;data=stream;stream=null;
                            }
                        }catch(Exception){ /* 正式读取会按原有路径核对并报告资源异常。 */ }
                        finally{stream?.Dispose();}
                    });
                }
                internal Stream Take(string name){
                    lock(gate){
                        if(key!=name)return null;
                        var result=data;data=null;return result;
                    }
                }
                public void Dispose(){
                    lock(gate){closed=true;data?.Dispose();data=null;}
                }
            }
            // 高清 RIF2 按层裁边，每帧只传一张无损纹理。兼容旧包的 RIF1 和未裁边 PNG。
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
                readonly int rows,width,height,frames;
                readonly Rect[] tiles;
                readonly SpriteRenderer[] layers;
                readonly Vector2 pivot;
                readonly float ppu;
                readonly string filename;
                readonly (int part,int offset,int size)[] index;
                int loaded=-1;
                BinaryReader chunk;
                ReadAhead ahead;
                readonly byte[][] loopPng;
                byte[] previousPng;
                bool geometryChanged;
                internal bool Packed=>pixels!=null;
                internal bool Indexed=>index!=null;
                internal Film(string name,int count,Vector2 anchor,float pixelsPerUnit,SpriteRenderer front,
                    SpriteRenderer back=null,SpriteRenderer impact=null,int loop=0,ReadAhead warm=null)
                    :base(warm?.Take(name)??Open(name)){
                    filename=name;
                    rows=impact!=null?3:back!=null?2:1;
                    layers=rows==3?new[]{impact,front,back}:rows==2?new[]{front,back}:new[]{front};
                    pivot=anchor;ppu=pixelsPerUnit;frames=count;
                    uint magic=ReadUInt32();
                    if(magic==0x32464952||magic==0x32584952){
                        width=ReadUInt16();height=ReadUInt16();
                        if(width<1||width>4096||height*5!=width*3||ReadUInt16()!=rows||ReadUInt16()!=count)
                            throw new InvalidDataException("高清分镜尺寸、层数或帧数不符");
                        tiles=new Rect[rows];
                        if(loop>0)loopPng=new byte[loop][];
                        if(magic==0x32584952){
                            index=new (int,int,int)[frames];
                            for(int i=0;i<frames;i++)index[i]=(ReadUInt16(),ReadInt32(),ReadInt32());
                            if(BaseStream.Position!=BaseStream.Length)throw new InvalidDataException("分镜索引 "+name);
                            ahead=warm;
                            warm=null;
                        }
                    }else if(magic==0x31464952){
                        if(rows!=2)throw new InvalidDataException("高速分镜需要前后两层");
                        pixels=Pool.Count==0?new Buffers():Pool.Pop();
                        Array.Clear(pixels.a,0,Size);Array.Clear(pixels.b,0,Size);
                    }else BaseStream.Position=0;
                    warm?.Dispose();
                }
                // 待机循环允许回跳，攻击和收墨仍按原有单向时钟播放。
                internal void SeekFrame(int frame,long offset){
                    BaseStream.Position=offset;decoded=frame-1;
                }
                protected override void Dispose(bool disposing){
                    if(disposing){ahead?.Dispose();ahead=null;chunk?.Dispose();chunk=null;}
                    previousPng=null;
                    if(pixels!=null&&Pool.Count<2)Pool.Push(pixels);
                    pixels=null;
                    base.Dispose(disposing);
                }
                int Advance(int next){
                    if(next<=decoded||next>=frames)throw new InvalidDataException("分镜帧次序 "+next);
                    while(++decoded<next)BaseStream.Seek(ReadInt32(),SeekOrigin.Current);
                    return ReadInt32();
                }
                void SwitchPart(int frame,int part){
                    chunk?.Dispose();
                    string key=filename+"."+part+".part";
                    var stream=ahead?.Take(key);
                    ahead?.Dispose();ahead=null;
                    chunk=new BinaryReader(stream??Open(key));
                    loaded=part;
                    int next=frame+1,limit=loopPng?.Length??frames;
                    while(next<limit&&index[next].part==part)next++;
                    if(next<limit&&(loopPng==null||loopPng[next]==null))
                        ahead=new ReadAhead(filename+"."+index[next].part+".part");
                }
                void ReadPicture(Texture2D tex,int frame){
                    geometryChanged=false;
                    // 待机只留本次就绪期间实际播过的压缩帧，不缓存整套解码后的纹理。
                    bool cache=loopPng!=null&&frame<loopPng.Length;
                    if(cache&&loopPng[frame]!=null){
                        if(!ImageConversion.LoadImage(tex,loopPng[frame],false))throw new InvalidDataException("墨焰帧 "+frame);
                        return;
                    }
                    BinaryReader input=this;
                    int bytes;
                    if(index==null)bytes=Advance(frame);
                    else{
                        // 墨焰循环、冲步跳帧和收墨都按实际帧号寻址。
                        var entry=index[frame];
                        if(loaded!=entry.part)SwitchPart(frame,entry.part);
                        input=chunk;
                        input.BaseStream.Position=entry.offset;
                        bytes=entry.size;
                    }
                    if(bytes<1||bytes>input.BaseStream.Length-input.BaseStream.Position)
                        throw new InvalidDataException("分镜长度 "+frame);
                    int w=0,h=0;
                    if(tiles!=null){
                        bytes-=8*rows;
                        if(bytes<=0)throw new InvalidDataException("高清分镜没有图像");
                        for(int i=0;i<rows;i++){
                            int x=input.ReadUInt16(),y=input.ReadUInt16(),tw=input.ReadUInt16(),th=input.ReadUInt16();
                            if(tw==0||th==0||x+tw>width||y+th>height)throw new InvalidDataException("分镜裁剪越界");
                            if(loopPng!=null&&(tw!=width||th!=height))throw new InvalidDataException("待机墨焰必须保留全幅");
                            var rect=new Rect(x,y,tw,th);
                            geometryChanged|=tiles[i]!=rect;
                            tiles[i]=rect;
                            w=Math.Max(w,tw);h+=th;
                        }
                    }
                    var png=input.ReadBytes(bytes);
                    // 重复采样的墨尾只需继续淡出。与当前纹理的实际内容比较，跳帧时不能假定播过前一帧。
                    if(!geometryChanged&&previousPng!=null&&previousPng.Length==png.Length&&
                       png.AsSpan().SequenceEqual(previousPng))return;
                    if(!ImageConversion.LoadImage(tex,png,false)||
                        (tiles!=null?(tex.width!=w||tex.height!=h):tex.height*5!=tex.width*3*rows))
                        throw new InvalidDataException("分镜帧 "+frame);
                    if(cache)loopPng[frame]=png;
                    else if(loopPng==null&&tiles!=null)previousPng=png;
                }
                void Assign(Texture2D tex){
                    int fullWidth=tiles!=null?width:tex.width;
                    int fullHeight=tiles!=null?height:tex.height/rows;
                    // 每层按未裁画布算锚点。采样密度只改变像素数，不参与攻击距离、位移或镜头缩放。
                    float density=ppu*(fullWidth/480f),bottom=0;
                    for(int i=0;i<rows;i++){
                        var layer=layers[i];
                        var r=tiles!=null?tiles[i]:new Rect(0,0,fullWidth,fullHeight);
                        if(layer!=null){
                            var origin=new Vector2((pivot.x*fullWidth-r.x)/r.width,(pivot.y*fullHeight-r.y)/r.height);
                            var old=layer.sprite;
                            layer.sprite=Sprite.Create(tex,new Rect(0,bottom,r.width,r.height),origin,density,0,SpriteMeshType.FullRect);
                            Drop(old);
                        }
                        bottom+=r.height;
                    }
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
                        ReadPicture(tex,frame);
                        // FullRect 的矩形、锚点与纹理对象不变时，更新纹理即可。
                        if(geometryChanged||layers[rows-1].sprite==null)Assign(tex);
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
                    if(layers[rows-1].sprite==null)Assign(tex);
                }
            }
        }
    }
}
