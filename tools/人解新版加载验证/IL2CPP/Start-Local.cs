// 仅启动当前机器的单机开发副本，不复制工坊内容、不运行测试脚本。
using System;
using System.IO;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

internal static class StartLocal
{
    static string Hash(string file)
    {
        using (var input=File.OpenRead(file))
        using (var alg=SHA256.Create())
            return BitConverter.ToString(alg.ComputeHash(input)).Replace("-","");
    }

    static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    [DataContract]
    sealed class HotfixState
    {
        [DataMember(IsRequired=true)] public int launcherContract;
        [DataMember(IsRequired=true)] public string platform;
        [DataMember(IsRequired=true)] public string branch;
        [DataMember(IsRequired=true)] public string appVersion;
        [DataMember(IsRequired=true)] public long buildId;
        [DataMember(IsRequired=true)] public long codeAssetBuildId;
    }

    // 与 Resolve-GameCode.ps1 一致。安装包更新后 buildId 可为零，旧 code 目录可能仍有上版残留。
    static string CodeDirectory(string root, string hotfix)
    {
        string data=Path.Combine(root,"Depersonalization-Release_Data");
        string baseline=Path.Combine(data,"StreamingAssets","HotfixBaseline","pc");
        string path=Path.Combine(hotfix,"hotfix_state.json");
        if(!File.Exists(path)) return baseline;
        HotfixState state;
        using(var file=File.OpenRead(path))
            state=(HotfixState)new DataContractJsonSerializer(typeof(HotfixState)).ReadObject(file);
        const string stale="游戏与本机热更版本不一致，请从 Steam 更新游戏后重新核对单机版。";
        Version version;
        Check(state!=null && state.launcherContract==2 && state.platform=="pc" && state.branch=="release" &&
            Version.TryParse(state.appVersion,out version) && version.Build>=0 && version.Revision<0 &&
            state.codeAssetBuildId>=0 && state.codeAssetBuildId<=int.MaxValue &&
            state.buildId>=0 && state.buildId<=int.MaxValue,stale);
        var binary=Encoding.GetEncoding(28591);
        string token=binary.GetString(BitConverter.GetBytes(state.appVersion.Length))+state.appVersion+'\0';
        using(var reader=new BinaryReader(File.OpenRead(Path.Combine(data,"globalgamemanagers"))))
            Check(binary.GetString(reader.ReadBytes(65536)).IndexOf(token,StringComparison.Ordinal)>=0,stale);
        return state.codeAssetBuildId==0 ? baseline : Path.Combine(hotfix,"code","pc");
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool check=args.Length==1 && args[0]=="--check";
        try
        {
            string root=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            Check(root.EndsWith(@"\Depersonalization\本地Mod测试\巴士单机本地版",StringComparison.OrdinalIgnoreCase),
                "请从人格解体的“本地Mod测试”目录打开巴士单机本地版。");
            string original=Directory.GetParent(root).Parent.FullName;
            string bin="Depersonalization-Release.exe";
            string bep=Path.Combine(root,"BepInEx");
            string local=Path.Combine(bep,"BusLocal");
            Check(Process.GetProcessesByName(Path.GetFileNameWithoutExtension(bin)).Length==0,"游戏还在运行，请退出后再打开。");
            Check(Process.GetProcessesByName("steam").Length>0,"请先登录 Steam，再打开巴士单机本地版。");
            Check(!File.Exists(Path.Combine(bep,"plugins","LocalBattleProbe.dll")) &&
                !Directory.Exists(Path.Combine(bep,"BusModules")) &&
                File.Exists(Path.Combine(bep,"plugins","Bus","BusCombat.Runtime.dll")) &&
                File.Exists(Path.Combine(root,"winhttp.dll")),"副本仍在调试或安装不完整，请重新生成单机版。");
            const string old="游戏或本地代码已经更新，请先重新核对巴士模组。原版可从 Steam 启动。";
            foreach(string file in new[]{bin,"UnityPlayer.dll","GameAssembly.dll"})
                Check(Hash(Path.Combine(original,file))==Hash(Path.Combine(root,file)),old);
            string hotfix=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"..\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate"));
            string data=CodeDirectory(root,hotfix);
            string installed=CodeDirectory(original,hotfix);
            var names=new HashSet<string>(StringComparer.Ordinal){"Project.Scripts.Runtime.dll.bytes","Project.Data.Runtime.dll.bytes",
                 "Assembly-CSharp.dll.bytes","Project.ES3.Generated.dll.bytes","RTSLTypeModel.dll.bytes"};
            foreach(string line in File.ReadAllLines(Path.Combine(local,"pc","runtime.txt")))
            {
                var cols=line.Split(' ');
                Check(cols.Length==3 && names.Remove(cols[0]) &&
                    Hash(Path.Combine(installed,cols[0]))==cols[1] &&
                    (installed==data || Hash(Path.Combine(data,cols[0]))==cols[2]) &&
                    Hash(Path.Combine(local,"pc",cols[0]))==cols[2],old);
            }
            Check(names.Count==0,old);
            names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in File.ReadAllLines(Path.Combine(local,"gameplay.tsv")))
            {
                var cols=line.Split('\t');
                Check(cols.Length==4 && Path.GetFileName(cols[0])==cols[0] && names.Add(cols[0]) &&
                    Hash(Path.Combine(local,cols[0]+".dll.bytes"))==cols[1] &&
                    File.Exists(Path.Combine(local,cols[0]+".assets")) &&
                    Directory.Exists(Path.GetDirectoryName(cols[3])),"本地模组或资源路径不完整，请重新构建。");
            }
            Check(names.Count==8,"本地模组清单缺项。");
            if(check) return 0;
            var start=new ProcessStartInfo(Path.Combine(root,bin),"-logFile BusPlayer.log");
            start.UseShellExecute=false;
            start.WorkingDirectory=root;
            start.EnvironmentVariables["SteamAppId"]="1477070";
            start.EnvironmentVariables["SteamGameId"]="1477070";
            Process.Start(start);
            return 0;
        }
        catch(Exception e)
        {
            if(check) {Console.Error.WriteLine(e.Message);return 1;}
            MessageBox.Show(e.Message,"巴士单机本地版",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            return 1;
        }
    }
}
