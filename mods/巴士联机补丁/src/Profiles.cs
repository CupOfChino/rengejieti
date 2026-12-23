using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace BusCoop
{
    // 只读取本机当前调查员的数值。名字、原状态编号、素材路径和其他角色配置都不进入协议。
    internal static class Profiles
    {
        internal const byte Heart = 1, Domain = 2;
        internal static Schema Create(string root, bool heart, bool domain, Func<int, bool> hasTrait, byte characters = 0)
        {
            var rules = new List<Rule>();
            if (heart) rules.Add(new Rule(Heart, k => hasTrait(880901)
                ? ReadHeart(Find(root, "XinEditor", "hearts.cfg", "heart_", k)) : Array.Empty<int>(), CheckHeart));
            if (domain) rules.Add(new Rule(Domain, k => hasTrait(881001)
                ? ReadDomain(Find(root, "CustomBattleBg", "profiles.cfg", "domain_", k)) : Array.Empty<int>(), CheckDomain));
            return new Schema(rules, characters);
        }
        sealed class Section : Dictionary<string, string>
        {
            internal string Text(string key) => TryGetValue(key, out string v) ? v : "";
            internal int Int(string key, int fallback = 0) =>
                TryGetValue(key, out string raw) ? Number(raw) : fallback;
            internal int Flag(string key) => TryGetValue(key, out string raw) && bool.Parse(raw) ? 1 : 0;
        }
        static int Number(string raw) => int.Parse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture);

        static Section Find(string root, string dir, string name, string prefix, string key)
        {
            string path = Path.Combine(root, dir, name);
            if (!File.Exists(path)) return null;
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            Wire.Check(f.Length <= 2 * 1024 * 1024);
            using var reader = new StreamReader(f, new UTF8Encoding(false, true));
            Section current = null, found = null;
            void Finish()
            {
                if (current == null || current.Text("RoleKey") != key) return;
                Wire.Check(found == null);
                found = current;
            }
            while (reader.ReadLine() is string line)
            {
                line = line.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    Finish();
                    current = line.Substring(1, line.Length - 2).Trim().StartsWith(prefix, StringComparison.Ordinal)
                        ? new Section() : null;
                }
                else if (current != null)
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) current[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            Finish();
            return found;
        }
        static int[] ReadHeart(Section s)
        {
            if (s == null) return Array.Empty<int>();
            var a = new int[21];
            a[0] = s.Int("Speed", 20);
            foreach (var part in s.Text("Stats").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = part.Split(':');
                Wire.Check(pair.Length == 2);
                int type = Number(pair[0]);
                Wire.Check(type >= 0 && type < 12 && a[type + 1] == 0);
                a[type + 1] = Number(pair[1]);
            }
            for (int i = 0; i < 2; i++)
            {
                string p = i == 0 ? "Effect1" : "Effect2";
                int k = 13 + 4 * i;
                a[k] = s.Int(p + "Target");
                a[k + 1] = s.Int(p + "Trigger");
                a[k + 2] = s.Int(p + "Type");
                a[k + 3] = s.Int(p + "Layers");
            }
            return a;
        }

        internal static bool Preset(int type) => type == 2 || type == 3 || type == 5 || type == 6 || (type >= 11 && type <= 14);
        // 本地自动分配的临时 Buff 不可作为全员通用的外部状态引用。
        static bool Reference(int type)
        {
            if (type <= 100000) return false;
            int id = type - 100000;
            return id != 880901 && !(id >= 880910 && id <= 880999) && !(id >= 881011 && id <= 881999);
        }
        static int CheckHeart(int[] a)
        {
            if (a.Length == 0) return 0;
            Wire.Check(a.Length == 21 && a[0] >= 1 && a[0] <= 100);
            int count = 0, slots = 1;
            for (int i = 0; i < 12; i++)
            {
                int cap = i == 0 ? 5 : i == 1 ? 2 : i >= 10 ? 100 : 50;
                Wire.Check(a[i + 1] >= 0 && a[i + 1] <= cap);
                if (a[i + 1] > 0) count++;
            }
            Wire.Check(count <= 4);
            for (int i = 13; i <= 17; i += 4)
            {
                int type = a[i + 2];
                Wire.Check(a[i] >= 0 && a[i] <= 4 && a[i + 1] >= 0 && a[i + 1] <= 4 &&
                    (type == 0 || Preset(type) || Reference(type)) && a[i + 3] >= 0 && a[i + 3] <= 99999);
                if (Preset(type) && a[i + 3] > 0) slots++;
            }
            return slots;
        }
        internal static MediaChoice SelectedMedia(string root, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var s = Find(root, "CustomBattleBg", "profiles.cfg", "domain_", key);
            return s == null ? null : new MediaChoice(s.Text("BgFile"), s.Text("BgmFile"),
                s.Flag("HalfScreen") != 0, !s.ContainsKey("BgmLoop") || s.Flag("BgmLoop") != 0);
        }

        static int[] ReadDomain(Section s)
        {
            if (s == null) return Array.Empty<int>();
            int ally = s.Int("AllyTarget"), enemy = s.Flag("EnemyTarget"), cost = s.Int("CostType");
            int a = s.Int("AllyEffectType"), b = s.Int("EnemyEffectType");
            if (ally == 0 && enemy == 0 && cost == 0 && a == 0 && b == 0 &&
                s.Text("BgFile") == "" && s.Text("BgmFile") == "" &&
                s.Flag("ShowOpenDialog") == 0 && s.Flag("PlayOpenSound") == 0) return Array.Empty<int>();
            return new[] { s.Int("MountType"), s.Int("MountId"), ally, enemy,
                a, a == 0 ? 0 : s.Int("AllyEffectValue"), b, b == 0 ? 0 : s.Int("EnemyEffectValue"),
                cost, cost == 0 ? 0 : s.Int("CostValue") };
        }
        static int CheckDomain(int[] a)
        {
            if (a.Length == 0) return 0;
            Wire.Check(a.Length == 10 && a.All(v => v >= 0) && a[0] <= 3 && a[2] <= 2 && a[3] <= 1 && a[8] <= 3);
            Wire.Check(a[5] <= 99999 && a[7] <= 99999 && a[9] <= 99999);
            int slots = 1;
            for (int i = 4; i <= 6; i += 2)
            {
                Wire.Check(a[i] <= 14 || Reference(a[i]));
                if (a[i == 4 ? 2 : 3] != 0 && a[i + 1] > 0 &&
                    (Preset(a[i]) || a[i] == 1 || a[i] == 4)) slots++;
            }
            return slots;
        }
    }
}
