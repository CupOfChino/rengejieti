// HybridCLR 只加载代码。各程序集的素材包按原资源名独立索引，名称不参与文件路径拼接。
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace BusCombat.Gameplay
{
    public static class GameplayResources
    {
        private static readonly Dictionary<Assembly, Pack> Packs = new Dictionary<Assembly, Pack>();

        private sealed class Pack
        {
            internal readonly string FileName;
            internal readonly string[] Names;
            internal readonly Dictionary<string, (long Start, int Size)> Entries =
                new Dictionary<string, (long, int)>(StringComparer.Ordinal);

            internal Pack(Assembly owner)
            {
                var id = owner.GetName().Name;
                if (string.IsNullOrEmpty(id) || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new InvalidDataException("素材包程序集名无效");
#if BUS_WORKSHOP
                FileName = LocalPlugins.AssetPath(id);
#else
                FileName = Path.Combine(BepInEx.Paths.BepInExRootPath, "BusLocal", id + ".assets");
#endif
                var names = new List<string>();
                using var reader = new BinaryReader(File.OpenRead(FileName));
                var file = reader.BaseStream;
                while (file.Position < file.Length)
                {
                    string name = reader.ReadString();
                    int size = reader.ReadInt32();
                    if (name.Length == 0 || size < 0 || size > file.Length - file.Position)
                        throw new InvalidDataException($"素材包 {id} 索引损坏，资源 {name}");
                    Entries.Add(name, (file.Position, size));
                    names.Add(name);
                    file.Seek(size, SeekOrigin.Current);
                }
                Names = names.ToArray();
            }
        }

        private static Pack GetPack(Assembly owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            lock (Packs)
            {
                if (!Packs.TryGetValue(owner, out var pack))
                {
                    pack = new Pack(owner);
                    Packs.Add(owner, pack);
                }
                return pack;
            }
        }

        public static string[] Names(Assembly owner) => (string[])GetPack(owner).Names.Clone();

        public static Stream Open(Assembly owner, string name)
        {
            var pack = GetPack(owner);
            if (!pack.Entries.TryGetValue(name, out var location)) return null;

            // 终局预热与贴图加载可同时进行。每次打开独立流，不能共用读取位置。
            using var file = File.OpenRead(pack.FileName);
            file.Position = location.Start;
            var data = new byte[location.Size];
            int pos = 0;
            while (pos < data.Length)
            {
                int count = file.Read(data, pos, data.Length - pos);
                if (count == 0) throw new EndOfStreamException($"{pack.FileName} 中的 {name} 不完整");
                pos += count;
            }
            return new MemoryStream(data, false);
        }
    }
}
