using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace RienPartner
{
    // 只在本机安装了兼容的原声库时启用。借用同一 Steam 库的只读解码器，不分发库或音频。
    // FMOD 不打开音频设备，每次只给原生文字团语音通道提供当前一句。
    internal sealed class LocalStoryVoice : IDisposable
    {
#if BUS_GAMEPLAY
        // 正式版的热更解释器不能调用 FMOD 委托。音频由单机宿主启动时一次交给巴士。
        const string Prefix="RienPartner/S950B/";
        public static LocalStoryVoice Open(string gameData)=>
            BusCombat.Gameplay.GameEvents.LocalAudio(Prefix+"S903V-2051",out _)!=null?new LocalStoryVoice():null;
        public float[] Read(string key,out int hz)=>BusCombat.Gameplay.GameEvents.LocalAudio(Prefix+key,out hz);
        public void Dispose(){}
#else
        const string LibraryHash="BC3859009F9F2F482719ED0606164500081D6D53D95B6043064C206423E25EF7";
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern IntPtr LoadLibraryExW(string file,IntPtr unused,uint flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Ansi,ExactSpelling=true)]
        static extern IntPtr GetProcAddress(IntPtr library,string symbol);
        [DllImport("kernel32.dll")]
        static extern bool FreeLibrary(IntPtr library);
        delegate int Create(out IntPtr system,uint version);
        delegate int Output(IntPtr system,int output);
        delegate int Init(IntPtr system,int channels,uint flags,IntPtr extra);
        [StructLayout(LayoutKind.Sequential,Size=224)]
        struct Info { public int size; public uint length,offset; }
        delegate int OpenSound(IntPtr system,byte[] name,uint mode,ref Info info,out IntPtr sound);
        delegate int Release(IntPtr handle);
        delegate int Count(IntPtr sound,out int count);
        delegate int Sub(IntPtr sound,int index,out IntPtr entry);
        delegate int Name(IntPtr entry,StringBuilder name,int max);
        delegate int Format(IntPtr entry,out int type,out int format,out int channels,out int bits);
        delegate int Defaults(IntPtr entry,out float frequency,IntPtr priority);
        delegate int Length(IntPtr entry,out int bytes,int unit);
        delegate int Seek(IntPtr entry,uint position);
        delegate int ReadData(IntPtr entry,[Out] short[] data,int bytes,out int read);

        IntPtr library,system,sound;
        Release closeSystem,closeSound;
        Sub child;
        Format format;
        Defaults defaults;
        Length length;
        Seek seek;
        ReadData read;
        readonly Dictionary<string,int> entries=new();
        T Api<T>(string symbol) where T:Delegate{
            var proc=GetProcAddress(library,"FMOD_"+symbol);
            if(proc==IntPtr.Zero)throw new EntryPointNotFoundException(symbol);
            return Marshal.GetDelegateForFunctionPointer<T>(proc);
        }
        static void Check(int code){
            if(code!=0)throw new InvalidDataException("S950B FMOD "+code);
        }
        public static LocalStoryVoice Open(string gameData){
            if(IntPtr.Size!=8||Environment.OSVersion.Platform!=PlatformID.Win32NT)return null;
            // Steam 入口、独立版和隔离副本共用同一个库。只认 steamapps/common 下的本机安装。
            var common=new DirectoryInfo(gameData).Parent?.Parent;
            for(int i=0;common!=null&&i<6&&
                !(common.Name.Equals("common",StringComparison.OrdinalIgnoreCase)&&
                  string.Equals(common.Parent?.Name,"steamapps",StringComparison.OrdinalIgnoreCase));i++)
                common=common.Parent;
            if(common==null||!common.Name.Equals("common",StringComparison.OrdinalIgnoreCase)||
                !string.Equals(common.Parent?.Name,"steamapps",StringComparison.OrdinalIgnoreCase))return null;
            string root=Path.Combine(common.FullName,"Limbus Company","LimbusCompany_Data");
            string bank=Path.Combine(root,"StreamingAssets/Assets/Sound/FMODBuilds/Desktop/S950B.assets.bank");
            string dll=Path.Combine(root,"Plugins/x86_64/fmodstudio.dll");
            if(!File.Exists(bank)||!File.Exists(dll))return null;
            // 只加载本机核对过的 x64 2.02.26，不搜索模组、工作目录或 PATH。
            using var file=File.OpenRead(dll);
            using var hash=SHA256.Create();
            if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!=LibraryHash)return null;
            var voice=new LocalStoryVoice();
            try{
                voice.Load(dll,bank);
                return voice;
            }catch{voice.Dispose();throw;}
        }
        void Load(string dll,string bank){
            var header=new byte[32768];
            int size;
            using(var file=File.OpenRead(bank))size=file.Read(header,0,header.Length);
            int start=Encoding.ASCII.GetString(header,0,size).IndexOf("FSB5",StringComparison.Ordinal);
            if(start<0)throw new InvalidDataException("S950B 格式不兼容");
            library=LoadLibraryExW(dll,IntPtr.Zero,0x900);
            if(library==IntPtr.Zero)throw new DllNotFoundException("FMOD");
            closeSystem=Api<Release>("System_Release");
            closeSound=Api<Release>("Sound_Release");
            child=Api<Sub>("Sound_GetSubSound");
            format=Api<Format>("Sound_GetFormat");
            defaults=Api<Defaults>("Sound_GetDefaults");
            length=Api<Length>("Sound_GetLength");
            seek=Api<Seek>("Sound_SeekData");
            read=Api<ReadData>("Sound_ReadData");
            Check(Api<Create>("System_Create")(out system,0x20200));
            Check(Api<Output>("System_SetOutput")(system,2)); // NOSOUND
            Check(Api<Init>("System_Init")(system,8,0,IntPtr.Zero));
            var info=new Info{size=Marshal.SizeOf<Info>(),offset=(uint)start};
            Check(Api<OpenSound>("System_CreateSound")(system,Encoding.UTF8.GetBytes(bank+"\0"),
                0x2000|0x80|8,ref info,out sound)); // OPENONLY | CREATESTREAM | 2D
            Check(Api<Count>("Sound_GetNumSubSounds")(sound,out int count));
            if(count<1||count>256)throw new InvalidDataException("S950B 条目数异常");
            var name=Api<Name>("Sound_GetName");
            var key=new StringBuilder(96);
            for(int i=0;i<count;i++){
                Check(child(sound,i,out var entry));
                Check(name(entry,key.Clear(),key.Capacity));
                entries.Add(key.ToString(),i);
            }
        }
        public float[] Read(string key,out int hz){
            hz=0;
            if(sound==IntPtr.Zero||!entries.TryGetValue(key,out var index))return null;
            Check(child(sound,index,out var entry));
            Check(format(entry,out _,out int encoding,out int channels,out int bits));
            Check(defaults(entry,out float rate,IntPtr.Zero));
            Check(length(entry,out int bytes,4)); // PCMBYTES
            hz=(int)rate;
            if(encoding!=2||channels!=1||bits!=16||hz<8000||hz>96000||bytes<2||bytes>hz*120)
                throw new InvalidDataException("战前对白规格异常 "+key);
            // OPENONLY 子音频共用流，按剧情顺序跳读时要先定位，避免读入其他条目的尾部杂音。
            Check(seek(entry,0));
            var data=new short[bytes/2];
            int result=read(entry,data,data.Length*2,out int actual);
            // 某些短句在标称时长结束前就遇到 EOF，保留实际读出的长度。
            if(result!=16)Check(result);
            if(actual<2||actual>bytes)throw new InvalidDataException(key);
            var samples=new float[actual/2];
            // 仅解码时增益一次。留出混音余量，短淡入淡出避免句间突然跳变。
            int fade=Math.Max(1,hz/160);
            for(int i=0;i<samples.Length;i++){
                float x=data[i]*(1.5f/32768f),peak=Math.Abs(x);
                if(peak>.75f){
                    float excess=peak-.75f;
                    x=Math.Sign(x)*(.75f+.20f*excess/(excess+.20f));
                }
                int edge=Math.Min(i,samples.Length-1-i);
                samples[i]=edge<fade?x*edge/fade:x;
            }
            return samples;
        }
        public void Dispose(){
            if(sound!=IntPtr.Zero){closeSound(sound);sound=IntPtr.Zero;}
            if(system!=IntPtr.Zero){closeSystem(system);system=IntPtr.Zero;}
            if(library!=IntPtr.Zero){FreeLibrary(library);library=IntPtr.Zero;}
        }
#endif
    }
}
#if BUS_HOST_VOICE
namespace BusCombat.Runtime
{
    internal sealed partial class GameBridge
    {
        partial void PrepareLocalAudio()
        {
            var local=Path.Combine(BepInEx.Paths.BepInExRootPath,"BusLocal");
            if(!File.Exists(Path.Combine(local,"RienPartner.dll.bytes")))return;
            using var bank=RienPartner.LocalStoryVoice.Open(Path.Combine(BepInEx.Paths.GameRootPath,"Depersonalization-Release_Data"));
            if(bank==null)return;
            int count=0;
            for(int i=0;i<52&&!stop.IsSet;i++){
                if(i is 4 or 5 or 13 or 14 or 15 or 16 or 17)continue; // 旁白和但丁
                string key="S903V-"+(2051+i);
                var samples=bank.Read(key,out int hz);
                if(samples==null)continue;
                ProvideAudio("RienPartner/S950B/"+key,hz,samples);
                count++;
            }
            BepInEx.Logging.Logger.CreateLogSource("巴士朗读").LogInfo("S950B 本机战前语音已准备 "+count+"/45");
        }
    }
}
#endif
