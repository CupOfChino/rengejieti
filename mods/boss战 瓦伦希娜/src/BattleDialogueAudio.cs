using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Newtonsoft.Json;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed partial class ValennaEventAudio
    {
        private sealed class Line
        {
            public string speaker = null, file = null;
            public float pauseBefore = 0;
        }

        private sealed class Announcement
        {
            public bool enabled = true;
            public bool pickOne = false;
            public int chance = 100;
            public Line[] lines = Array.Empty<Line>();
        }

        private readonly string _resource;
        private readonly Dictionary<string, Announcement> _events;
        private readonly HashSet<string> _lucioLines;
        private sealed class Conversation
        {
            internal (AudioManager Manager, uint Handle) Voice;
            internal IDisposable Caption;
            internal bool Guide;
            internal Func<BattleRole> TransitionSpeaker;
        }

        private Conversation _conversation;
        private (AudioManager Manager, uint Handle) _prescienceVoice;
        private (AudioManager Manager, uint Handle) _executionVoice;
        private readonly List<(AudioManager Manager, uint Handle)> _skillVoices = new();
        private bool CanSpeak => IsActive() && !_fight.IsFightOver && !BattleHelper.GameOptionIsBreak;
        private Task _transitionPlayback = Task.CompletedTask;
        private int _requestedPhase;
        private bool TransitionSpeaking => !_transitionPlayback.IsCompleted || _conversation?.TransitionSpeaker != null;
        private bool Busy => TransitionSpeaking || IsPlaying(_executionVoice) || _conversation != null ||
            _skillVoices.Exists(IsPlaying);

        internal static void PlayTransition(bool alone, Func<BattleRole> speaker)
        {
            _ = Prepare();
            var bank = _current;
            int phase = alone ? 2 : 1;
            if (bank == null || !bank.CanSpeak || phase <= bank._requestedPhase) return;
            bank._requestedPhase = phase;
            if (!bank.TransitionSpeaking)
            {
                bank.StopConversation();
                bank.StopOtherSkillVoices();
                if (!IsPlaying(bank._executionVoice)) StrikeVoiceCaption.ClearBattle(bank._fight);
            }
            bank._transitionPlayback = bank.PlayTransitionAfter(bank._transitionPlayback,
                alone ? BossAlone[0] : BossEntrance[0], speaker);
        }

        private async Task PlayTransitionAfter(Task preceding, string file, Func<BattleRole> speaker)
        {
            await preceding;
            while (CanSpeak && IsPlaying(_executionVoice)) await new WaitForEndOfFrame();
            if (!CanSpeak) return;
            var group = new Conversation { TransitionSpeaker = speaker };
            _conversation = group;
            await RunLines(group, new[] { new Line { speaker = "valencina", file = file } }, null, null, false);
        }

        private static Dictionary<string, Announcement> ReadEvents(string root)
        {
            try
            {
                var text = File.ReadAllText(Path.Combine(root, "battle-dialogue.json"));
                return JsonConvert.DeserializeObject<Dictionary<string, Announcement>>(text) ??
                    new Dictionary<string, Announcement>();
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"战斗对白配置读取失败。{error.Message}");
                return new Dictionary<string, Announcement>();
            }
        }

        internal static bool Announce(string key, BattleRole valencina, BattleRole lucio = null)
        {
            _ = Prepare();
            var bank = _current;
            if (bank == null || !bank.CanSpeak || !bank._events.TryGetValue(key, out var item) ||
                item?.enabled != true || item.lines == null || item.lines.Length == 0 ||
                (item.chance < 100 && Random.Next(100) >= item.chance)) return false;
            if (bank.Busy)
            {
                ValennaPlugin.Instance.Report($"战斗对白 {key} 跳过，上一句仍在播放。");
                return false;
            }
            var lines = item.pickOne ? new[] { item.lines[Random.Next(item.lines.Length)] } : item.lines;
            bank.StartLines(lines, valencina, lucio);
            return true;
        }

        // 向导的事件句可以等当前一声出招、预知或入场对白说完，不阻塞战斗，也不积压逐段命中。
        private string _pendingGuide;
        internal static bool GuideLine(string key, BattleRole guide)
        {
            if (!ValennaBossBattle.IsGuide(guide) || !LucioBattle.IsPresent(guide)) return false;
            _ = Prepare();
            var bank = _current;
            if (bank == null || !bank.CanSpeak || !bank._fight.Allies.Contains(guide)) return false;
            if (bank._pendingGuide != null &&
                !(key == "guideStagger" && bank._pendingGuide == "guideLanded")) return false;
            if (!bank.Busy) return Announce(key, guide);
            bank._pendingGuide = key;
            _ = bank.AfterVoice(key, guide);
            return true;
        }

        private async Task AfterVoice(string key, BattleRole guide)
        {
            float until = Time.realtimeSinceStartup + (key is "guideHeart" or "guideLoss" ? 12f : key == "guideStagger" ? 7f : 3f);
            try
            {
                while (_pendingGuide == key && CanSpeak && Busy && Time.realtimeSinceStartup < until)
                    await new WaitForEndOfFrame();
                if (_pendingGuide == key && CanSpeak && !Busy && LucioBattle.IsPresent(guide))
                    Announce(key, guide);
            }
            finally { if (_pendingGuide == key) _pendingGuide = null; }
        }

        // 技能轨自己释放各自的尾音。对白需要看到仍在播放的每个技能句柄。
        internal static bool IsLucioRecording(string relative) =>
            relative.StartsWith("卢西奥/", StringComparison.OrdinalIgnoreCase) || _current?._lucioLines.Contains(relative) == true;

        internal static uint PlaySkillVoice(AudioManager manager, AudioClip clip, float volume, string file,
            bool lucio, int skillId, bool hasWords)
        {
            _ = Prepare();
            var bank = _current;
            if (bank != null && !bank.CanSpeak) return 0;
            bool execution = skillId == StrikeProfiles.ExecutionId && hasWords;
            if (bank != null)
            {
                if (!execution && (bank.TransitionSpeaking || IsPlaying(bank._executionVoice) ||
                    bank._conversation?.Guide == true || (VergiliusRules.IsMove(skillId) &&
                    (bank.Busy || bank._pendingGuide != null)))) return 0;
                if (execution)
                {
                    bank.StopConversation();
                    bank.StopOtherSkillVoices();
                    StopVoice(bank._executionVoice);
                    StrikeVoiceCaption.ClearBattle(bank._fight);
                    uint priority = PlayVoice(manager, clip, volume, file, lucio);
                    bank._executionVoice = (manager, priority);
                    return priority;
                }
            }
            bool prescience = skillId == ValennaKit.PrescienceSkillId;
            if (bank != null && (IsPlaying(bank._prescienceVoice) || (prescience && bank.Busy)))
            {
                ValennaPlugin.Instance.Report($"技能语音 {Path.GetFileName(file)} 跳过，上一句仍在播放。");
                return 0;
            }
            bank?.StopConversation();
            uint handle = hasWords ? PlayVoice(manager, clip, volume, file, lucio) : PlayRecording(manager, clip, volume, lucio);
            if (handle != 0 && bank != null)
            {
                bank._skillVoices.Add((manager, handle));
                if (prescience) bank._prescienceVoice = (manager, handle);
            }
            return handle;
        }

        private static void StopVoice((AudioManager Manager, uint Handle) voice)
        {
            if (IsPlaying(voice)) voice.Manager.StopSound(voice.Handle);
        }

        private void StopOtherSkillVoices()
        {
            foreach (var voice in _skillVoices) StopVoice(voice);
            _skillVoices.Clear();
            _prescienceVoice = default;
        }

        internal static uint PlayRecording(AudioManager manager, AudioClip clip, float volume, bool lucio)
        {
            uint handle = manager.PlaySound(clip, volume, false, isVoice: true);
            if (!lucio || handle == 0 || manager.VoiceVolume <= 0f) return handle;
            var voice = FindSound(manager, handle);
            if (voice?.Source != null)
            {
                // 只改此播放句柄。下一次从原版池中取出时，PlaySound 会重新指定混音组和音量。
                voice.Source.outputAudioMixerGroup = manager.Mixer?.FindMatchingGroups("Master")
                    .FirstOrDefault(group => group.name == "Master");
                voice.Source.volume = volume;
            }
            return handle;
        }

        private static uint PlayVoice(AudioManager manager, AudioClip clip, float volume, string file, bool lucio)
        {
            uint handle = PlayRecording(manager, clip, volume, lucio);
            string name = Path.GetFileName(file);
            if (handle == 0) ValennaPlugin.Instance.Warn($"语音未取得播放句柄 {name}");
            else ValennaPlugin.Instance.Report($"语音起播 {name}，{(lucio && manager.VoiceVolume > 0f ? "卢西奥独立音量 100%" : $"游戏语音音量 {manager.VoiceVolume:P0}")}，音轨音量 {volume:P0}。");
            return handle;
        }

        private void TryPlayFromPool(BattleRole role, string[] pool, bool prescience = false)
        {
            if (!CanSpeak || Busy || role?.Model == null) return;
            if (pool.Length > 0)
                StartLines(new[] { new Line { speaker = "valencina", file = pool[Random.Next(pool.Length)] } }, role, null, prescience);
        }

        private void StartLines(Line[] lines, BattleRole valencina, BattleRole lucio, bool prescience = false)
        {
            // 同步占位，包括加载首句、换人应答和句间留白；没有等待播放的队列。
            _conversation = new Conversation { Guide = lines.Length > 0 && lines[0].speaker == "vergilius" };
            _ = RunLines(_conversation, lines, valencina, lucio, prescience);
        }

        private void StopConversation()
        {
            var group = _conversation;
            if (group == null) return;
            _conversation = null;
            if (IsPlaying(group.Voice)) group.Voice.Manager.StopSound(group.Voice.Handle);
            group.Caption?.Dispose();
            group.Caption = null;
        }

        private async Task RunLines(Conversation group, Line[] lines, BattleRole valencina, BattleRole lucio, bool prescience)
        {
            try
            {
                // 先发起本组解码，换句时沿用已加载的录音，第三句后的停顿从实际结束处算起。
                foreach (var line in lines)
                {
                    if (_files.TryGetValue(line.file, out var prior) &&
                        (!prior.IsCompleted || prior.Status == TaskStatus.RanToCompletion && prior.Result != null)) continue;
                    string path = StrikeAudio.GetSoundPath(Path.Combine(_resource, "sound"), line.file);
                    if (path == null) { ValennaPlugin.Instance.Warn($"战斗对白音频缺失 {line.file}"); return; }
                    _files[line.file] = Load(path, false);
                }
                foreach (var line in lines)
                {
                    var speaker = line.speaker switch { "lucio" => lucio, "valencina" or "vergilius" => valencina, _ => null };
                    double after = AudioSettings.dspTime + Math.Max(0f, line.pauseBefore);
                    var clip = await _files[line.file];
                    while (_conversation == group && CanSpeak && AudioSettings.dspTime < after) await new WaitForEndOfFrame();
                    if (_conversation != group || !CanSpeak || clip == null ||
                        (group.TransitionSpeaker == null && (!LucioBattle.IsPresent(speaker) || speaker.Model == null)) ||
                        !PrefabSingleton<AudioManager>.HasInstance) return;
                    var manager = PrefabSingleton<AudioManager>.Instance;
                    uint handle = PlayVoice(manager, clip, 1f, line.file, line.speaker == "lucio");
                    if (handle == 0) return;
                    group.Voice = (manager, handle);
                    if (prescience) _prescienceVoice = group.Voice;
                    bool showCaption = _subtitles.TryGetValue(line.file, out var sub);
                    double endsAt = AudioSettings.dspTime + clip.length;
                    while (_conversation == group && CanSpeak && IsPlaying(group.Voice))
                    {
                        if (showCaption)
                        {
                            var actor = group.TransitionSpeaker?.Invoke() ?? speaker;
                            if (actor?.Model != null)
                            {
                                group.Caption = StrikeVoiceCaption.Show(actor, sub.ForLanguage(), (float)(endsAt - AudioSettings.dspTime));
                                showCaption = false;
                            }
                        }
                        await new WaitForEndOfFrame();
                    }
                    if (_conversation != group) return;
                    group.Caption?.Dispose();
                    group.Caption = null;
                }
            }
            catch (Exception error) { ValennaPlugin.Instance.Warn($"战斗对白播放失败。{error.Message}"); }
            finally { if (_conversation == group) StopConversation(); }
        }
    }
}
