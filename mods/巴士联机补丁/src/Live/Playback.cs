using System;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace BusCoop
{
    // 仅控制本补丁创建的播放对象。原曲在底层继续走时，不改游戏的曲目键、音源 clip、播放位置或音量。
    internal sealed class Playback
    {
        readonly Action<string> warn;
        GameObject root;
        Camera camera;
        RawImage art;
        Texture2D picture;
        UnityWebRequest imgLoad, songLoad;
        VideoPlayer video;
        AudioSource music, embedded, original;
        AudioClip song;
        RenderTexture surface;
        bool half, loop, videoSound, wasMute, failed, videoStarted, musicStarted;
        float deadline;
        double start;

        internal Playback(Action<string> log) { warn = log; }
        static string UriOf(string path) => new Uri(Path.GetFullPath(path)).AbsoluteUri;
        static AudioType AudioKind(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".mp3" => AudioType.MPEG,
            ".ogg" => AudioType.OGGVORBIS,
            ".wav" => AudioType.WAV,
            _ => AudioType.UNKNOWN
        };

        internal void Begin(Camera cam, MediaChoice files, double stamp, bool useVideoSound)
        {
            Stop();
            if (files.Background == null && files.Music == null) return;
            root = new GameObject("BusCoopMedia", typeof(RectTransform));
            root.transform.SetParent(cam.transform, false);
            root.transform.localPosition = new Vector3(0, 0, 10);
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            camera = cam;
            start = stamp;
            deadline = Time.realtimeSinceStartup + 20f;
            loop = files.Loop;
            if (files.Background != null)
            {
                try
                {
                    var canvas = root.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.WorldSpace;
                    canvas.sortingLayerName = "BG";
                    canvas.sortingOrder = 1000;
                    var child = new GameObject("Picture", typeof(RectTransform), typeof(CanvasRenderer));
                    child.transform.SetParent(root.transform, false);
                    art = child.AddComponent<RawImage>();
                    art.raycastTarget = false;
                    art.enabled = false;
                    if (files.Background.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                    {
                        half = files.Half;
                        video = root.AddComponent<VideoPlayer>();
                        video.playOnAwake = false;
                        video.source = VideoSource.Url;
                        video.url = UriOf(files.Background);
                        video.renderMode = VideoRenderMode.RenderTexture;
                        video.isLooping = true;
                        video.skipOnDrop = true;
                        videoSound = useVideoSound;
                        if (videoSound)
                        {
                            embedded = NewAudio();
                            video.audioOutputMode = VideoAudioOutputMode.AudioSource;
                            video.controlledAudioTrackCount = 1;
                            video.EnableAudioTrack(0, true);
                            video.SetTargetAudioSource(0, embedded);
                        }
                        else video.audioOutputMode = VideoAudioOutputMode.None;
                        video.errorReceived += VideoError;
                        video.Prepare();
                    }
                    else
                    {
                        imgLoad = UnityWebRequestTexture.GetTexture(UriOf(files.Background), true);
                        imgLoad.SendWebRequest();
                    }
                }
                catch { DropPicture(); warn("背景打开失败，保留原背景"); }
            }
            if (files.Music != null)
            {
                try
                {
                    songLoad = UnityWebRequestMultimedia.GetAudioClip(UriOf(files.Music), AudioKind(files.Music));
                    songLoad.SendWebRequest();
                }
                catch { DropSong(); warn("音乐打开失败，保留原曲"); }
            }
        }
        static AudioManager Manager() => PrefabSingleton<AudioManager>.HasInstance ? PrefabSingleton<AudioManager>.Instance : null;
        AudioSource NewAudio()
        {
            var source = root.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            var manager = Manager();
            if (manager != null && manager.MixerGroups != null && manager.MixerGroups.Length > 0)
                source.outputAudioMixerGroup = manager.MixerGroups[0];
            return source;
        }
        void VideoError(VideoPlayer player, string _) { if (player == video) failed = true; }

        internal void Tick(Camera cam, double clock)
        {
            if (root == null || cam != camera)
            {
                if (camera != null || original != null || imgLoad != null || songLoad != null ||
                    surface != null || picture != null || song != null) Stop();
                return;
            }
            bool late = Time.realtimeSinceStartup >= deadline;
            try
            {
                if (imgLoad != null && (imgLoad.isDone || late))
                {
                    if (!imgLoad.isDone || imgLoad.result != UnityWebRequest.Result.Success) throw new IOException();
                    picture = DownloadHandlerTexture.GetContent(imgLoad);
                    Close(ref imgLoad);
                    if (picture == null) throw new IOException();
                    art.texture = picture;
                    art.enabled = true;
                }
                if (video != null)
                {
                    if (failed || (!videoStarted && late && !video.isPrepared)) throw new IOException();
                    if (!videoStarted && video.isPrepared)
                    {
                        if (video.width == 0 || video.height == 0) throw new IOException();
                        float scale = Mathf.Min(1f, 1920f / Mathf.Max(video.width, video.height));
                        surface = new RenderTexture(Mathf.Max(1, (int)(video.width * scale)),
                            Mathf.Max(1, (int)(video.height * scale)), 0, RenderTextureFormat.ARGB32);
                        if (!surface.Create()) throw new IOException();
                        art.texture = surface;
                        video.targetTexture = surface;
                        double pos = DomainSchedule.Offset(clock, start, video.length, true);
                        if (pos > 0 && video.canSetTime) video.time = pos;
                        videoSound &= video.audioTrackCount > 0;
                        video.Play();
                        videoStarted = true;
                    }
                    if (videoStarted && video.frame >= 0) art.enabled = true;
                    if (late && !art.enabled) throw new IOException();
                }
                if (art != null && art.enabled) Layout();
            }
            catch { DropPicture(); warn("背景加载失败，保留原背景"); }
            try
            {
                if (songLoad != null && (songLoad.isDone || late))
                {
                    if (!songLoad.isDone || songLoad.result != UnityWebRequest.Result.Success) throw new IOException();
                    song = DownloadHandlerAudioClip.GetContent(songLoad);
                    Close(ref songLoad);
                    if (song == null || song.length <= 0) throw new IOException();
                    double pos = DomainSchedule.Offset(clock, start, song.length, loop);
                    if (pos < 0) DropSong();
                    else
                    {
                        music = NewAudio();
                        music.clip = song;
                        music.loop = loop;
                        music.time = (float)pos;
                        music.Play();
                    }
                }
                if (music != null)
                {
                    if (music.isPlaying) musicStarted = true;
                    else if (musicStarted || late) DropSong();
                }
            }
            catch { DropSong(); warn("音乐加载失败，保留原曲"); }
            bool audible = (music != null && music.isPlaying) ||
                (video != null && videoSound && video.isPlaying && art != null && art.enabled);
            var manager = Manager();
            var native = manager != null ? manager.BgmSource : null;
            if (!audible || original != native) RestoreMute();
            if (audible && native != null && original == null)
            {
                original = native;
                wasMute = native.mute;
                native.mute = true;
            }
        }

        void Layout()
        {
            float h = camera.orthographic ? camera.orthographicSize * 2 :
                20 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            float w = Mathf.Max(.01f, h * camera.aspect);
            float available = half ? h * .55f : h;
            var rect = (RectTransform)root.transform;
            rect.sizeDelta = new Vector2(w, h);
            var t = art.texture;
            float ratio = t.width / (float)Math.Max(t.height, 1);
            if (half)
            {
                float width = Mathf.Min(.95f * w, available * ratio);
                art.rectTransform.sizeDelta = new Vector2(width, width / ratio);
                art.rectTransform.anchoredPosition = new Vector2(0, (h - available) * .5f);
                art.uvRect = new Rect(0, 0, 1, 1);
            }
            else
            {
                art.rectTransform.sizeDelta = new Vector2(w, h);
                float crop = camera.aspect / ratio;
                art.uvRect = crop < 1 ? new Rect((1 - crop) * .5f, 0, crop, 1) :
                    new Rect(0, (1 - 1 / crop) * .5f, 1, 1 / crop);
            }
        }
        static void Close(ref UnityWebRequest req)
        {
            var old = req;
            req = null;
            if (old == null) return;
            try { if (!old.isDone) old.Abort(); }
            finally { old.Dispose(); }
        }
        void RestoreMute()
        {
            if (original != null && original.mute) original.mute = wasMute;
            original = null;
        }
        void DropPicture()
        {
            Close(ref imgLoad);
            if (art != null) { art.enabled = false; art.texture = null; }
            if (video != null)
            {
                video.errorReceived -= VideoError;
                video.Stop();
                video.targetTexture = null;
                Object.Destroy(video);
            }
            if (embedded != null) { embedded.Stop(); Object.Destroy(embedded); }
            if (surface != null) { surface.Release(); Object.Destroy(surface); }
            if (picture != null) Object.Destroy(picture);
            failed = videoSound = videoStarted = false;
            video = null; embedded = null; surface = null; picture = null; art = null;
        }
        void DropSong()
        {
            Close(ref songLoad);
            if (music != null) { music.Stop(); music.clip = null; Object.Destroy(music); }
            if (song != null) Object.Destroy(song);
            music = null; song = null; musicStarted = false;
        }
        internal void Stop()
        {
            RestoreMute();
            try { DropPicture(); }
            finally
            {
                try { DropSong(); }
                finally
                {
                    if (root != null) { root.SetActive(false); Object.Destroy(root); }
                    camera = null; root = null;
                }
            }
        }
    }
}
