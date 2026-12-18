// 单机语音只读本机已安装的 S950B，按句解码。包内不附音库、游戏文件或第三方解码库。
// FSB5/FADPCM 格式对照 vgmstream 的 src/meta/fsb5.c 和 src/coding/fadpcm_decoder.c。
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
namespace BusCombat.Gameplay
{
    internal sealed class StoryBank
    {
        const string Prefix="RienPartner/S950B/";
        readonly Dictionary<string,(long start,int length)> lines=new(StringComparer.Ordinal);
        readonly string path;
        static bool scanned;
        static StoryBank current;
        static string last;
        static float[] previous;
        static readonly int[] a={0,60,122,115,98,0,0},b={0,0,60,52,55,0,0};
        internal static float[] Read(string id,out int hz)
        {
            hz=0;
            if(id==null || !id.StartsWith(Prefix,StringComparison.Ordinal))return null;
            try
            {
                if(!scanned)
                {
                    scanned=true;
                    var root=Directory.GetParent(UnityEngine.Application.dataPath)?.Parent;
                    while(root!=null)
                    {
                        if(root.Name.Equals("common",StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(root.Parent?.Name,"steamapps",StringComparison.OrdinalIgnoreCase))
                        {
                            string file=Path.Combine(root.FullName,"Limbus Company","LimbusCompany_Data","StreamingAssets",
                                "Assets","Sound","FMODBuilds","Desktop","S950B.assets.bank");
                            if(File.Exists(file)){current=new StoryBank(file);break;}
                        }
                        root=root.Parent;
                    }
                }
                if(current==null || !current.lines.ContainsKey(id))return null;
                if(last!=id){previous=current.Decode(id);last=id;}
                hz=48000;
                return previous;
            }
            catch(Exception e){UnityEngine.Debug.LogWarning("[BusWorkshop] 本机朗读不可用 "+e.Message);return null;}
        }

        internal StoryBank(string file)
        {
            path=file;
            using var input=File.OpenRead(path);
            using var reader=new BinaryReader(input);
            var header=reader.ReadBytes(32768);
            int magic=Encoding.ASCII.GetString(header).IndexOf("FSB5",StringComparison.Ordinal);
            if(magic<0)throw new InvalidDataException("S950B 无采样表");
            input.Position=magic+4;
            int version=reader.ReadInt32(),count=reader.ReadInt32(),descriptors=reader.ReadInt32(),
                names=reader.ReadInt32(),bytes=reader.ReadInt32(),codec=reader.ReadInt32();
            long table=magic+60L+descriptors,data=table+names;
            if(version!=1||count!=45||descriptors!=count*16||names<count*4||names>65536||
                data+bytes>input.Length||bytes<140||codec!=16)throw new InvalidDataException("S950B 音库版本变化");
            for(int i=0;i<count;i++)
            {
                input.Position=magic+60+i*16;
                ulong sample=reader.ReadUInt64();
                int length=(int)(sample>>34);
                long start=data+(long)((sample>>7)&0x7ffffff)*32;
                if((sample&127)!=19 || length<=0 || length>48000*60 || start+(length+255)/256*140>data+bytes)
                    throw new InvalidDataException("S950B 单声道采样不符");
                input.Position=table+4*i;
                int offset=reader.ReadInt32();
                if(offset<count*4||offset>names-11)throw new InvalidDataException("S950B 索引异常");
                input.Position=table+offset;
                string key=Encoding.ASCII.GetString(reader.ReadBytes(10));
                if(!key.StartsWith("S903V-",StringComparison.Ordinal)||reader.ReadByte()!=0)
                    throw new InvalidDataException("S950B 键名异常");
                lines.Add(Prefix+key,(start,length));
            }
        }
        internal float[] Decode(string key)
        {
            var clip=lines[key];
            var data=new float[clip.length];
            using var file=File.OpenRead(path);
            file.Position=clip.start;
            using var reader=new BinaryReader(file);
            int blocks=(clip.length+255)/256;
            var bytes=reader.ReadBytes(blocks*140);
            if(bytes.Length!=blocks*140)throw new EndOfStreamException();
            const int fade=48000/160;
            for(int frame=0,pos=0;frame<blocks;frame++)
            {
                int start=frame*140;
                int near=BitConverter.ToInt16(bytes,start+8),far=BitConverter.ToInt16(bytes,start+10);
                for(int j=0;j<8;j++)
                {
                    int shift=(j&1)*4;
                    int index=((bytes[start+j/2]>>shift)&15)%7;
                    int count=22-((bytes[start+4+j/2]>>shift)&15);
                    int ca=a[index],cb=b[index];
                    for(int k=0;k<32 && pos<clip.length;k++,pos++)
                    {
                        int nibble=bytes[start+12+16*j+k/2]>>((k&1)*4);
                        int value=(((nibble<<28)>>count)+near*ca-far*cb)>>6;
                        far=near;
                        near=value>32767?32767:value< -32768?-32768:value;
                        float x=near*(1.5f/32768f);
                        float excess=(x<0?-x:x)-.75f;
                        if(excess>0)x=(x<0?-1:1)*(.75f+.2f*excess/(excess+.2f));
                        int edge=pos<data.Length/2?pos:data.Length-1-pos;
                        data[pos]=edge<fade?x*edge/fade:x;
                    }
                }
            }
            return data;
        }
    }
}