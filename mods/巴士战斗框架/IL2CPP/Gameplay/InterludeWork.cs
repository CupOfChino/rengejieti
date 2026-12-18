using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MOD;
using UnityEngine;
using Clock = System.Diagnostics.Stopwatch;

namespace BusCombat.Gameplay
{
    // 只预读配置。原版 Open / Init 仍负责完整性、存档、角色和 UI 的时序。
    public static class InterludeWork
    {
        static string loader;
        static List<ResloadFileData> files;
        static readonly List<string> warm=new();
        static int next, read, skipped, seen;
        static string workshopRoot;
        static long total, peak;
        static bool entering, stopped;
        static float readyAt;
        static Task<InterludeData> reading;
        static long requested, wait;
        internal static void Setup(string workshop)
        {
            loader=Path.GetFullPath(Path.Combine(workshop,"3857858378"));
            workshopRoot=Path.GetFullPath(workshop).Replace('\\','/').TrimEnd('/')+"/";
            files=null;
            scan=null;
            warm.Clear();
            next=read=skipped=seen=0;
            total=peak=wait=0;
            reading=null;
            stopped=entering=false;
            readyAt=0;
        }

        internal static bool Manual(string path)
        {
            if (loader==null || string.IsNullOrEmpty(path)) return false;
            try
            {
                string name=Path.GetFileName(path);
                return (name.Equals("README_EN.txt",StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("README_中文说明.txt",StringComparison.OrdinalIgnoreCase)) &&
                    loader.Equals(Path.GetDirectoryName(Path.GetFullPath(path)),StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        // 144 的 CheckFolderCanMatch("TextModule") 恒为 false。LoadUGCFiles 会将其他
        // 工厂的表也交给 AllInterlude。只识别工坊标准工程里的专属目录，旧版散装文件仍交原版。
        static readonly HashSet<string> otherTables=new(StringComparer.OrdinalIgnoreCase) {
            "BattleSkill","Buff","Career","Charator","ExploreInitiativeSkill","ExtraAnim","Item",
            "ItemProcess","Magic","MonsterBattleSkill","MythicalItem","PartnerData","RoleModel",
            "SceneTemplate","Speaker","TermData","Trait"
        };
        const string config="/Project_Depersonal/Assets/Resources/Config/";
        enum Entry { Other, Keep, Text }
        static Entry Classify(ResloadFileData file)
        {
            if(string.IsNullOrEmpty(file?.FilePath) || !file.FilePath.EndsWith(".txt",StringComparison.OrdinalIgnoreCase))
                return Entry.Keep;
            string path=file.FilePath.Replace('\\','/');
            int end=path.LastIndexOf('/');
            if(end<0 || path.IndexOf("/../",StringComparison.Ordinal)>=0) return Entry.Keep;
            int start=path.LastIndexOf(config,StringComparison.OrdinalIgnoreCase);
            if(start>=0 && workshopRoot!=null && path.StartsWith(workshopRoot,StringComparison.OrdinalIgnoreCase))
            {
                start+=config.Length;
                if(path.IndexOf("Game/",start,StringComparison.OrdinalIgnoreCase)==start && end>start+5)
                {
                    string folder=path.Substring(start+5,end-start-5);
                    if(otherTables.Contains(folder)) return Entry.Other;
                    if(folder.Equals("TextModule",StringComparison.OrdinalIgnoreCase)) return Entry.Text;
                }
                if(path.IndexOf("GameModules/",start,StringComparison.OrdinalIgnoreCase)==start)
                {
                    int moduleEnd=path.IndexOf('/',start+12);
                    if(moduleEnd>start+12 && end>moduleEnd &&
                       string.Equals(path.Substring(moduleEnd+1,end-moduleEnd-1),"Room",StringComparison.OrdinalIgnoreCase))
                        return Entry.Other;
                    if(end==moduleEnd && path.EndsWith("/ModuleForm.txt",StringComparison.OrdinalIgnoreCase)) return Entry.Other;
                }
                return Entry.Keep;
            }
            // 本体标准目录可预读。其他库、云存档及非标准散装路径均不剔除。
            if(path.Substring(0,end).EndsWith("/Config/Game/TextModule",StringComparison.OrdinalIgnoreCase))
                return Entry.Text;
            return Entry.Keep;
        }

        sealed class Scan
        {
            internal readonly List<ResloadFileData> Source;
            internal readonly List<ResloadFileData> Keep=new();
            internal int Manuals,Other;
            internal long Cost,Peak;
            readonly HashSet<string> names=new(StringComparer.OrdinalIgnoreCase);
            readonly HashSet<string> duplicates=new(StringComparer.OrdinalIgnoreCase);
            readonly List<string> candidates=new();
            List<ResloadFileData>.Enumerator entries;

            internal Scan(List<ResloadFileData> source)
            {
                Source=source;
                entries=source.GetEnumerator();
            }
            internal bool Step(bool opening)
            {
                long start=Clock.GetTimestamp();
                for(int i=0;;i++)
                {
                    if(!opening && i>0 && (i>=96 || Clock.GetTimestamp()-start>=Clock.Frequency/1000))
                    { Measure(start); return false; }
                    if(!entries.MoveNext())break;
                    var file=entries.Current;
                    var kind=Classify(file);
                    if(kind==Entry.Other){Other++;continue;}
                    if(kind==Entry.Keep && Manual(file?.FilePath)){Manuals++;continue;}
                    Keep.Add(file);
                    if(opening || string.IsNullOrEmpty(file?.FileName))continue;
                    if(!names.Add(file.FileName))duplicates.Add(file.FileName);
                    if(kind==Entry.Text)candidates.Add(file.FileName);
                }
                if(!opening)
                {
                    warm.Clear();
                    foreach(string name in candidates)if(!duplicates.Contains(name))warm.Add(name);
                    next=read=skipped=0;
                    total=peak=wait=0;
                }
                Measure(start);
                return true;
            }
            void Measure(long start)
            {
                long elapsed=Clock.GetTimestamp()-start;
                Cost+=elapsed;
                Peak=Math.Max(Peak,elapsed);
            }
        }
        static Scan scan;
        static BaseFactory<InterludeData> Table(bool opening=false)
        {
            if (!Singleton<ResManager>.HasInstance) return null;
            var factory=Singleton<ResManager>.Instance.Data?.AllInterlude;
            var list=factory?.LoadFileDatas;
            if (list==null || list.Count==0) return null;
            if (!opening && ReferenceEquals(list,files) && list.Count==seen) return factory;
            if (scan==null || !ReferenceEquals(scan.Source,list))scan=new Scan(list);
            var current=scan;
            try
            {
                if(!current.Step(opening))return null;
            }
            catch(InvalidOperationException)
            {
                // 分帧期间原版重装了同一份列表，丢弃未发布的部分结果。
                scan=null;
                if(!opening)return null;
                current=new Scan(list);
                current.Step(true);
            }
            scan=null;
            // 整批完成后才切换这一张表，不原地移除，不改变其他工厂及加载顺序。
            if(current.Keep.Count>0 && current.Keep.Count!=list.Count)factory.LoadFileDatas=current.Keep;
            files=factory.LoadFileDatas;
            seen=files.Count;
            if(!opening || current.Manuals+current.Other>0)
                Debug.Log($"[BusInterlude] 幕间清单 {list.Count} → {seen}，其他表 {current.Other}，说明 {current.Manuals}，预读 {warm.Count}，筛选 {Ms(current.Cost):F1} ms，峰值 {Ms(current.Peak):F1} ms");
            return factory;
        }

        internal static void Idle(bool quiet)
        {
            if (reading!=null && reading.IsCompleted) CompleteRead(reading);
            if (entering || stopped || reading!=null) return;
            if (!quiet) { readyAt=0; return; }
            if (readyAt==0) { readyAt=Time.realtimeSinceStartup+1f; return; }
            if (Time.realtimeSinceStartup<readyAt) return;
            try
            {
                var factory=Table();
                if (factory==null || next>=warm.Count) return;
                string name=warm[next++];
                requested=Clock.GetTimestamp();
                // 大型工坊模组的单个文本也可达数 MB。异步读取只允许一个在途项。
                reading=factory.GetConfigByAsync(name);
                long cost=Clock.GetTimestamp()-requested;
                total+=cost;
                peak=Math.Max(peak,cost);
                if (cost>Clock.Frequency/125) readyAt=Time.realtimeSinceStartup+.25f;
                if (reading!=null && reading.IsCompleted) CompleteRead(reading);
            }
            catch (Exception e) { stopped=true; Debug.LogWarning("[BusInterlude] 预读停止，交回原版 "+e.Message); }
        }

        static double Ms(long ticks)=>ticks*1000d/Clock.Frequency;
        static void CompleteRead(Task<InterludeData> item)
        {
            if(!ReferenceEquals(reading,item))return;
            reading=null;
            wait+=Clock.GetTimestamp()-requested;
            if(item.Status==TaskStatus.RanToCompletion && item.Result!=null)read++;
            else { _=item.Exception; skipped++; }
            if(next==warm.Count)Report();
        }
        // 打开时只衔接已经开始的那一笔，防止和原版 GetAll 同时写入同张表。
        public static bool CanLoadNow(ref Task result)
        {
            var item=reading;
            if(item==null)return true;
            if(item.IsCompleted){CompleteRead(item);return true;}
            result=ContinueLoad(item);
            return false;
        }
        static async Task ContinueLoad(Task<InterludeData> item)
        {
            try { await item; } catch { /* 交回原生 GetAll 重试 */ }
            CompleteRead(item);
            await InterludeControl.LoadAllInterludeData();
        }
        static void Report()=>Debug.Log($"[BusInterlude] 提前查询 {next}/{warm.Count}，命中 {read}，未命中 {skipped}，发起合计 {Ms(total):F1} ms，峰值 {Ms(peak):F1} ms，含轮询等待 {Ms(wait):F1} ms");
        public static long Begin(string phase)
        {
            if (phase=="Open" || phase=="LoadAllInterludeData")
            {
                entering=true;
                if (phase=="Open") Report();
                // 部分配置在标题后才追加。首次真正读取前再次按完整目录核对。
                if (phase=="LoadAllInterludeData")
                {
                    var factory=Table(true);
                    if(factory!=null)Debug.Log($"[BusInterlude] 进入时已缓存 {factory.Data.GetAll().Count}/{files.Count}");
                }
            }
            return Clock.GetTimestamp();
        }

        // 旁路观察，不提前令面板就绪。
        public static void Observe(string phase,long start,Task original)
        {
            if (start==0) return;
            long sync=Clock.GetTimestamp()-start;
            if (original==null || original.IsCompleted) Finish(phase,start,sync,original);
            else _=After(phase,start,sync,original);
        }
        static async Task After(string phase,long start,long sync,Task original)
        {
            try { await original; }
            catch { /* 异常仍由等待原任务的游戏处理。 */ }
            Finish(phase,start,sync,original);
        }
        static void Finish(string phase,long start,long sync,Task original)
        {
            Debug.Log($"[BusInterlude] {phase} 同步 {Ms(sync):F1} ms，含等待 {Ms(Clock.GetTimestamp()-start):F1} ms，{original?.Status}");
        }
    }

#if BUS_WORKSHOP
    // 仅在标题、大厅、幕间切换窗口汇总。记录最慢调用，不逐帧写日志或输出角色资料。
    static class InterludeTiming
    {
        static int state=-1, frames;
        static long since,last,slow,gap;
        static object source;
        static System.Reflection.MethodBase target;
        static bool late, recording;
        internal static long Begin()=>recording?Clock.GetTimestamp():0;
        internal static void End(long start,object plugin,bool isLate)
        {
            if(start==0)return;
            long cost=Clock.GetTimestamp()-start;
            if(cost<=slow)return;
            slow=cost; source=plugin; late=isLate; target=null;
        }
        internal static void End(long start,System.Reflection.MethodInfo call,System.Reflection.MethodBase method)
        {
            if(start==0)return;
            long cost=Clock.GetTimestamp()-start;
            if(cost<=slow)return;
            slow=cost; source=call; target=method;
        }
        static string Phase(int value)=>value switch {1=>"标题",2=>"大厅",3=>"幕间",4=>"加载",_=>"过渡"};
        static void Flush(long now)
        {
            if (frames==0) return;
            string name=target!=null ? target.DeclaringType.Name+"."+target.Name+" / "+((System.Reflection.MethodInfo)source).DeclaringType.FullName :
                source!=null ? source.GetType().Name+(late?".LateUpdate":".Update") : "无";
            Debug.Log($"[BusInterlude] {Phase(state)} 采样 {frames} 帧，{(now-since)*1000d/Clock.Frequency:F0} ms，帧间隔峰值 {gap*1000d/Clock.Frequency:F1} ms，最慢回调 {name} {slow*1000d/Clock.Frequency:F1} ms");
        }
        internal static void Sample()
        {
            bool loading=PrefabSingleton<UILoadingPanel>.HasInstance && PrefabSingleton<UILoadingPanel>.Instance.IsOpen ||
                PrefabSingleton<UIRescourseLoadingPanel>.HasInstance && PrefabSingleton<UIRescourseLoadingPanel>.Instance.IsOpen;
            int current=loading?4:
                PrefabSingleton<UIInterludePanel>.HasInstance && PrefabSingleton<UIInterludePanel>.Instance.IsOpen?3:
                PrefabSingleton<UINetMainPanel>.HasInstance && PrefabSingleton<UINetMainPanel>.Instance.IsOpen?2:
                PrefabSingleton<UILoginPanel>.HasInstance && PrefabSingleton<UILoginPanel>.Instance.IsOpen?1:0;
            long now=Clock.GetTimestamp();
            if (last!=0) gap=Math.Max(gap,now-last);
            if (state!=current || recording && now-since>=Clock.Frequency*8)
            {
                if (recording) Flush(now);
                recording=state!=current;
                state=current; since=now; frames=0; gap=slow=0; source=target=null;
            }
            if (recording) frames++;
            last=now;
            InterludeWork.Idle(HookRegistry.ConfigNotified && (current==1 || current==2));
        }
        internal static void Close() { if(recording) Flush(Clock.GetTimestamp()); state=-1; last=0; recording=false; }
    }
#endif

    // 两个编辑器只在打开期间推进同一份目录。已选状态通过 GetConfig(id) 单独回显。
    public static class EditorStatuses
    {
        static BuffResFactory factory;
        static List<ResloadFileData> files;
        static List<BuffTableData> loaded;
        static readonly HashSet<int> ids=new();
        static readonly HashSet<string> names=new(StringComparer.Ordinal);
        static readonly List<BuffTableData> rows=new();
        static int count,cursor,file,frame=-1,misses,queries;
        static long total,peak;
        static Task<BuffTableData> pending;
        public static int Generation { get; private set; }
        public static IReadOnlyList<BuffTableData> Rows=>rows;
        public static bool Ready { get; private set; }

        internal static void Reset()
        {
            Generation++;
            Ready=false; rows.Clear(); ids.Clear(); names.Clear();
            factory=null; files=null; loaded=null;
            if (pending!=null) _=Drain(pending);
            pending=null; cursor=file=misses=queries=0; total=peak=0;
        }
        static async Task Drain(Task<BuffTableData> task)
        {
            try { await task; } catch { }
        }
        static void Add(BuffTableData cfg)
        {
            if(cfg==null || cfg.Id<=0 || !ids.Add(cfg.Id))return;
            rows.Add(cfg);
            names.Add(cfg.GetConfigName());
        }
        public static void Step()
        {
            if (frame==Time.frameCount || CoreHelper.IsInNetworkWorld || !Singleton<ResManager>.HasInstance)return;
            frame=Time.frameCount;
            var current=Singleton<ResManager>.Instance.Data?.BuffFactory;
            var list=current?.LoadFileDatas;
            if (list==null || current.Data==null)return;
            if (factory!=current || files!=list || count!=list.Count)
            {
                Reset(); factory=current; files=list; count=list.Count;
                loaded=new List<BuffTableData>(factory.Data.GetAll());
            }
            if (Ready)return;
            long start=Clock.GetTimestamp();
            for(int i=0;i<32;i++)
            {
                if (i!=0 && Clock.GetTimestamp()-start>=Clock.Frequency/1000) break;
                if (pending!=null)
                {
                    if (!pending.IsCompleted)break;
                    var task=pending; pending=null;
                    if (task.Status==TaskStatus.RanToCompletion && task.Result!=null)Add(task.Result);
                    else { _=task.Exception; misses++; }
                }
                else if(cursor<loaded.Count)Add(loaded[cursor++]);
                else if(file<count)
                {
                    var name=files[file++]?.FileName;
                    if(string.IsNullOrEmpty(name) || !names.Add(name))continue;
                    try { queries++; pending=factory.GetConfigByAsync(name); }
                    catch { misses++; }
                }
                else { Ready=true; loaded=null; break; }
            }
            long cost=Clock.GetTimestamp()-start; total+=cost; peak=Math.Max(peak,cost);
            if(Ready)Debug.Log($"[BusInterlude] 编辑器状态目录 {count} 项，查询 {queries}，唯一 {rows.Count}，失败 {misses}，分帧同步合计 {total*1000d/Clock.Frequency:F1} ms，峰值 {peak*1000d/Clock.Frequency:F1} ms");
        }
    }
}
