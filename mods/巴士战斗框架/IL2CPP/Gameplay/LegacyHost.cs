// 仅供用正式版源码重新编译的游戏侧模块。这里不装载旧 DLL，不安装或代替战斗补丁。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using BepInEx.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BusCombat.Gameplay
{
    // 由游戏侧主线程按清单顺序启动。所有 Awake 完成后，再开始派发帧事件。
    public static class LegacyHost
    {
        private sealed class Entry
        {
            internal readonly BaseUnityPlugin Plugin;
            internal readonly Action Awake, Enable, Start, Update, LateUpdate, Disable, Destroy;
            internal bool Started;

            internal Entry(BaseUnityPlugin plugin)
            {
                Plugin = plugin;
                Awake = Bind("Awake");
                Enable = Bind("OnEnable");
                Start = Bind("Start");
                Update = Bind("Update");
                LateUpdate = Bind("LateUpdate");
                Disable = Bind("OnDisable");
                Destroy = Bind("OnDestroy");
            }

            private Action Bind(string name)
            {
                var method = Plugin.GetType().GetMethod(name,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
                    null, Type.EmptyTypes, null);
                return method == null ? null : (Action)method.CreateDelegate(typeof(Action), Plugin);
            }

            internal void Close()
            {
                try { Disable?.Invoke(); }
                catch (Exception ex) { Plugin.Logger.LogError(ex); }
                try { Destroy?.Invoke(); }
                catch (Exception ex) { Plugin.Logger.LogError(ex); }
                try { Plugin.Close(); }
                catch (Exception ex) { Plugin.Logger.LogError(ex); }
                Chainloader.PluginInfos.Remove(Plugin.Info.Metadata.GUID);
            }
        }

        private static readonly List<Entry> Entries = new();

        // 隔离验证只在内存中修改配置。正常编辑器需要在启动插件前显式开启写回。
        public static bool AllowConfigWrites { get; set; }

        public static string Location(Assembly owner)
        {
            foreach (var info in Chainloader.PluginInfos.Values)
                if (info.Instance.GetType().Assembly == owner) return info.Location;
            return owner.Location;
        }

        internal static void RequireMainThread()
        {
            if (!PlayerLoopHelper.IsMainThread)
                throw new InvalidOperationException("插件生命周期只能由 Unity 主线程调用");
        }

        public static void Start(Type pluginType, string dllLocation)
        {
            RequireMainThread();
            if (CoreHelper.IsInNetworkWorld) throw new InvalidOperationException("只允许在单机环境启用本地插件");
            if (pluginType == null || pluginType.IsAbstract || !typeof(BaseUnityPlugin).IsAssignableFrom(pluginType))
                throw new ArgumentException("插件入口类型无效", nameof(pluginType));
            var meta = pluginType.GetCustomAttribute<BepInPlugin>(false)
                ?? throw new InvalidOperationException("缺少插件标识 " + pluginType.FullName);
            if (Chainloader.PluginInfos.ContainsKey(meta.GUID)) throw new InvalidOperationException("重复启动 " + meta.GUID);
            foreach (var dependency in pluginType.GetCustomAttributes<BepInDependency>(false))
            {
                if (dependency.Flags == BepInDependency.DependencyFlags.SoftDependency) continue;
                if (!Chainloader.PluginInfos.TryGetValue(dependency.DependencyGUID, out var found) ||
                    (dependency.MinimumVersion != null && found.Metadata.Version < dependency.MinimumVersion))
                    throw new InvalidOperationException(meta.GUID + " 缺少所需版本的 " + dependency.DependencyGUID);
            }

            // 由宿主传入实际资源目录或原插件路径。内存加载的程序集没有物理 Location。
            if (string.IsNullOrWhiteSpace(dllLocation) || !Path.IsPathFullyQualified(dllLocation))
                throw new ArgumentException("需要资源根目录或插件 DLL 的绝对路径", nameof(dllLocation));
            string path = Path.GetFullPath(dllLocation);
            if (!path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                path = Path.Combine(path, "plugins", pluginType.Assembly.GetName().Name + ".dll");
            var plugin = (BaseUnityPlugin)Activator.CreateInstance(pluginType);
            plugin.Initialize(new PluginInfo(meta, path, plugin));
            var entry = new Entry(plugin);
            Chainloader.PluginInfos.Add(meta.GUID, plugin.Info);
            try
            {
                entry.Awake?.Invoke();
                entry.Enable?.Invoke();
                Entries.Add(entry);
            }
            catch
            {
                entry.Close();
                throw;
            }
        }

        public static void Tick(bool late)
        {
            RequireMainThread();
            if (Entries.Count == 0 || CoreHelper.IsInNetworkWorld) return;
            if (late) ConfigFile.Flush();
            for (int i = 0; i < Entries.Count; i++)
            {
                var entry = Entries[i];
#if BUS_WORKSHOP
                long begin = InterludeTiming.Begin();
#endif
                try
                {
                    if (!entry.Started)
                    {
                        if (late) continue;
                        entry.Start?.Invoke();
                        entry.Started = true;
                    }
                    (late ? entry.LateUpdate : entry.Update)?.Invoke();
                }
                catch (Exception ex)
                {
                    entry.Plugin.Logger.LogError(ex);
                    // 初始化失败时撤销该入口，避免每帧重复登记回调。
                    if (!entry.Started)
                    {
                        Entries.RemoveAt(i--);
                        entry.Close();
                    }
                }
#if BUS_WORKSHOP
                finally { InterludeTiming.End(begin, entry.Plugin, late); }
#endif
            }
        }

        public static void Stop()
        {
            RequireMainThread();
            EditorStatuses.Reset();
            for (int i = Entries.Count - 1; i >= 0; i--) Entries[i].Close();
            Entries.Clear();
            EditorNavigation.ReleaseAll();
            RuntimeConfigs.Clear();
            ConfigFile.Flush();
            AllowConfigWrites = false;
        }
    }

    // 只有调用 StartCoroutine 的模块需要 Unity 对象。普通插件不继承 MonoBehaviour，
    // 让游戏侧订阅负责原有生命周期，避免 Unity 再调用一次 Awake 或 Update。
    public sealed class LegacyCoroutineRunner : MonoBehaviour { }
}

namespace BepInEx
{
    using BusCombat.Gameplay;

    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class BepInPlugin : Attribute
    {
        public string GUID { get; }
        public string Name { get; }
        public Version Version { get; }
        public BepInPlugin(string guid, string name, string version)
        {
            if (string.IsNullOrWhiteSpace(guid) || guid.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                throw new ArgumentException("插件标识不可用于配置文件", nameof(guid));
            GUID = guid;
            Name = name;
            Version = new Version(version);
        }
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
    public sealed class BepInDependency : Attribute
    {
        public enum DependencyFlags { HardDependency = 1, SoftDependency = 2 }
        public string DependencyGUID { get; }
        public DependencyFlags Flags { get; }
        public Version MinimumVersion { get; }
        public BepInDependency(string guid, DependencyFlags flags = DependencyFlags.HardDependency)
        {
            DependencyGUID = guid;
            Flags = flags;
        }
        public BepInDependency(string guid, string version) : this(guid) => MinimumVersion = new Version(version);
    }

    public sealed class PluginInfo
    {
        public BepInPlugin Metadata { get; }
        public string Location { get; }
        public BaseUnityPlugin Instance { get; }
        internal PluginInfo(BepInPlugin metadata, string location, BaseUnityPlugin instance)
        {
            Metadata = metadata;
            Location = location;
            Instance = instance;
        }
    }

    public static class Paths
    {
        public static string GameRootPath => Path.GetDirectoryName(Application.dataPath);
        public static string BepInExRootPath => Path.Combine(GameRootPath, "BepInEx");
#if BUS_WORKSHOP
        public static string ConfigPath => Path.Combine(Application.persistentDataPath, "BusCombat", "config");
#else
        public static string ConfigPath => Path.Combine(BepInExRootPath, "config");
#endif
        public static string PluginPath => Path.Combine(BepInExRootPath, "plugins");
    }

    public abstract class BaseUnityPlugin
    {
        public PluginInfo Info { get; private set; }
        public ManualLogSource Logger { get; private set; }
        private ConfigFile config;
        private LegacyCoroutineRunner runner;
        private bool closed;

        public ConfigFile Config => config ??= new ConfigFile(Path.Combine(Paths.ConfigPath, Info.Metadata.GUID + ".cfg"), false);

        internal void Initialize(PluginInfo info)
        {
            Info = info;
            Logger = new ManualLogSource(info.Metadata.Name);
        }

        public Coroutine StartCoroutine(IEnumerator routine)
        {
            LegacyHost.RequireMainThread();
            if (closed) throw new ObjectDisposedException(Info.Metadata.GUID);
            if (routine == null) throw new ArgumentNullException(nameof(routine));
            if (runner == null)
            {
                var node = new GameObject("BusCoroutine." + Info.Metadata.GUID);
                try
                {
                    runner = (LegacyCoroutineRunner)node.AddComponent(typeof(LegacyCoroutineRunner));
                    if (runner == null) throw new InvalidOperationException("创建插件协程对象失败");
                    UnityEngine.Object.DontDestroyOnLoad(node);
                }
                catch { UnityEngine.Object.Destroy(node); throw; }
            }
            return runner.StartCoroutine(routine);
        }

        internal void Close()
        {
            closed = true;
            if (runner == null) return;
            runner.StopAllCoroutines();
            UnityEngine.Object.Destroy(runner.gameObject);
            runner = null;
        }
    }
}

namespace BepInEx.Bootstrap
{
    public static class Chainloader
    {
        public static Dictionary<string, PluginInfo> PluginInfos { get; } = new(StringComparer.Ordinal);
    }
}

namespace BepInEx.Logging
{
    public sealed class ManualLogSource
    {
        private readonly string prefix;
        public ManualLogSource(string name) => prefix = "[" + name + "] ";
        public void LogInfo(object value) => Debug.Log(prefix + value);
        public void LogWarning(object value) => Debug.LogWarning(prefix + value);
        public void LogError(object value) => Debug.LogError(prefix + value);
    }
}

namespace BepInEx.Configuration
{
    using BusCombat.Gameplay;

    public readonly struct ConfigDefinition : IEquatable<ConfigDefinition>
    {
        public string Section { get; }
        public string Key { get; }
        public ConfigDefinition(string section, string key)
        {
            if (string.IsNullOrWhiteSpace(section) || string.IsNullOrWhiteSpace(key) ||
                section.IndexOfAny(new[] { '\r', '\n', '[', ']' }) >= 0 ||
                key.IndexOfAny(new[] { '\r', '\n', '=' }) >= 0)
                throw new ArgumentException("配置节或键无效");
            Section = section;
            Key = key;
        }
        public bool Equals(ConfigDefinition other) => Section == other.Section && Key == other.Key;
        public override bool Equals(object other) => other is ConfigDefinition id && Equals(id);
        public override int GetHashCode() => unchecked((Section?.GetHashCode() ?? 0) * 397 ^ (Key?.GetHashCode() ?? 0));
    }

    public sealed class ConfigEntry<T>
    {
        private T currentValue;
        private readonly Action<T> set;
        internal ConfigEntry(T initial, Action<T> set)
        {
            currentValue = initial;
            this.set = set;
        }
        public T Value
        {
            get => currentValue;
            set { set(value); currentValue = value; }
        }
    }

    // 心、心外观及领域沿用已有 UTF-8 配置。读取或绑定缺省值不会创建或改写文件。
    public sealed class ConfigFile
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly HashSet<ConfigFile> Pending = new();
        private readonly Dictionary<ConfigDefinition, object> entries = new();
        private readonly Dictionary<ConfigDefinition, string> values = new();
        private readonly string path;
        private readonly bool writable = LegacyHost.AllowConfigWrites;
        private string original;
        private bool changed, warned;
        public bool SaveOnConfigSet { get; set; } = true;

        public ConfigFile(string configPath, bool saveOnInit)
        {
            path = Path.GetFullPath(configPath);
            if (!File.Exists(path)) return;
            original = File.ReadAllText(path, Utf8);
            string section = null;
            using var reader = new StringReader(original);
            while (reader.ReadLine() is string line)
            {
                string text = line.Trim();
                if (Header(text, out string next)) section = next;
                else if (TryKey(section, text, out var id, out string value)) values[id] = value;
            }
        }

        private static bool Header(string text, out string section)
        {
            section = text.Length > 2 && text[0] == '[' && text[text.Length - 1] == ']'
                ? text.Substring(1, text.Length - 2).Trim() : null;
            return section != null;
        }

        private static bool TryKey(string section, string text, out ConfigDefinition id, out string value)
        {
            id = default;
            value = null;
            int split = text.IndexOf('=');
            if (section == null || split <= 0 || text[0] == '#' || text[0] == ';') return false;
            id = new ConfigDefinition(section, text.Substring(0, split).Trim());
            value = text.Substring(split + 1).Trim();
            return true;
        }

        private static string Unescape(string value)
        {
            var result = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] != '\\' || i + 1 >= value.Length) { result.Append(value[i]); continue; }
                char c = value[++i];
                switch (c)
                {
                    case 'n': result.Append('\n'); break;
                    case 'r': result.Append('\r'); break;
                    case 't': result.Append('\t'); break;
                    case '\\': result.Append('\\'); break;
                    default: result.Append('\\').Append(c); break;
                }
            }
            return result.ToString();
        }

        private static string Encode<T>(T value)
        {
            if (value is string text) return text.Replace("\\", "\\\\").Replace("\n", "\\n")
                .Replace("\r", "\\r").Replace("\t", "\\t");
            if (value is float number) return number.ToString("R", CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        }

        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = null)
        {
            var id = new ConfigDefinition(section, key);
            if (entries.TryGetValue(id, out var bound)) return (ConfigEntry<T>)bound;
            var initial = defaultValue;
            if (values.TryGetValue(id, out string raw))
            {
                if (typeof(T) == typeof(string)) initial = (T)(object)Unescape(raw);
                else if (typeof(T) == typeof(int) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                    initial = (T)(object)i;
                else if (typeof(T) == typeof(float) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
                    initial = (T)(object)f;
                else if (typeof(T) == typeof(bool) && bool.TryParse(raw, out bool b)) initial = (T)(object)b;
                else Debug.LogWarning("配置值无效，保留文件原值并采用默认值 " + section + "/" + key);
            }
            var entry = new ConfigEntry<T>(initial, value =>
            {
                string data = Encode(value);
                if (values.TryGetValue(id, out var old) && old == data) return;
                values[id] = data;
                Changed();
            });
            entries.Add(id, entry);
            return entry;
        }

        public bool Remove(ConfigDefinition id)
        {
            bool found = entries.Remove(id);
            if (!values.Remove(id)) return found;
            Changed();
            return true;
        }

        private void Changed()
        {
            changed = true;
            // 一次编辑可能变更多个键，只在显式保存或本帧结束时写一次。
            if (SaveOnConfigSet) Pending.Add(this);
        }

        internal static void Flush()
        {
            foreach (var file in Pending)
            {
                try { file.Write(); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
            Pending.Clear();
        }

        public void Save()
        {
            Pending.Remove(this);
            Write();
        }

        private void Write()
        {
            if (!changed) return;
            if (!writable || !LegacyHost.AllowConfigWrites)
            {
                if (!warned) Debug.LogWarning("本次验证只在内存中更改配置 " + Path.GetFileName(path));
                warned = true;
                return;
            }
            string output = Render();
            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            string temp = Path.Combine(dir, Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    created = true;
                    using var writer = new StreamWriter(stream, Utf8);
                    writer.Write(output);
                }
                if (original == null) File.Move(temp, path);
                else
                {
                    if (File.ReadAllText(path, Utf8) != original)
                        throw new IOException("配置已被其他程序修改，取消覆盖 " + path);
                    File.Replace(temp, path, null);
                }
                original = output;
                changed = false;
            }
            finally { if (created && File.Exists(temp)) File.Delete(temp); }
        }

        // 未使用的键、未知字段和注释也要保留。删除最后一个键时移除节名，
        // 否则 HeartStore 和 DomainStore 下次扫描会把空节识别成新角色。
        private string Render()
        {
            var remaining = new Dictionary<ConfigDefinition, string>(values);
            var sections = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in values.Keys) sections.Add(id.Section);
            var output = new StringBuilder();
            string section = null;
            void AppendNew()
            {
                if (section == null) return;
                foreach (var item in values)
                    if (item.Key.Section == section && remaining.Remove(item.Key))
                        output.Append(item.Key.Key).Append(" = ").AppendLine(item.Value);
            }
            using var reader = new StringReader(original ?? "");
            while (reader.ReadLine() is string line)
            {
                string text = line.Trim();
                if (Header(text, out var next))
                {
                    AppendNew();
                    section = next;
                    if (sections.Contains(section)) output.AppendLine(line);
                }
                else if (TryKey(section, text, out var key, out var old))
                {
                    if (remaining.TryGetValue(key, out var value))
                    {
                        output.AppendLine(value == old ? line : key.Key + " = " + value);
                        remaining.Remove(key);
                    }
                }
                else output.AppendLine(line);
            }
            AppendNew();
            foreach (var name in sections)
            {
                bool newSection = false;
                foreach (var id in remaining.Keys)
                    if (id.Section == name) { newSection = true; break; }
                if (!newSection) continue;
                section = name;
                output.AppendLine().Append('[').Append(name).AppendLine("]");
                AppendNew();
            }
            return output.ToString();
        }
    }
}

namespace BusCombat.Gameplay
{
    using UnityEngine.EventSystems;

    // UGUI 的方向导航和提交都受此开关控制，鼠标与文本输入仍由原版处理。
    // 每个编辑窗在打开和更新时续用同一份持有记录，最后一个窗口退出时才恢复原设置。
    public static class EditorNavigation
    {
        private static readonly HashSet<object> Windows = new();
        private static EventSystem system;
        private static bool previous;

        public static void Hold(object window)
        {
            Windows.Add(window);
            var current = EventSystem.current;
            if (!ReferenceEquals(current, system))
            {
                Restore();
                system = current;
                previous = current != null && current.sendNavigationEvents;
            }
            if (system != null && system.sendNavigationEvents) system.sendNavigationEvents = false;
        }

        public static void Release(object window)
        {
            if (Windows.Remove(window) && Windows.Count == 0) Restore();
        }

        internal static void ReleaseAll()
        {
            Windows.Clear();
            Restore();
        }

        private static void Restore()
        {
            if (system != null && system.sendNavigationEvents != previous) system.sendNavigationEvents = previous;
            system = null;
        }
    }
}

namespace BusCombat.Gameplay
{
    using System.Runtime.CompilerServices;
    using BattleSkillEvent;
    using Game.SkillData;
    using MOD;

    // 配置工厂和资源缓存始终持有原表。只在运行时读取 Config 时交给调用者扩展后的视图。
    // 按原表对象区分配置代次，重载或同号临时技能不会套用上一个对象的动作。
    public static class RuntimeConfigs
    {
        private static ConditionalWeakTable<BattleSkillTableData, BattleSkillTableData> skills = new();
        private static ConditionalWeakTable<BuffTableData, Cleanup> cleanups = new();
        private static readonly MethodInfo Clone = typeof(object).GetMethod("MemberwiseClone",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static T Copy<T>(T value) where T : class => (T)Clone.Invoke(value, null);

        private static void Bind(Type type, string callback)
        {
            HookRegistry.Register("ttrpg.bus-combat.runtime-configs", type.GetProperty("Config").GetGetMethod(),
                typeof(RuntimeConfigs).GetMethod(callback, BindingFlags.NonPublic | BindingFlags.Static), "Postfix", 400);
        }

        public static bool HasSkill(BattleSkillTableData source) =>
            source != null && skills.TryGetValue(source, out _);

        public static BattleSkillTableData Skill(BattleSkillTableData source)
        {
            if (skills.TryGetValue(source, out var view)) return view;
            Bind(typeof(BattleSkillData), nameof(ReadSkill));
            view = Copy(source);
            if (source.ShowCheck != null) view.ShowCheck = new List<BattleSkillBaseCheck>(source.ShowCheck);
            if (source.EffectList != null)
            {
                view.EffectList = new List<BattleSkillEffectData>(source.EffectList.Count);
                foreach (var effect in source.EffectList)
                {
                    if (effect == null) { view.EffectList.Add(null); continue; }
                    var step = Copy(effect);
                    if (effect.EffectOption != null) step.EffectOption = new List<BattleSkillBaseOption>(effect.EffectOption);
                    view.EffectList.Add(step);
                }
            }
            skills.Add(source, view);
            return view;
        }

        private static void ReadSkill(ref BattleSkillTableData __result)
        {
            if (__result != null && skills.TryGetValue(__result, out var view)) __result = view;
        }

        private sealed class Cleanup
        {
            internal int Index;
            internal BuffEventData Event;
            internal BuffTableData View;
        }

        public static bool HasCleanup(BuffTableData source) => cleanups.TryGetValue(source, out _);

        public static void AddCleanup(BuffTableData source, BuffEventData cleanup)
        {
            if (HasCleanup(source)) return;
            Bind(typeof(BuffData), nameof(ReadBuff));
            cleanups.Add(source, new Cleanup { Index = source.Events.Count, Event = cleanup });
        }

        private static void ReadBuff(ref BuffTableData __result)
        {
            if (__result == null || !cleanups.TryGetValue(__result, out var cleanup)) return;
            // 建表时清理事件之后还会追加理智消耗、退场事件，首次读取时再拷贝完整列表。
            if (cleanup.View == null)
            {
                var view = Copy(__result);
                view.Events = new List<BuffEventData>(__result.Events);
                view.Events.Insert(Math.Min(cleanup.Index, view.Events.Count), cleanup.Event);
                cleanup.View = view;
            }
            __result = cleanup.View;
        }

        internal static void Clear()
        {
            skills = new();
            cleanups = new();
        }
    }
}
