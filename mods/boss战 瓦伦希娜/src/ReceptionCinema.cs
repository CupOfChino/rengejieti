#if DEP_CURRENT
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;
using MOD;

namespace ValennaBattle
{
    // 所有过场只占用巴士画布。胜利、增援和奖励仍在调用方完成，跳过和资源失败走同一路径。
    internal static class ReceptionCinema
    {
        private static BattleReel _playing;
        private static ModuleRecordData _preparing;
        private static float _deadline;
        private static BattleRole _lead;
        private static Sprite _portrait;
        private static bool _flip;

        // 固定最初队列里的第一位调查员。伙伴与召唤物不占位，速度和阵亡都不要重排主控。
        private static void CaptureLead(BattleFightContent fight)
        {
            if (_portrait != null || fight?.Allies == null) return;
            try
            {
                if (_lead == null)
                {
                    foreach (var role in fight.Allies)
                    {
                        if (role?.Data == null || !role.IsAlly || role.IsSummonRole || role.IsNPCSummonRole ||
                            role.Data is PartnerRoleData || role.Data.ConfigData is PartnerData || role.Data.RoleType == ERoleType.Partner)
                            continue;
                        if (!role.IsHero && role is not BattleNpcRole { IsHeroNpc: true } &&
                            role.Data.RoleType != ERoleType.Investigator && role.Data is not HeroRoleData) continue;
                        _lead = role;
                        break;
                    }
                }
                var sr = _lead?.Model == null ? null : _lead.Model.SpriteRender;
                if (sr == null || sr.sprite == null || sr.sprite.texture == null) return;
                _portrait = UnityEngine.Object.Instantiate(sr.sprite);
                _flip = sr.flipX;
                ValennaPlugin.Instance.Report("完整接待记录主控调查员 " + _lead.Data.ConfigId);
            }
            catch (Exception e) { ValennaPlugin.Instance.Warn("主控镜头采用剪影 " + e.Message); }
        }
        private static string Root => Path.Combine(ValennaBattleScene.Assets, "reception");
#pragma warning disable CS0649
        private sealed class Track
        {
            public float duration;
            public CinemaBoard.Layer[] layers;
            public Line[] lines;
            public Sound[] cues;
            public BattleScore score;
        }
        private sealed class Line
        {
            public float at, until;
            public string speaker, speakerEn, zh, en;
        }
        private sealed class Sound
        {
            public float at, gain, offset;
            public string path;
        }
#pragma warning restore CS0649

        private static readonly Dictionary<string, Track> Tracks = new();
        private static readonly Dictionary<string, Texture2D> Images = new();
        private static readonly Queue<string> Pending = new();
        private static readonly Queue<Texture2D> Retired = new();
        private static ModuleRecordData _owner;
        internal static bool Breached { get; private set; }
        internal static bool CastReady { get; private set; }
        private static int _generation;

        // 每帧只解码一张。正常播放与快进都可以直接取得当前帧需要的图。
        internal static void Prime(ModuleRecordData record)
        {
            Stop();
            _owner = record;
            QueueArt("opening");
            QueueArt("duel");
            _ = WarmModels(record, _generation);
        }

        private static async Task WarmModels(ModuleRecordData record, int generation)
        {
            bool Current() => generation == _generation && ReferenceEquals(record, BattleHelper.Record) &&
                !BattleHelper.GameOptionIsBreak;
            while (Current() && Pending.Count != 0) await new WaitForEndOfFrame();
            if (!Current()) return;
            bool ready = await ValennaBossBattle.WarmCast(Current, ValennaBossEncounter.LucioBossId,
                ValennaBossEncounter.BossId, VergiliusRules.Guide);
            if (Current()) CastReady = ready;
        }

        private static void QueueArt(string id)
        {
            try
            {
                foreach (var layer in Load(id).layers)
                {
                    var art = layer.art;
                    if (string.IsNullOrEmpty(art) || art[0] == '#' || art[0] == '@' ||
                        layer.sheet != null || layer.silhouette) continue;
                    if (id == "duel") art = WindowArt(art);
                    if (!Images.ContainsKey(art) && !Pending.Contains(art)) Pending.Enqueue(art);
                    if (id != "duel") layer.art = "@stage/" + art;
                }
            }
            catch (Exception ex) { ValennaPlugin.Instance.Warn("分镜预读 " + id + " " + ex.Message); }
        }

        // 快进后丢掉尚未读取的旧帧，保留交手和破窗共用的贴图，销毁工作分散到随后各帧。
        private static void RetainArt(params string[] scenes)
        {
            var needed = new HashSet<string>(StringComparer.Ordinal);
            foreach (string scene in scenes)
                if (Tracks.TryGetValue(scene, out var track))
                    foreach (var layer in track.layers)
                    {
                        string art = layer.art;
                        if (string.IsNullOrEmpty(art) || art[0] == '#') continue;
                        needed.Add(art.StartsWith("@stage/", StringComparison.Ordinal) ? art.Substring(7) : WindowArt(art));
                    }
            for (int n = Pending.Count; n > 0; n--)
            {
                string key = Pending.Dequeue();
                if (needed.Contains(key)) Pending.Enqueue(key);
            }
            foreach (var key in new List<string>(Images.Keys))
            {
                if (needed.Contains(key)) continue;
                Retired.Enqueue(Images[key]);
                Images.Remove(key);
            }
        }

        internal static string WindowArt(string id) =>
            id.StartsWith("mirror-", StringComparison.Ordinal) ? id.Substring(7) : id;

        internal static Texture2D Image(string id)
        {
            // 引用技能素材时不要复制到过场缓存，避免重复解码和过早销毁。
            if (id.StartsWith("vgp-", StringComparison.Ordinal)) return VergiliusFilm.StageFrame("poses/" + id.Substring(4));
            if (id.StartsWith("vgf-", StringComparison.Ordinal)) return VergiliusFilm.StageFrame("fx/" + id.Substring(4));
            if (Images.TryGetValue(id, out var cached) && cached != null) return cached;
            var data = Art(id);
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!image.LoadImage(data, true))
            {
                UnityEngine.Object.Destroy(image);
                throw new InvalidDataException(id);
            }
            image.wrapMode = TextureWrapMode.Clamp;
            return Images[id] = image;
        }

        internal static void Prepare(ModuleRecordData record)
        {
            if (!ReferenceEquals(record, _owner)) Prime(record);
            ++_generation;
            _preparing = record;
            _deadline = Time.realtimeSinceStartup + 30f;
        }

        // 确认完整接待后即等候房间相机，最迟由卢西奥的 BattleStart 接手。
        internal static void TryEnter()
        {
            if (Retired.Count != 0) UnityEngine.Object.Destroy(Retired.Dequeue());
            if (Pending.Count != 0 && ReferenceEquals(_owner, BattleHelper.Record))
            {
                string id = Pending.Dequeue();
                try { Image(id); }
                catch (Exception ex) { ValennaPlugin.Instance.Warn("分镜贴图预读 " + id + " " + ex.Message); }
            }
            if (_lead != null && _portrait == null && ValennaReceptionMusic.Active)
                CaptureLead(BattleHelper.FightContent);
            if (_preparing == null) return;
            if (!ReferenceEquals(_preparing, BattleHelper.Record) || Time.realtimeSinceStartup > _deadline)
            {
                _preparing = null;
                return;
            }
            var fight = BattleHelper.FightContent;
            if (fight?.Room?.RoomEntity?.Cam == null || fight.IsFightOver || fight.IsRestartBattleBreak ||
                fight.IsGiveUpBattleBreak) return;
            _preparing = null;
            ValennaBattleScene.PlayOpening(fight);
        }

        internal static void Stop()
        {
            _preparing = null;
            _lead = null;
            if (_portrait != null) UnityEngine.Object.Destroy(_portrait);
            _portrait = null;
            _flip = false;
            var reel = _playing;
            _playing = null;
            if (reel != null) BusCinema.Cancel(reel);
            ++_generation;
            _owner = null;
            CastReady = false;
            Breached = false;
            Tracks.Clear();
            Pending.Clear();
            while (Retired.Count > 0) UnityEngine.Object.Destroy(Retired.Dequeue());
            foreach (var tex in Images.Values) if (tex != null) UnityEngine.Object.Destroy(tex);
            Images.Clear();
            VergiliusFilm.Clear();
        }

        private static Track Load(string id)
        {
            if (Tracks.TryGetValue(id, out var cached)) return cached;
            var track = JsonConvert.DeserializeObject<Track>(File.ReadAllText(Path.Combine(Root, id + ".json")));
            if (track?.layers == null || track.duration <= 0 || track.duration > 120)
                throw new InvalidDataException(id);
            return Tracks[id] = track;
        }

        internal static CinemaBoard ReadDuel()
        {
            var track = Load("duel");
            return new CinemaBoard { layers = track.layers, duration = track.duration };
        }

        internal static byte[] Art(string id)
        {
            if (id == null || id.Contains("/") || id.Contains("\\") || id.Contains(":"))
                throw new InvalidDataException(id);
            // 远景突刺和横劈直接复用角色表与「尖端打击」的原帧，按分镜需求逐帧预读。
            if (id.StartsWith("vap-", StringComparison.Ordinal) || id.StartsWith("vat-", StringComparison.Ordinal))
            {
                string texture = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(ValennaBattleScene.Assets)),
                    "Project_Depersonal", "Assets", "Resources", "Texture");
                string path = id.StartsWith("vap-", StringComparison.Ordinal)
                    ? Path.Combine(texture, "Charator", "valenna_test_model", "valenna_pose_" + id.Substring(4) + ".png")
                    : Path.Combine(texture, "Effect", "valenna_twin_thrust", "idle", "valenna_twin_thrust_frame_" + id.Substring(4) + ".png");
                return File.ReadAllBytes(path);
            }
            return File.ReadAllBytes(Path.Combine(Root, id + ".png"));
        }

        internal static async Task Show(string id, Func<bool> current)
        {
            if (_playing != null || !current() || ValennaBattleScene.MediaDenied) return;
            var reel = new BattleReel();
            AudioSource ambient = null, music = null;
            AudioClip clip = null;
            IDisposable binding = null;
            bool muted = false;
            try
            {
                if (id == "opening") CaptureLead(BattleHelper.FightContent);
                var track = Load(id);
                var board = new CinemaBoard { layers = track.layers, duration = track.duration };
                bool english = ValennaText.IsEnglish;
                reel.Duration = track.duration;
                reel.Current = current;
                reel.Load = Art;
                BusCinema canvas = null;
                // 在碎裂中心使用本人战斗帧。胜利退场已销毁模型，读取的只是入场时留存的 Sprite。
                Action<string, Rect, float> drawLead = (key, rect, opacity) =>
                {
                    if (key.StartsWith("@stage/", StringComparison.Ordinal))
                    {
                        canvas.Draw(Image(key.Substring(7)), rect, opacity);
                        return;
                    }
                    if (key != "@hero") return;
                    if (_portrait != null && _portrait.texture != null)
                    {
                        try { canvas.Sprite(_portrait, rect.center.x, rect.yMax, rect.height, _flip, opacity); return; }
                        catch (UnityException) { UnityEngine.Object.Destroy(_portrait); _portrait = null; }
                    }
                    canvas.Draw(canvas.Texture("investigator"), rect, opacity);
                };
                reel.Paint = (screen, t) =>
                {
                    screen.Shade(1f);
                    canvas = screen;
                    board.Paint(screen, t, drawLead);
                    foreach (var line in track.lines)
                    {
                        if (t < line.at || t >= line.until) continue;
                        float alpha = Mathf.Clamp01(Mathf.Min(t - line.at, line.until - t) * 9f);
                        screen.Dialogue(english ? line.speakerEn : line.speaker, english ? line.en : line.zh, alpha);
                        break;
                    }
                };
                foreach (var sound in track.cues)
                {
                    if (sound.path.Contains("..") || sound.path.Contains(":") || sound.path.Contains("\\") ||
                        sound.path.StartsWith("/") || !sound.path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string path = Path.Combine(Path.GetDirectoryName(ValennaBattleScene.Assets), sound.path);
                    reel.Cue(sound.at, path, Mathf.Clamp01(sound.gain), sound.offset);
                }
                _playing = reel;
                // 退场会释放战斗用的音源。片尾按分镜重定位，不继承这一局耗时。
                if (id == "finale" && track.score != null)
                {
                    try
                    {
                        var path = Path.Combine(ValennaBattleScene.Assets, ValennaBattleScene.FullTrack);
                        if (File.Exists(path))
                        {
                            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
                            ((DownloadHandlerAudioClip)request.downloadHandler).compressed = true;
                            request.timeout = 5;
                            var loading = request.SendWebRequest();
                            while (!loading.isDone && current() && ReferenceEquals(_playing, reel)) await Task.Yield();
                            if (!current() || !ReferenceEquals(_playing, reel)) return;
                            if (request.result == UnityWebRequest.Result.Success)
                                clip = DownloadHandlerAudioClip.GetContent(request);
                        }
                        var manager = PrefabSingleton<AudioManager>.HasInstance ? PrefabSingleton<AudioManager>.Instance : null;
                        ambient = manager?.BgmSource;
                        muted = ambient != null && ambient.mute;
                        if (ambient != null) ambient.mute = true;
                        if (clip != null && clip.length > track.score.climax)
                        {
                            music = new GameObject("Thumb Reception Score").AddComponent<AudioSource>();
                            music.playOnAwake = false;
                            music.clip = clip;
                            music.spatialBlend = 0f;
                            music.mute = muted;
                            if (ambient != null)
                            {
                                music.outputAudioMixerGroup = ambient.outputAudioMixerGroup;
                                music.volume = ambient.volume;
                            }
                            binding = track.score.BindEnding(reel.Events, () => music);
                            ValennaPlugin.Instance.Report($"完整接待片尾曲从 {track.score.climax:F2} 秒切入");
                        }
                        else ValennaPlugin.Instance.Warn("片尾曲未就绪，保留对白和音效");
                    }
                    catch (Exception error) { ValennaPlugin.Instance.Warn("片尾配乐加载失败 " + error.Message); }
                }
                ValennaPlugin.Instance.Report("完整接待演出 " + id);
                await BusCinema.Play(reel);
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn("跳过接待演出 " + id + " " + error.Message);
            }
            finally
            {
                if (ReferenceEquals(_playing, reel)) _playing = null;
                if (_owner != null && current())
                {
                    if (id == "opening")
                    {
                        QueueArt("arrival");
                        RetainArt("duel", "arrival");
                    }
                    if (id == "arrival")
                    {
                        Breached = true;
                        RetainArt();
                    }
                }
                if (ambient != null) ambient.mute = muted;
                binding?.Dispose();
                if (music != null) UnityEngine.Object.Destroy(music.gameObject);
                if (clip != null) UnityEngine.Object.Destroy(clip);
            }
        }
    }
}
#endif
