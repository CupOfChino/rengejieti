// 由 build.ps1 和模组的 ShinSequence.cs 一起编译。只读本机采集结果。
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using XinEditor;

public static class ShinPack
{
    const int Side = 384, FootX = 192, FootY = 312;

    static void Check(bool ok, string reason)
    {
        if (!ok) throw new InvalidDataException(reason);
    }

    static float[] ReadLayer(ZipArchive archive, JsonElement layer)
    {
        var rgba = new float[Side * Side * 4];
        var rect = layer.GetProperty("bounds");
        if (rect.ValueKind == JsonValueKind.Array)
        {
            int x = rect[0].GetInt32(), y = rect[1].GetInt32();
            int w = rect[2].GetInt32() - x, h = rect[3].GetInt32() - y;
            using var stream = archive.GetEntry(layer.GetProperty("floatFile").GetString()).Open();
            for (int i = 0; i < h; i++)
                stream.ReadExactly(System.Runtime.InteropServices.MemoryMarshal.AsBytes(rgba.AsSpan(((y+i)*Side+x)*4, w*4)));
            Check(stream.ReadByte() == -1, "浮点块过长");
        }
        var hash = SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(rgba.AsSpan()));
        Check(Convert.ToHexString(hash).Equals(layer.GetProperty("rgba32f").GetString(), StringComparison.OrdinalIgnoreCase), "浮点帧摘要不符");
        return rgba;
    }

    static void WriteLayer(BinaryWriter writer, float[] rgba, int w, int h, int dx, int dy)
    {
        int x = FootX + dx - w/2, bottom = FootY - dy + h/2;
        var block = new Half[w*h*4];
        for (int row = 0; row < h; row++)
            for (int i = 0; i < w*4; i++)
                block[row*w*4+i] = (Half)rgba[((bottom-1-row)*Side+x)*4+i];
        writer.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes(block.AsSpan()));
    }

    static void CheckProject(string dir)
    {
        var bytes = File.ReadAllBytes(Path.Combine(dir,"Shin-native.vfx.json"));
        using var meta = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"clip.json")));
        Check(Convert.ToHexString(SHA256.HashData(bytes)).Equals(meta.RootElement.GetProperty("fileSHA256").GetString(),
            StringComparison.OrdinalIgnoreCase), "双层工程与裁剪参数不匹配");
        using var clip = JsonDocument.Parse(bytes);
        for (int i=0; i<2; i++)
        {
            var layer = clip.RootElement.GetProperty("layers")[i];
            var imp = clip.RootElement.GetProperty("imported")[i];
            bool rear = i==0;
            Check(imp.GetProperty("id").GetString()==layer.GetProperty("asset").GetString() &&
                layer.GetProperty("anchor").GetString()=="feet" && layer.GetProperty("behind").GetBoolean()==rear &&
                layer.GetProperty("x").GetDouble()==(rear?ShinSequence.RearX:ShinSequence.FrontX) &&
                layer.GetProperty("y").GetDouble()==(rear?ShinSequence.RearY:ShinSequence.FrontY) &&
                layer.GetProperty("size").GetDouble()==(rear?ShinSequence.RearHeight:ShinSequence.FrontHeight) &&
                imp.GetProperty("fps").GetInt32()==ShinSequence.Fps &&
                imp.GetProperty("frames").GetArrayLength()==ShinSequence.Count, "请复核时序或脚点");
        }
    }

    // 对两个层的预乘颜色和透明度使用同一权重。保留原始段，额外存常驻的尾段。
    static void AppendLoop(Stream file)
    {
        int words=(ShinSequence.RearWidth*ShinSequence.RearHeight+ShinSequence.FrontWidth*ShinSequence.FrontHeight)*4;
        var a=new Half[words];
        var b=new Half[words];
        var src=System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan());
        var dst=System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.AsSpan());
        for(int i=0;i<ShinSequence.Fade;i++)
        {
            file.Position=4L+(ShinSequence.Count-ShinSequence.Fade+i)*src.Length;
            file.ReadExactly(src);
            file.Position=4L+(ShinSequence.BlendFrom+i)*dst.Length;
            file.ReadExactly(dst);
            float t=(i+1f)/(ShinSequence.Fade+1);
            for(int j=0;j<words;j++)a[j]=(Half)((1-t)*(float)a[j]+t*(float)b[j]);
            file.Position=file.Length;
            file.Write(src);
        }
    }

    static void ExportFrame(StreamWriter output, ShinSequence seq)
    {
        using var memory = new MemoryStream();
        using(var deflate = new DeflateStream(memory, CompressionLevel.Fastest, true))
        {
            deflate.Write(seq.Rear);
            deflate.Write(seq.Front);
        }
        output.WriteLine("\""+Convert.ToBase64String(memory.ToArray())+"\",");
    }

    public static string Build(string dir, string target, string js)
    {
        CheckProject(dir);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"frames.json")));
        var rows = doc.RootElement.GetProperty("data");
        Check(rows.GetArrayLength()==ShinSequence.Count && doc.RootElement.GetProperty("fps").GetInt32()==ShinSequence.Fps,"采样数量不符");
        using var zip = ZipFile.OpenRead(Path.Combine(dir,"float32.zip"));
        using (var writer = new BinaryWriter(File.Create(target)))
        {
            writer.Write(ShinSequence.Magic);
            foreach (var row in rows.EnumerateArray())
            {
                var layers=row.GetProperty("layers");
                WriteLayer(writer,ReadLayer(zip,layers[0]),ShinSequence.RearWidth,ShinSequence.RearHeight,ShinSequence.RearX,ShinSequence.RearY);
                WriteLayer(writer,ReadLayer(zip,layers[1]),ShinSequence.FrontWidth,ShinSequence.FrontHeight,ShinSequence.FrontX,ShinSequence.FrontY);
            }
            writer.Flush();
            AppendLoop(writer.BaseStream);
        }
        using var seq = new ShinSequence(target);
        Check(ShinSequence.FrameAt(0)==0 && ShinSequence.FrameAt(5.999)==179 && ShinSequence.FrameAt(6)==67 &&
              ShinSequence.FrameAt(293.1/30)==67, "循环时钟");
        float maxAlpha=0, peak=0, maxRgb=0;
        int empty=0, hdr=0;
        using var output=new StreamWriter(js,false,new System.Text.UTF8Encoding(false));
        output.WriteLine("const frames = [");
        for (int t=0; t<ShinSequence.Count; t++)
        {
            Check(seq.Read(t) && !seq.Read(t),"重复读取帧");
            var combined = ReadLayer(zip,rows[t].GetProperty("layers")[2]);
            var rear=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Half>(seq.Rear.AsSpan());
            var front=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,Half>(seq.Front.AsSpan());
            bool visible=false;
            // 独立按实测画布坐标回贴并和第三条浮点轨对比，含两层之外的区域。
            for (int y=0; y<Side; y++)
            for (int x=0; x<Side; x++)
            {
                int b=x>=118 && x<266 && y>=96 && y<314 ? ((313-y)*148+x-118)*4 : -1;
                int f=x>=163 && x<225 && y>=159 && y<303 ? ((302-y)*62+x-163)*4 : -1;
                float mask=f<0?0:(float)front[f+3];
                visible |= mask>0;
                bool bright=false;
                for(int c=0;c<4;c++)
                {
                    float v=(f<0?0:(float)front[f+c])+(1-mask)*(b<0?0:(float)rear[b+c]);
                    float original=combined[(y*Side+x)*4+c];
                    if(c==3) maxAlpha=Math.Max(maxAlpha,Math.Abs(v-original));
                    else
                    {
                        peak=Math.Max(peak,v);
                        bright |= v>1;
                        maxRgb=Math.Max(maxRgb,Math.Abs(Math.Min(v,1)-Math.Min(original,1)));
                    }
                }
                if(bright)hdr++;
            }
            if(!visible) empty++;
            ExportFrame(output,seq);
        }
        for(int i=ShinSequence.Count-ShinSequence.Fade;i<ShinSequence.Count;i++)
        {
            Check(seq.Read(i,true),"循环过渡读帧失败");
            ExportFrame(output,seq);
        }
        Check(seq.Read(ShinSequence.FrameAt(6),true) && !seq.Read(67), "过渡结束未续播");
        output.WriteLine("];");
        Check(seq.Read(57) && seq.Read(0) && empty==7 && peak>=15 && maxRgb<1f/255 && maxAlpha<1f/255,"重放与原版不符");
        return $"180 帧复合校验通过，前层空帧 {empty}，HDR 像素 {hdr}，峰值 {peak}，限幅 RGB 最大差 {maxRgb:G4}，Alpha 最大差 {maxAlpha:G4}";
    }
}
