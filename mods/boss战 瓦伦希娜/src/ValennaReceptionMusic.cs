using System;
using System.Threading.Tasks;
using CustomBattleBg;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed class ValennaReceptionMusic
    {
        private const double BlendSeconds = 0.075;
        private static ValennaReceptionMusic _current;
        private readonly BattleFightContent _fight;
        private readonly string _fullPath;
        private AudioClip _full, _intro;
        private AudioSource _native, _bridge;
        private float _volume;
        private double _start, _handoff;
        private float _joinTime;
        private bool _introRequested, _joined, _loading, _retried, _finished;

        private ValennaReceptionMusic(BattleFightContent fight, string fullPath)
        {
            _fight = fight;
            _fullPath = fullPath;
        }

        internal static bool Joined => _current?._joined == true;
        private float _retryVisual;
        private int _attempts;
        internal static bool Active => _current != null && ReferenceEquals(_current._fight, BattleHelper.FightContent);

        internal static void Begin(BattleFightContent fight, string fullPath)
        {
            if (fight == null || !ReferenceEquals(fight, BattleHelper.FightContent) || Active) return;
            End();
            var music = new ValennaReceptionMusic(fight, fullPath);
            _current = music;
            _ = music.LoadFull();
            Update();
        }

        private async Task LoadFull()
        {
            _loading = true;
            AudioClip clip = await StrikeAudio.ReadClip(_fullPath, Time.realtimeSinceStartup + 30f, () => _current == this);
            if (_current == this) _full = clip;
            else if (clip != null) UnityEngine.Object.Destroy(clip);
            _loading = false;
        }

        internal static void Join(BattleFightContent fight)
        {
            if (_current == null || !ReferenceEquals(_current._fight, fight) || _current._joined) return;
            _current._joined = true;
            _current._joinTime = Time.realtimeSinceStartup;
            Update();
        }

        internal static void Update()
        {
            var music = _current;
            if (music == null || (music._introRequested && (!music._joined || music._finished))) return;
            if (!Active) { End(); return; }
            if (!music._introRequested)
            {
                // 领域播放器要求战场相机已创建；慢加载时在相机就绪的第一帧切入。
                if (music._fight.Room?.RoomEntity?.Cam == null) return;
                if (Time.realtimeSinceStartup < music._retryVisual) return;
                music._retryVisual = Time.realtimeSinceStartup + .25f;
                if (!ValennaBattleScene.PlayIntroVisual() && ++music._attempts < 4) return;
                music._introRequested = true;
                if (music._joined) music._joinTime = Time.realtimeSinceStartup;
            }
            if (music._joined) music.Advance();
        }

        private void Advance()
        {
            if (_loading || AudioListener.pause) return;
            if (_full == null && !_retried)
            {
                _retried = true;
                _ = LoadFull();
                return;
            }

            if (_bridge == null)
            {
                AudioManager manager = PrefabSingleton<AudioManager>.HasInstance ? PrefabSingleton<AudioManager>.Instance : null;
                var source = manager?.BgmSource;
                bool introSelected = manager?.CurrentBgm?.Key == DomainConstants.CustomBgmKeyPrefix + ValennaBattleScene.IntroTrack;
                if (introSelected && source != null && source.clip != null && source.isPlaying && source.pitch > 0f && _full != null)
                    StartBlend(source);
                else if (_full == null || (!introSelected && Time.realtimeSinceStartup - _joinTime >= 5f))
                {
                    // 开场曲没有成功起播时，没有可继承的播放位置。
                    _finished = true;
                    ValennaPlugin.Instance.Warn("接待音乐未能按采样位置衔接，改用领域播放器载入完整版。");
                    ValennaBattleScene.PlayFullMusic();
                }
                return;
            }

            double now = AudioSettings.dspTime;
            if (_handoff > 0)
            {
                if (now >= _handoff) { RemoveBridge(); _finished = true; }
                return;
            }
            if (_native == null || _native.clip != _intro)
            {
                RemoveBridge();
                _finished = true;
                return;
            }
            if (now < _start) return;
            float blend = Mathf.Clamp01((float)((now - _start) / BlendSeconds));
            _bridge.volume = _volume * blend;
            _native.volume = _volume * (1f - blend);
            if (blend < 1f) return;

            // 同一首长版从临时声源交回游戏 BGM 通道，两者在同一 DSP 采样处交接。
            double lead = ScheduleLead();
            int sample = CorrespondingSample(_bridge.timeSamples, _full.samples, _full.frequency, _full.frequency, lead * _bridge.pitch);
            _handoff = now + lead;
            _native.Stop();
            _native.clip = _full;
            _native.loop = true;
            _native.timeSamples = sample;
            _native.volume = _volume;
            _native.PlayScheduled(_handoff);
            _bridge.SetScheduledEndTime(_handoff);
            PrefabSingleton<AudioManager>.Instance.CurrentBgm = new AudioResourceReference
            {
                ReferenceType = EAudioReferenceType.Bgm,
                Key = DomainConstants.CustomBgmKeyPrefix + ValennaBattleScene.FullTrack
            };
        }

        private void StartBlend(AudioSource source)
        {
            _native = source;
            _intro = source.clip;
            _volume = source.volume;
            _bridge = new GameObject("瓦伦希娜接待音乐衔接").AddComponent<AudioSource>();
            _bridge.playOnAwake = false;
            _bridge.outputAudioMixerGroup = source.outputAudioMixerGroup;
            _bridge.volume = 0f;
            _bridge.mute = source.mute;
            _bridge.pitch = source.pitch;
            _bridge.panStereo = source.panStereo;
            _bridge.priority = source.priority;
            _bridge.ignoreListenerPause = source.ignoreListenerPause;
            _bridge.clip = _full;
            _bridge.loop = true;

            double lead = ScheduleLead();
            double now = AudioSettings.dspTime;
            int position = source.timeSamples;
            double toLoop = (_intro.samples - position) / ((double)_intro.frequency * source.pitch);
            if (lead < toLoop && lead + BlendSeconds >= toLoop) lead = toLoop + 0.001;
            int sample = CorrespondingSample(position, _intro.samples, _intro.frequency, _full.frequency, lead * source.pitch);
            _bridge.timeSamples = sample;
            _start = now + lead;
            _bridge.PlayScheduled(_start);
            ValennaPlugin.Instance.Report($"瓦伦希娜登场，接入完整版战斗曲 {sample / (double)_full.frequency:F2} 秒。");
        }

        private static double ScheduleLead()
        {
            AudioSettings.GetDSPBufferSize(out int samples, out int buffers);
            return Math.Max(0.075, samples * (double)Math.Max(2, buffers) / AudioSettings.outputSampleRate);
        }

        // timeSamples 已包含短版自身的循环；两曲使用同一时间轴，不能按曲长比例换算。
        internal static int CorrespondingSample(int position, int loopSamples, int rate, int targetRate, double advance)
        {
            long frame = (position + (long)Math.Round(advance * rate)) % loopSamples;
            return (int)(frame * targetRate / rate);
        }

        private void RemoveBridge()
        {
            if (_bridge == null) return;
            _bridge.Stop();
            UnityEngine.Object.Destroy(_bridge.gameObject);
            _bridge = null;
        }

        internal static void EndFor(BattleFightContent fight)
        {
            if (_current != null && ReferenceEquals(_current._fight, fight)) End();
        }

        internal static void End()
        {
            var music = _current;
            _current = null;
            if (music == null) return;
            music.RemoveBridge();
            if (music._native != null && music._full != null && music._native.clip == music._full)
            {
                music._native.Stop();
                music._native.clip = null;
            }
            if (music._native != null && music._intro != null && music._native.clip == music._intro)
                music._native.volume = music._volume;
            if (music._full != null) UnityEngine.Object.Destroy(music._full);
        }

        [HarmonyPatch(typeof(GameWorld), "ExitBattle")]
        private static class Exit { [HarmonyPriority(Priority.First)] private static void Prefix() => End(); }

        [HarmonyPatch(typeof(GameWorld), "RestartBattle")]
        private static class Restart { [HarmonyPriority(Priority.First)] private static void Prefix() => End(); }
    }
}
