using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace ValennaBattle
{
    internal sealed class StrikeAudio : IDisposable
    {
        [Serializable]
        private sealed class Config
        {
            public Cue[] cues = Array.Empty<Cue>();
        }

        [Serializable]
        private sealed class SubtitleTable
        {
            public SubtitleLine[] lines = Array.Empty<SubtitleLine>();
        }

        [Serializable]
        internal sealed class SubtitleLine
        {
            public string file = null;
            public string text = null;
            public string en = null;

            internal string ForLanguage(string custom = null) =>
                custom != null && custom != text ? custom :
                ValennaText.IsEnglish && !string.IsNullOrEmpty(en) ? en : text;
        }

        [Serializable]
        private sealed class Cue
        {
            public string file = "";
            public float at = -1f;
            public float volume = -1f;
            public float speed = 1f;
            public int group = 0;
            public string subtitle = null;
            [JsonIgnore] public AudioClip Clip;
            [JsonIgnore] public AudioKind Kind;
            [JsonIgnore] public bool LucioVoice;
            [JsonIgnore] public bool Played;
        }

        private enum AudioKind { Effect, Utterance, Dialogue }

        private static AudioKind Classify(string file, bool hasSubtitle)
        {
            if (hasSubtitle || file.StartsWith("卢西奥/语音/", StringComparison.OrdinalIgnoreCase) ||
                file.StartsWith("师徒对白/", StringComparison.OrdinalIgnoreCase) ||
                file.StartsWith("技能音频/", StringComparison.OrdinalIgnoreCase)) return AudioKind.Dialogue;
            if (file.StartsWith("卢西奥/语气词/", StringComparison.OrdinalIgnoreCase) ||
                file.StartsWith("维吉里乌斯/战斗语音/", StringComparison.OrdinalIgnoreCase) ||
                file.StartsWith("其他语气词/", StringComparison.OrdinalIgnoreCase)) return AudioKind.Utterance;
            return AudioKind.Effect;
        }

        private static readonly System.Random VariationRandom = new System.Random();
        private readonly List<Cue> _cues = new List<Cue>();
        // 只缓存本场已解码的音频。时间点、台词抽取、字幕和播放句柄始终属于本次动作。
        private sealed class SoundBank
        {
            internal readonly BattleFightContent Fight = BattleHelper.FightContent;
            internal readonly HashSet<int> Scheduled = new();
            internal readonly Queue<int> Pending = new();
            internal bool Preparing;
            private readonly Dictionary<(string, long, float), AudioClip> _ready = new();
            private long _bytes;

            internal bool Active() => ReferenceEquals(Current, this) && StrikeSequence.CanContinueBattle(Fight);

            internal AudioClip Find((string, long, float) key) =>
                _ready.TryGetValue(key, out var clip) ? clip : null;

            internal bool Store((string, long, float) key, AudioClip clip)
            {
                long bytes = (long)clip.samples * clip.channels * sizeof(float);
                if (!Active() || bytes <= 0 || _bytes + bytes > 32L * 1024 * 1024 || _ready.ContainsKey(key))
                    return false;
                _ready.Add(key, clip);
                _bytes += bytes;
                return true;
            }

            internal void Clear()
            {
                Pending.Clear();
                foreach (var clip in _ready.Values)
                    if (clip != null) UnityEngine.Object.Destroy(clip);
                _ready.Clear();
            }

            internal async Task Prepare()
            {
                Preparing = true;
                try
                {
                    // 每帧至多启动一次预读，所有已排技能的首帧台词优先。预读不抽随机数。
                    var opening = new Queue<Cue>();
                    var later = new Queue<Cue>();
                    while (Pending.Count + opening.Count + later.Count > 0)
                    {
                        await new WaitForEndOfFrame();
                        if (!Active()) break;
                        if (Pending.Count > 0)
                        {
                            int id = Pending.Dequeue();
                            try
                            {
                                foreach (var cue in ReadCues(id, true))
                                    (cue.at <= .0001f ? opening : later).Enqueue(cue);
                            }
                            catch (Exception ex) { ValennaPlugin.Instance.Warn($"预读音轨 {id} 失败 {ex.Message}"); }
                        }
                        if (opening.Count + later.Count == 0) continue;
                        var next = (opening.Count > 0 ? opening : later).Dequeue();
                        long stamp = File.GetLastWriteTimeUtc(next.file).Ticks;
                        var key = (next.file, stamp, 1f);
                        if (Find(key) != null) continue;
                        var clip = await ReadClip(next.file, Time.realtimeSinceStartup + 1.5f, Active);
                        if (clip != null && !Store(key, clip)) UnityEngine.Object.Destroy(clip);
                    }
                }
                catch (Exception error)
                {
                    ValennaPlugin.Instance.Warn($"预备音效失败，出招时重试。{error.Message}");
                }
                finally { Preparing = false; }
            }
        }

        private static SoundBank Current;
        internal static void ClearBank()
        {
            var bank = Current;
            Current = null;
            bank?.Clear();
        }

        internal static void CheckBattle()
        {
            if (Current != null && !Current.Active()) ClearBank();
        }

        private static SoundBank GetBank()
        {
            CheckBattle();
            return Current ??= new SoundBank();
        }

        internal static void PrepareSkill(int id)
        {
            if (!StrikeSequence.CanContinueBattle(BattleHelper.FightContent)) return;
            var bank = GetBank();
            if (!bank.Scheduled.Add(id)) return;
            bank.Pending.Enqueue(id);
            if (!bank.Preparing) _ = bank.Prepare();
        }

        // 缓存已满、同时读到同一音轨等情况仍由本次动作持有并释放。
        private readonly HashSet<AudioClip> _clips = new HashSet<AudioClip>();
        private readonly List<(AudioManager Manager, uint Handle)> _playing = new List<(AudioManager, uint)>();
        private readonly List<IDisposable> _captions = new List<IDisposable>();
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        private BattleRole _speaker;
        private int _skillId;
        private bool _deerPending, _deerDialogue;
        private float _firstFrame = -1f;
        private bool _disposed;
        private double _tailEndsAt;

        private static List<Cue> ReadCues(int skillId, bool warm)
        {
            string resource = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ValennaPlugin.Instance.Info.Location)), "resource");
            string configPath = Path.Combine(resource, "skill-audio", skillId + ".json");
            var info = new FileInfo(configPath);
            if (!info.Exists) return new List<Cue>();
            if (info.Length > 256 * 1024) throw new InvalidDataException("音效配置过大");
            Config config = JsonConvert.DeserializeObject<Config>(File.ReadAllText(configPath));
            if (config?.cues == null) return new List<Cue>();

            string soundRoot = Path.Combine(resource, "sound");
            var subtitles = warm ? null : ReadSubtitleDefaults(resource);
            var candidates = new List<Cue>();
            foreach (Cue cue in config.cues.Take(64))
            {
                if (cue == null || !(cue.at >= 0f && cue.at <= 60f) ||
                    !(cue.volume > 0f && cue.volume <= 100f)) continue;
                string file = GetSoundPath(soundRoot, cue.file);
                if (file == null) continue;
                string relative = cue.file.Replace('\\', '/');
                if (!warm)
                {
                    cue.Kind = Classify(relative, subtitles.TryGetValue(relative, out var line));
                    cue.LucioVoice = cue.Kind != AudioKind.Effect && ValennaEventAudio.IsLucioRecording(relative);
                    if (line != null) cue.subtitle = line.ForLanguage(cue.subtitle);
                }
                cue.file = file;
                if (!(cue.speed >= 0.5f && cue.speed <= 2f)) cue.speed = 1f;
                // 字幕和说话人始终按原始路径识别，只有解码使用保音调成品。
                if (cue.speed != 1f)
                {
                    int rate = (int)Math.Round(cue.speed * 1000);
                    string prepared = Math.Abs(cue.speed * 1000 - rate) < .001f
                        ? GetSoundPath(soundRoot, $"预调速/{rate}/{relative}") : null;
                    if (prepared != null) { cue.file = prepared; cue.speed = 1f; }
                }
                if (cue.group < 0 || cue.group > 32) cue.group = 0;
                cue.subtitle = cue.subtitle?.Trim();
                if (cue.subtitle?.Length > 240)
                    cue.subtitle = cue.subtitle.Substring(0, char.IsHighSurrogate(cue.subtitle[239]) ? 239 : 240);
                candidates.Add(cue);
            }

            return candidates;
        }

        internal async Task Load(int skillId, Func<bool> canAnimate, BattleRole speaker)
        {
            _speaker = speaker;
            _skillId = skillId;
            try
            {
                var bank = GetBank();
                var candidates = ReadCues(skillId, false);
                // 先登记时点。每轨就绪即能被 Advance 播放，未抽中的候选始终没有 Clip。
                _cues.AddRange(candidates.OrderBy(cue => cue.at));
                _deerPending = skillId == 885126 && candidates.Any(c => c.group == 1);
                const float loadTimeout = 1.5f;
                float deadline = Time.realtimeSinceStartup + loadTimeout;
                _cancel.CancelAfter(TimeSpan.FromSeconds(loadTimeout));
                var sources = new Dictionary<string, Task<AudioClip>>(StringComparer.OrdinalIgnoreCase);
                var variants = new Dictionary<(string, float), Task<AudioClip>>();
                var loading = new List<Task>();
                foreach (var group in candidates.GroupBy(cue => cue.group))
                {
                    if (group.Key == 0) loading.AddRange(group.Select(Resolve));
                    else loading.Add(PickGroup(group.Key, group.ToArray()));
                }
                // 仅供显式等待的防御演出及异常回收，正常出招不会等待整组。
                await Task.WhenAll(loading);

                async Task PickGroup(int number, Cue[] group)
                {
                    try { await PickPlayable(group, Resolve); }
                    finally
                    {
                        if (skillId == 885126 && number == 1)
                        {
                            _deerDialogue = group.Any(c => c.Clip != null && c.Kind == AudioKind.Dialogue);
                            _deerPending = false;
                        }
                    }
                }

                async Task Resolve(Cue cue)
                {
                    if (_disposed || !canAnimate()) return;
                    long stamp = File.GetLastWriteTimeUtc(cue.file).Ticks;
                    cue.Clip = bank.Find((cue.file, stamp, cue.speed));
                    if (cue.Clip != null) return;
                    if (!sources.TryGetValue(cue.file, out Task<AudioClip> source))
                    {
                        var original = bank.Find((cue.file, stamp, 1f));
                        source = original != null ? Task.FromResult(original) :
                            LoadClip(bank, cue.file, stamp, deadline, canAnimate);
                        sources.Add(cue.file, source);
                    }
                    if (cue.speed == 1f)
                    {
                        cue.Clip = await source;
                        return;
                    }
                    var key = (cue.file, cue.speed);
                    if (!variants.TryGetValue(key, out Task<AudioClip> variant))
                    {
                        variant = ChangeTempo(bank, cue.file, stamp, source, cue.speed, canAnimate);
                        variants.Add(key, variant);
                    }
                    cue.Clip = await variant;
                    if (cue.Clip == null && !_disposed && canAnimate())
                    {
                        cue.Clip = await source;
                        if (cue.Clip != null)
                            ValennaPlugin.Instance.Warn($"音轨 {Path.GetFileName(cue.file)} 本次以原速播放。");
                    }
                }
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"瓦伦希娜音效配置读取失败 {skillId}。{error.Message}");
            }
        }

        internal static Dictionary<string, SubtitleLine> ReadSubtitleDefaults(string resource)
        {
            var result = new Dictionary<string, SubtitleLine>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var info = new FileInfo(Path.Combine(resource, "voice-subtitles.json"));
                if (!info.Exists) return result;
                if (info.Length > 64 * 1024) throw new InvalidDataException("默认字幕表过大");
                var table = JsonConvert.DeserializeObject<SubtitleTable>(File.ReadAllText(info.FullName));
                foreach (var line in table?.lines ?? Array.Empty<SubtitleLine>())
                {
                    if (!string.IsNullOrWhiteSpace(line?.file) && !string.IsNullOrWhiteSpace(line.text))
                        result[line.file.Replace('\\', '/')] = line;
                }
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"瓦伦希娜默认字幕读取失败。{error.Message}");
            }
            return result;
        }

        private static async Task PickPlayable(Cue[] group, Func<Cue, Task> resolve)
        {
            // 随机排列后从头试播组内候选，有效候选的选择概率相同。
            for (int i = 0; i < group.Length; i++)
            {
                int selected = VariationRandom.Next(i, group.Length);
                (group[i], group[selected]) = (group[selected], group[i]);
            }
            foreach (Cue cue in group)
            {
                await resolve(cue);
                if (cue.Clip != null) return;
            }
        }

        internal static string GetSoundPath(string root, string filename)
        {
            if (string.IsNullOrWhiteSpace(filename) || Path.IsPathRooted(filename)) return null;
            string[] parts = filename.Split('/', '\\');
            if (parts.Any(part => part.Length == 0 || part == "." || part == ".." ||
                part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return null;
            if (!string.Equals(Path.GetExtension(filename), ".ogg", StringComparison.OrdinalIgnoreCase)) return null;
            string current = root;
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return null;
                foreach (string part in parts)
                {
                    current = Path.Combine(current, part);
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return null;
                }
                return File.Exists(current) ? current : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private async Task<AudioClip> LoadClip(SoundBank bank, string filename, long stamp, float deadline, Func<bool> canAnimate)
        {
            AudioClip clip = await ReadClip(filename, deadline, () => !_disposed && canAnimate());
            if (clip != null)
            {
                if (_disposed) { UnityEngine.Object.Destroy(clip); return null; }
                if (!bank.Store((filename, stamp, 1f), clip)) _clips.Add(clip);
            }
            return clip;
        }

        internal static async Task<AudioClip> ReadClip(string filename, float deadline, Func<bool> canLoad)
        {
            try
            {
                if (!canLoad() || Time.realtimeSinceStartup >= deadline) return null;
                using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(filename).AbsoluteUri, AudioType.OGGVORBIS);
                ((DownloadHandlerAudioClip)request.downloadHandler).compressed = false;
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    await new WaitForEndOfFrame();
                    if (!canLoad() || Time.realtimeSinceStartup >= deadline)
                    {
                        request.Abort();
                        if (canLoad()) ValennaPlugin.Instance.Warn($"音频解码超时 {Path.GetFileName(filename)}");
                        return null;
                    }
                }
                if (!canLoad()) return null;
                if (request.result != UnityWebRequest.Result.Success)
                    throw new IOException(request.error);
                return DownloadHandlerAudioClip.GetContent(request);
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"瓦伦希娜音效加载失败 {Path.GetFileName(filename)}。{error.Message}");
                return null;
            }
        }

        private async Task<AudioClip> ChangeTempo(SoundBank bank, string filename, long stamp,
            Task<AudioClip> source, float speed, Func<bool> canAnimate)
        {
            AudioClip adjusted = null;
            try
            {
                AudioClip clip = await source;
                if (_disposed || !canAnimate() || clip == null) return null;
                int size = checked(clip.samples * clip.channels);
                if (size <= 0 || size > 4_000_000) throw new InvalidDataException("音频样本过长");
                int channels = clip.channels, frequency = clip.frequency;
                var pcm = new float[size];
                if (!clip.GetData(pcm, 0)) throw new IOException("无法读取音频采样");
                CancellationToken token = _cancel.Token;
                float[] changed = await Task.Run(() => VoiceTempo.Change(pcm, channels, frequency, speed, token), token);
                if (_disposed || !canAnimate()) return null;
                adjusted = AudioClip.Create(clip.name, changed.Length / channels, channels, frequency, false);
                if (adjusted == null || !adjusted.SetData(changed, 0)) throw new IOException("无法生成调速后的音频");
                if (!bank.Store((filename, stamp, speed), adjusted)) _clips.Add(adjusted);
                return adjusted;
            }
            catch (OperationCanceledException) { return null; }
            catch (Exception error)
            {
                if (adjusted != null) UnityEngine.Object.Destroy(adjusted);
                ValennaPlugin.Instance.Warn($"瓦伦希娜音效变速失败。{error.Message}");
                return null;
            }
        }

        internal void Advance(float time)
        {
            if (_disposed) return;
            if (_firstFrame < 0f) _firstFrame = Time.realtimeSinceStartup;
            foreach (var cue in _cues)
            {
                if (cue.at > time + .0001f) break;
                if (cue.Played || cue.Clip == null) continue;
                if (cue.group == 0 && cue.Kind == AudioKind.Utterance && (_deerPending || _deerDialogue)) continue;
                cue.Played = true;
                AudioClip clip = cue.Clip;
                try
                {
                    if (!PrefabSingleton<AudioManager>.HasInstance) continue;
                    var manager = PrefabSingleton<AudioManager>.Instance;
                    float volume = cue.volume / 100f;
                    uint handle = cue.Kind switch {
                        AudioKind.Dialogue or AudioKind.Utterance => ValennaEventAudio.PlaySkillVoice(
                            manager, clip, volume, cue.file, cue.LucioVoice, _skillId, cue.Kind == AudioKind.Dialogue),
                        _ => manager.PlaySound(clip, volume, false)
                    };
                    if (handle == 0) continue;
                    _playing.Add((manager, handle));
                    if (cue.at == 0f && cue.Kind == AudioKind.Dialogue)
                        ValennaPlugin.Instance.Report($"起手语音 {_skillId} 距动作首帧 {(Time.realtimeSinceStartup - _firstFrame) * 1000f:F0} ms");
                    // 给最后一个混音缓冲留出时间，再释放本次动作的播放句柄。
                    double endsAt = AudioSettings.dspTime + clip.length;
                    _tailEndsAt = Math.Max(_tailEndsAt, endsAt + 0.05);
                    if (!string.IsNullOrEmpty(cue.subtitle))
                    {
                        IDisposable caption = StrikeVoiceCaption.Show(_speaker, cue.subtitle, clip.length);
                        if (caption != null) _captions.Add(caption);
                    }
                }
                catch (Exception error)
                {
                    ValennaPlugin.Instance.Warn($"瓦伦希娜音效播放失败。{error.Message}");
                }
            }
        }

        internal async Task FinishTail(Func<bool> canContinue)
        {
            try
            {
                while (!_disposed && canContinue() && AudioSettings.dspTime < _tailEndsAt)
                    await new WaitForEndOfFrame();
            }
            finally
            {
                Dispose();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _cancel.Cancel();
            _cancel.Dispose();
            foreach (var sound in _playing)
            {
                try
                {
                    if (sound.Manager != null) sound.Manager.StopSound(sound.Handle);
                }
                catch (Exception error)
                {
                    ValennaPlugin.Instance.Warn($"瓦伦希娜音效停止失败。{error.Message}");
                }
            }
            foreach (IDisposable caption in _captions)
            {
                try { caption.Dispose(); }
                catch (Exception error)
                {
                    ValennaPlugin.Instance.Warn($"瓦伦希娜字幕清理失败。{error.Message}");
                }
            }
            foreach (var clip in _clips)
                if (clip != null) UnityEngine.Object.Destroy(clip);
            _playing.Clear();
            _clips.Clear();
            _captions.Clear();
        }
    }
}
