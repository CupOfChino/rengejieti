using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed partial class ValennaEventAudio
    {
        private const string BurstFile = "震颤引爆.ogg";
        private const float BurstGain = 2f;
        private static readonly string[] BossEntrance = { "技能音频/维吉里乌斯与拇指父辈 出现在场地之中后.ogg" };
        private static readonly string[] BossAlone = { "技能音频/2阶段中 拇指子辈 无法战斗并独自战斗时.ogg" };
        private static readonly string[] Overheat = { "技能音频/带有过热的预知眼(buff)，回合开始时.ogg" };
        private static readonly string[] Success = {
            "技能音频/使用 闪避技能 成功闪避时.ogg",
            "技能音频/使用 闪避技能 成功闪避时 若对方为维吉里乌斯 1.ogg"
        };
        private static readonly string[] Failure = {
            "技能音频/闪避技能 失败.ogg", "技能音频/闪避技能 失败（2）.ogg",
            "技能音频/闪避技能 失败（3）.ogg", "技能音频/闪避技能 失败（4）.ogg",
            "技能音频/闪避技能 失败（9SV-BAT8-11-2）.ogg"
        };
        private static readonly System.Random Random = new System.Random();
        private static readonly FieldInfo ActiveSounds = typeof(AudioManager).GetField("_usingSoundList",
            BindingFlags.Instance | BindingFlags.NonPublic);
        private static ValennaEventAudio _current;
        private readonly BattleFightContent _fight;
        private readonly Dictionary<string, StrikeAudio.SubtitleLine> _subtitles;
        private readonly Dictionary<string, Task<AudioClip>> _files = new Dictionary<string, Task<AudioClip>>();
        private readonly List<(AudioSource Source, double FreeAt)> _burstSources = new List<(AudioSource, double)>();
        private GameObject _burstNode;
        private readonly List<AudioClip> _owned = new List<AudioClip>();

        private ValennaEventAudio(BattleFightContent fight, string resource)
        {
            _fight = fight;
            _subtitles = StrikeAudio.ReadSubtitleDefaults(resource);
            _resource = resource;
            _events = ReadEvents(resource);
            _lucioLines = new HashSet<string>(_events.Values.Where(item => item?.lines != null).SelectMany(item => item.lines)
                .Where(line => line?.speaker == "lucio" && line.file != null).Select(line => line.file.Replace('\\', '/')),
                StringComparer.OrdinalIgnoreCase);
        }

        internal static Task Prepare()
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (fight == null || !BattleHelper.IsInBattle || fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak)
                return Task.CompletedTask;
            if (ReferenceEquals(_current?._fight, fight)) return _current._files[BurstFile];
            Clear();
            string root = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ValennaPlugin.Instance.Info.Location)), "resource");
            var bank = new ValennaEventAudio(fight, root);
            _current = bank;
            bank._files[BurstFile] = bank.Load(Path.Combine(root, "sound", BurstFile), true);
            _ = bank.WarmDialogue(root);
            return bank._files[BurstFile];
        }

        private bool IsActive() => ReferenceEquals(_current, this) && BattleHelper.IsInBattle &&
            ReferenceEquals(BattleHelper.FightContent, _fight) && !_fight.IsRestartBattleBreak && !_fight.IsGiveUpBattleBreak;

        private async Task WarmDialogue(string root)
        {
            try
            {
                var recordings = BossEntrance.Concat(Success).Concat(Failure).Concat(Overheat).Concat(BossAlone);
                if (_fight.CurWaveEnemies?.Any(ValennaBossEncounter.IsLucio) == true)
                    recordings = recordings.Concat(_events.Values.Where(e => e?.enabled == true && e.lines != null)
                        .SelectMany(e => e.lines).Where(line => line?.speaker == "vergilius" &&
                            StrikeAudio.GetSoundPath(Path.Combine(root, "sound"), line.file) != null).Select(line => line.file));
                foreach (string file in recordings)
                {
                    await new WaitForEndOfFrame();
                    if (!IsActive()) return;
                    if (_files.ContainsKey(file)) continue;
                    var loading = _files[file] = Load(Path.Combine(root, "sound", file), false);
                    await loading;
                }
            }
            catch (Exception error) { ValennaPlugin.Instance.Warn("战斗语音预读 " + error.Message); }
        }

        private async Task<AudioClip> Load(string path, bool amplifyBurst)
        {
            AudioClip clip = await StrikeAudio.ReadClip(path, Time.realtimeSinceStartup + 5f, IsActive);
            if (clip == null) return null;
            if (!IsActive()) { UnityEngine.Object.Destroy(clip); return null; }
            _owned.Add(clip);
            if (amplifyBurst) AmplifyBurst(clip);
            return clip;
        }

        private static void AmplifyBurst(AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            if (clip.GetData(samples, 0))
            {
                for (int i = 0; i < samples.Length; i++)
                    samples[i] = Mathf.Clamp(samples[i] * BurstGain, -1f, 1f);
                if (clip.SetData(samples, 0)) return;
            }
            ValennaPlugin.Instance.Warn("震颤引爆音量调整失败，使用原音量。");
        }

        internal static void PlayDodge(BattleRole role, bool evaded)
        {
            _ = Prepare();
            _current?.TryPlayFromPool(role, evaded ? Success : Failure, prescience: true);
        }

        internal static void PlayOverheat(BattleRole role)
        {
            _ = Prepare();
            _current?.TryPlayFromPool(role, Overheat, prescience: true);
        }

        internal static void PlayBossEntrance(BattleRole role, bool alone = false)
        {
            _ = Prepare();
            _current?.TryPlayFromPool(role, alone ? BossAlone : BossEntrance);
        }

        internal static void PlayBurst(BattleRole attacker, int count)
        {
            if (count <= 0) return;
            _ = Prepare();
            if (_current != null) _ = _current.PlayBurstSound(count, LucioShows.IsFighter(attacker));
        }

        private static float BurstVolume(int count) => 1f + 0.125f * Math.Min(4, Math.Max(0, count - 1));

        private async Task PlayBurstSound(int count, bool lucio)
        {
            try
            {
                AudioClip clip = await _files[BurstFile];
                if (!IsActive() || clip == null || !PrefabSingleton<AudioManager>.HasInstance) return;
                AudioManager manager = PrefabSingleton<AudioManager>.Instance;
                if (manager.AudioNode == null) return;
                if (_burstNode == null)
                {
                    _burstNode = new GameObject("ValennaTremorAudio");
                    _burstNode.transform.SetParent(manager.AudioNode, false);
                    _burstSources.Clear();
                }
                double start = AudioSettings.dspTime;
                float level = 2f * manager.SoundVolume * (lucio ? 2f : 1f) * BurstVolume(count);
                // 每个声源的音量上限为 1；超过的增益使用同一 DSP 采样点分轨播放。
                for (float remaining = level; remaining > 0f; remaining -= 1f)
                    ScheduleBurst(manager, clip, Math.Min(remaining, 1f), start);
            }
            catch (Exception error) { ValennaPlugin.Instance.Warn($"震颤引爆音效播放失败。{error.Message}"); }
        }

        private void ScheduleBurst(AudioManager manager, AudioClip clip, float level, double start)
        {
            int index = _burstSources.FindIndex(voice => voice.FreeAt <= start && !voice.Source.isPlaying);
            AudioSource source = index < 0 ? _burstNode.AddComponent<AudioSource>() : _burstSources[index].Source;
            source.playOnAwake = false;
            source.outputAudioMixerGroup = manager.MixerGroups[1];
            source.volume = level;
            source.clip = clip;
            source.PlayScheduled(start);
            var voice = (source, start + clip.length);
            if (index < 0) _burstSources.Add(voice);
            else _burstSources[index] = voice;
        }

        private static bool IsPlaying((AudioManager Manager, uint Handle) voice) =>
            voice.Handle != 0 && voice.Manager != null && HasActiveSound(voice.Manager, voice.Handle);

        // 原版播放列表包含等待起播的句子，播放结束后会移除相应句柄。
        private static AudioManager.AudioHandle FindSound(AudioManager manager, uint handle) =>
            (ActiveSounds?.GetValue(manager) as List<AudioManager.AudioHandle>)?.Find(sound => sound.HandleId == handle);

        private static bool HasActiveSound(AudioManager manager, uint handle) => FindSound(manager, handle) != null;

        internal static void Update()
        {
            var bank = _current;
            if (bank == null) return;
            if (!bank.IsActive()) { Clear(); return; }
            bank._skillVoices.RemoveAll(voice => !IsPlaying(voice));
        }

        internal static void Clear()
        {
            var bank = _current;
            if (bank == null) return;
            _current = null;
            if (bank._burstNode != null)
            {
                bank._burstNode.SetActive(false);
                UnityEngine.Object.Destroy(bank._burstNode);
            }
            bank.StopConversation();
            bank.StopOtherSkillVoices();
            StopVoice(bank._executionVoice);
            foreach (var clip in bank._owned)
                if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
