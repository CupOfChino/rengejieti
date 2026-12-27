using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ValennaBattle
{
    internal sealed partial class StrikeEffects
    {
        // 原件以脚底为原点，受击层跟随对手。分镜 184 px 身高对应原件每单位 78 px。
        private const float NativeHeight = 184f / 78f;
        private NativeStrike _native;

        internal bool UsesNative => _native != null;

        internal void OpenNative(int skill)
        {
            try
            {
                string mod = Path.GetDirectoryName(Path.GetDirectoryName(ValennaPlugin.Instance.Info.Location));
                string path = Path.Combine(mod, "resource", "vfx", "valenna", "slashes.bytes");
                _native = new NativeStrike(this, path, skill);
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"瓦伦希娜原件 {skill} 读取失败，沿用自制演出。{error.Message}");
            }
        }

        internal void DrawNative(float time, Vector3 feet, Vector3 target, bool reverse, bool miss, bool tails = false)
        {
            if (_native == null) return;
            try { _native.Draw(time / StrikeProfiles.PlaybackRate, feet, target, reverse, miss, tails); }
            catch (Exception error)
            {
                CloseNative();
                ValennaPlugin.Instance.Warn($"瓦伦希娜原件播放中止，后续使用自制演出。{error.Message}");
            }
        }

        internal void CloseNative()
        {
            _native?.Dispose();
            _native = null;
        }

        // VSL1 由分镜工程的打包实战.cjs 生成。每招只持有自己的索引和屏幕上仍在用的贴图。
        private sealed class NativeStrike : IDisposable
        {
            private sealed class Frame
            {
                internal float X, Y, Width, Height;
                internal int Offset, Length;
                internal Sprite Art;
                internal int Users;
            }

            private sealed class Track
            {
                internal Frame[] Frames;
                internal int Group;
                internal float Start, Duration, Scale, Pivot;
                internal SpriteRenderer Image;
                internal Frame Current;
                internal float Tail;
            }

            private readonly StrikeEffects _owner;
            private readonly BinaryReader _file;
            private readonly List<Track> _tracks = new List<Track>();
            private readonly long _data;
            private float _lastTime;

            internal NativeStrike(StrikeEffects owner, string path, int skill)
            {
                _owner = owner;
                _file = new BinaryReader(File.OpenRead(path));
                try
                {
                    if (_file.ReadUInt32() != 0x314C5356) throw new InvalidDataException("VSL1");
                    var layers = new Frame[Count(64)][];
                    int end = 0;
                    for (int i = 0; i < layers.Length; i++)
                    {
                        layers[i] = new Frame[Count(240)];
                        for (int j = 0; j < layers[i].Length; j++)
                        {
                            var f = new Frame {
                                X = _file.ReadSingle(), Y = _file.ReadSingle(),
                                Width = _file.ReadSingle(), Height = _file.ReadSingle(),
                                Offset = _file.ReadInt32(), Length = _file.ReadInt32()
                            };
                            if (f.Offset != end || f.Length < 0 || f.Length > 4194304)
                                throw new InvalidDataException("原件帧索引");
                            end = checked(end + f.Length);
                            if (f.Length != 0) layers[i][j] = f;
                        }
                    }
                    for (int n = Count(64); n > 0; n--)
                    {
                        int id = _file.ReadInt32(), count = Count(256);
                        if (id != skill)
                        {
                            _file.BaseStream.Seek(count * 24, SeekOrigin.Current);
                            continue;
                        }
                        for (int i = 0; i < count; i++)
                            _tracks.Add(new Track {
                                Frames = layers[_file.ReadInt32()], Group = _file.ReadInt32(),
                                Start = _file.ReadSingle(), Duration = _file.ReadSingle(),
                                Scale = _file.ReadSingle(), Pivot = _file.ReadSingle()
                            });
                    }
                    _data = _file.BaseStream.Position;
                    if (_tracks.Count == 0 || _data + end != _file.BaseStream.Length)
                        throw new InvalidDataException("无分镜或帧包不完整");
                }
                catch { _file.Dispose(); throw; }
            }

            private int Count(int max)
            {
                int n = _file.ReadInt32();
                if (n < 1 || n > max) throw new InvalidDataException("原件数量越界");
                return n;
            }

            private Sprite Load(Frame f)
            {
                _file.BaseStream.Position = _data + f.Offset;
                var png = _file.ReadBytes(f.Length);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) {
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                try
                {
                    if (!ImageConversion.LoadImage(texture, png, true)) throw new InvalidDataException("原件帧解码");
                    var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                        new Vector2(.5f, .5f), texture.width, 0, SpriteMeshType.FullRect);
                    if (sprite == null) throw new InvalidDataException("原件帧创建失败");
                    return sprite;
                }
                catch { Object.Destroy(texture); throw; }
            }

            private static void Release(Track t)
            {
                Frame f = t.Current;
                if (f == null) return;
                t.Current = null;
                if (t.Image != null) t.Image.sprite = null;
                if (--f.Users != 0) return;
                Object.Destroy(f.Art.texture);
                Object.Destroy(f.Art);
                f.Art = null;
            }

            internal void Draw(float now, Vector3 feet, Vector3 target, bool reverse, bool miss, bool tails)
            {
                float unit = _owner._height / NativeHeight;
                float sign = reverse ? -1f : 1f;
                foreach (Track t in _tracks)
                {
                    if (miss && t.Group == 2)
                    {
                        Release(t);
                        continue;
                    }
                    // 等待伤害结算只走已经出现的尾帧，不预播下一段。回到分镜后也不重放尾帧。
                    if (tails)
                    {
                        if (t.Current == null) continue;
                        t.Tail += now;
                    }
                    float age = (tails ? _lastTime : now) - t.Start + t.Tail;
                    int index = Mathf.FloorToInt(age * 30f + .0001f);
                    if (t.Group != 2 && t.Duration > 1f / 30f + .000001f) index--;
                    Frame f = age >= -.000001f && age < t.Duration - .000001f &&
                        index >= 0 && index < t.Frames.Length ? t.Frames[index] : null;
                    if (t.Current != f)
                    {
                        Release(t);
                        if (f == null) continue;
                        if (t.Image == null)
                            t.Image = _owner.NewSprite("瓦伦希娜原件", null, t.Group == 0 ? -2 : t.Group == 1 ? 2 : 5);
                        if (f.Art == null) f.Art = Load(f);
                        f.Users++;
                        t.Current = f;
                        t.Image.sprite = f.Art;
                    }
                    if (f == null) continue;
                    t.Image.flipX = _owner._facing * sign < 0f;
                    Vector3 point = t.Group == 2 ? target : feet;
                    point += _owner._right * (sign * unit * f.X * t.Scale) +
                        _owner._up * (unit * (t.Pivot + (f.Y - t.Pivot) * t.Scale));
                    _owner.Place(t.Image, point, f.Width * t.Scale / NativeHeight, f.Height * t.Scale / NativeHeight, 0f);
                }
                if (!tails) _lastTime = now;
            }

            public void Dispose()
            {
                _file.Dispose();
                foreach (Track t in _tracks) Release(t);
            }
        }
    }
}
