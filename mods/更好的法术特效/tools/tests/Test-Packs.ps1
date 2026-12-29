#Requires -Version 7.2
# 与游戏共用解压器，纯托管串行检查，不启动 Unity。
param([string]$Folder = "$PSScriptRoot\..\..\本地包\更好的法术特效\resource")
$ErrorActionPreference='Stop'
$code = [IO.File]::ReadAllText("$PSScriptRoot\..\..\src\FramePack.cs")
$check = @'
namespace BetterSpellVfx {
    public static class AssetCheck {
        public static void Run(string folder){
            int frames=0,packs=0;
            var large=new byte[832*468*4];var small=new byte[320*320*4];
            var prev=new byte[large.Length*2];
            foreach(var path in Directory.GetFiles(folder,"*.bfx")){
                int id=int.Parse(Path.GetFileNameWithoutExtension(path));
                using var clip=new FramePack(path,id);
                var buf=clip.Depth==2?large:small;
                int populated=0,moves=0;
                for(int i=0;i<clip.Frames;i++){
                    bool painted=false,changed=false;
                    for(int l=0;l<clip.Depth;l++){
                        int start=l*clip.Size;
                        if(clip.Decode(i,l,buf)){
                            painted=true;
                            if(!prev.AsSpan(start,buf.Length).SequenceEqual(buf))changed=true;
                            Buffer.BlockCopy(buf,0,prev,start,buf.Length);
                        }else{
                            if(!changed)for(int j=0;j<buf.Length;j++)if(prev[start+j]!=0){changed=true;break;}
                            Array.Clear(prev,start,buf.Length);
                        }
                    }
                    if(painted)populated++;
                    if(changed&&i>0)moves++;
                    if(clip.Depth==2&&i>=clip.Peak-2&&i<=clip.Peak+5&&(!painted||!changed))
                        throw new Exception("受击窗口无变化 "+id+" / "+i);
                    frames++;
                }
                if(populated<8||moves<6)throw new Exception("演出静止 "+id);
                packs++;
            }
            if(packs!=75)throw new Exception("帧包数量不符 "+packs);
            Console.WriteLine("正式解码器通过 "+packs+" 个资源，共 "+frames+" 个时间帧。");
        }
    }
}
'@
Add-Type -TypeDefinition ($code + [Environment]::NewLine + $check)
[BetterSpellVfx.AssetCheck]::Run((Resolve-Path -LiteralPath $Folder).Path)
