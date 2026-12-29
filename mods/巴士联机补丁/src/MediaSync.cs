using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;

namespace BusCoop
{
    internal sealed class MediaChoice
    {
        internal readonly string Background, Music;
        internal readonly bool Half, Loop;
        internal MediaChoice(string bg, string music, bool half, bool loop)
        {
            Background = bg;
            Music = music;
            Half = half;
            Loop = loop;
        }
    }

    // 摘要只从本机媒体库生成。收到的消息中没有字符串路径，不允许指定任意文件或 URL。
    internal static class LocalMedia
    {
        const int Video = 1, Half = 2, Loop = 4, MusicConfigured = 8;
        internal const int Fields = 21; // 标志、两组各 64 位长度和 SHA256
        static readonly SemaphoreSlim disk = new(1, 1);
        static string Folder(string root, bool music) =>
            Path.Combine(root, "CustomBattleBg", music ? "Bgm" : "Background");
        static bool Safe(string root, string file, bool music, bool sound = false)
        {
            if (string.IsNullOrWhiteSpace(file) || file.IndexOfAny(new[] { '/', '\\', ':', '\0' }) >= 0 ||
                file != Path.GetFileName(file)) return false;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            if (music ? ext != ".mp3" && ext != ".ogg" && ext != ".wav" :
                ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".mp4") return false;
            string dir = sound ? Path.Combine(root, "CustomBattleBg", "Sfx") : Folder(root, music);
            string path = Path.Combine(dir, file);
            return File.Exists(path) && !Linked(Path.Combine(root, "CustomBattleBg")) && !Linked(dir) && !Linked(path);
        }
        internal static string OpenSound(string root, string file)
        {
            try
            {
                if (!Safe(root, file, true, true)) return null;
                string path = Path.Combine(root, "CustomBattleBg", "Sfx", file);
                return new FileInfo(path).Length > 0 ? path : null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                { return null; }
        }
        static bool Linked(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        static long Size(int[] data, int offset) => ((long)data[offset + 1] << 32) | (uint)data[offset];
        static bool IsVideo(string name) => name.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase);

        static bool Fingerprint(string path, int[] result, int offset, CancellationToken token)
        {
            using var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.SequentialScan);
            long length = f.Length;
            if (length <= 0) return false;
            using var hash = SHA256.Create();
            byte[] buffer = new byte[131072];
            int count = 0;
            while (true)
            {
                token.ThrowIfCancellationRequested();
                int n = f.Read(buffer, 0, buffer.Length);
                if (n == 0) break;
                hash.TransformBlock(buffer, 0, n, buffer, 0);
                if (++count % 32 == 0) Thread.Sleep(1);
            }
            hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            if (f.Length != length || f.Position != length) return false;
            result[offset] = unchecked((int)length);
            result[offset + 1] = (int)(length >> 32);
            Buffer.BlockCopy(hash.Hash, 0, result, (offset + 2) * 4, 32);
            return true;
        }
        static bool CheckFile(string root, string file, bool music, int[] result, CancellationToken token)
        {
            try
            {
                return Safe(root, file, music) && Fingerprint(Path.Combine(Folder(root, music), file),
                    result, music ? 11 : 1, token);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
                { return false; }
        }
        internal static int[] Describe(string root, MediaChoice choice, CancellationToken token)
        {
            var data = new int[Fields];
            if (choice == null) return data;
            disk.Wait(token);
            try
            {
                if (CheckFile(root, choice.Background, false, data, token) && IsVideo(choice.Background))
                    data[0] |= Video | (choice.Half ? Half : 0);
                if (!string.IsNullOrEmpty(choice.Music)) data[0] |= MusicConfigured;
                if (CheckFile(root, choice.Music, true, data, token) && choice.Loop) data[0] |= Loop;
                return data;
            }
            finally { disk.Release(); }
        }
        internal static bool Valid(int[] a)
        {
            if (a == null || a.Length != Fields || (a[0] & ~15) != 0 ||
                ((a[0] & Half) != 0 && (a[0] & Video) == 0) ||
                ((a[0] & Video) != 0 && Size(a, 1) == 0) ||
                ((a[0] & Loop) != 0 && Size(a, 11) == 0) ||
                (Size(a, 11) > 0 && (a[0] & MusicConfigured) == 0)) return false;
            foreach (int i in new[] { 1, 11 })
            {
                if (Size(a, i) < 0) return false;
                if (Size(a, i) == 0 && a.Skip(i + 2).Take(8).Any(x => x != 0)) return false;
            }
            return true;
        }
        internal static bool VideoOnlyAudio(int[] data) => (data[0] & (Video | MusicConfigured)) == Video;
        internal static bool Requested(int[] data, bool music) => Size(data, music ? 11 : 1) > 0;

        // 先按类型和长度过滤，只有可能命中的文件才会读取内容。
        static string Match(string root, int[] data, bool music, string preferred, CancellationToken token)
        {
            int i = music ? 11 : 1;
            long length = Size(data, i);
            if (length == 0) return null;
            string dir = Folder(root, music);
            try
            {
                if (!Directory.Exists(dir) || Linked(Path.Combine(root, "CustomBattleBg")) || Linked(dir)) return null;
                var others = Directory.EnumerateFiles(dir).Select(Path.GetFileName)
                    .Where(name => !StringComparer.Ordinal.Equals(preferred, name));
                foreach (var file in new[] { preferred }.Concat(others))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        if (!Safe(root, file, music) || (!music && IsVideo(file) != ((data[0] & Video) != 0))) continue;
                        string path = Path.Combine(dir, file);
                        if (new FileInfo(path).Length != length) continue;
                        var actual = new int[Fields];
                        if (CheckFile(root, file, music, actual, token) &&
                            data.Skip(i).Take(10).SequenceEqual(actual.Skip(i).Take(10))) return path;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException) { }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            return null;
        }
        internal static MediaChoice Resolve(string root, int[] data, MediaChoice preferred, CancellationToken token)
        {
            Wire.Check(Valid(data));
            disk.Wait(token);
            try
            {
                return new MediaChoice(Match(root, data, false, preferred?.Background, token),
                    Match(root, data, true, preferred?.Music, token), (data[0] & Half) != 0, (data[0] & Loop) != 0);
            }
            finally { disk.Release(); }
        }
    }

    internal sealed class DomainSchedule
    {
        internal const byte Channel = 3;
        internal bool Started { get; private set; }
        internal bool Opening { get; private set; }
        internal string Owner { get; private set; }
        internal int Serial { get; private set; }
        int index;
        bool waiting;
        internal static bool Matches(int[] rule, int skill, int magic)
        {
            if (rule.Length is not (10 or 11)) return false;
            return skill == 881005 || (rule[0] == 1 && skill > 0 && rule[1] == skill) ||
                (rule[0] == 2 && magic > 0) || (rule[0] == 3 && magic > 0 && rule[1] == magic);
        }
        internal static int OpeningFlags(int[] rule) => rule.Length == 11 ? rule[10] : 0;
        static bool CueOnly(int[] rule) => rule.Length == 11 && (rule[10] & Profiles.WithDomain) == 0;
        internal static string Slowest(IEnumerable<(string key, int speed, bool awake)> team, BattlePlan plan)
        {
            string result = null;
            int best = int.MaxValue;
            bool bestCue = false;
            foreach (var item in team)
            {
                if (!item.awake) continue;
                var rule = plan.Definition(item.key, Profiles.Domain);
                if (rule.Length == 0) continue;
                bool cue = CueOnly(rule);
                if (result != null && (cue != bestCue ? cue : item.speed >= best)) continue;
                bestCue = cue;
                best = item.speed;
                result = item.key;
            }
            return result;
        }
        internal void Begin(Authority host, string role, bool onEntry = true)
        {
            if (role == null || role == Owner || !host.Ready) return;
            var rule = host.Plan.Definition(role, Profiles.Domain);
            if (rule.Length == 0 || Owner != null && CueOnly(rule) && !CueOnly(host.Plan.Definition(Owner, Profiles.Domain))) return;
            bool initial = onEntry && !Started;
            Started = true;
            index = Array.IndexOf(host.Plan.Roles, role);
            Opening = initial;
            Owner = role;
            waiting = true;
            host.Publish(null, Channel, new[] { ++Serial, index });
        }
        internal bool Accept(Authority host, string actor, int[] response, double clock)
        {
            if (!host.Ready || !waiting || actor != Owner || response == null || response.Length != 1 + LocalMedia.Fields ||
                response[0] != Serial || !LocalMedia.Valid(response.Skip(1).ToArray())) return false;
            var command = new int[4 + LocalMedia.Fields];
            command[0] = Serial;
            command[1] = index;
            var stamp = BitConverter.GetBytes(clock);
            Buffer.BlockCopy(stamp, 0, command, 8, 8);
            Array.Copy(response, 1, command, 4, LocalMedia.Fields);
            waiting = false;
            host.Publish(null, Channel, command);
            return true;
        }
        internal static double StartTime(int[] command)
        {
            var stamp = new byte[8];
            Buffer.BlockCopy(command, 8, stamp, 0, 8);
            return BitConverter.ToDouble(stamp, 0);
        }
        internal static double Offset(double now, double start, double length, bool loop)
        {
            if (length <= 0 || double.IsNaN(length) || double.IsNaN(start) || double.IsInfinity(start)) return -1;
            double elapsed = Math.Max(0, now - start);
            return loop ? elapsed % length : elapsed >= length ? -1 : elapsed;
        }
    }
}
