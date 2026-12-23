using System;
using System.IO;
using System.Collections.Generic;
using BusCoop;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UnityEngine.Video;

public static class PlaybackTests
{
    public static int Run()
    {
        var failures = new List<string>();
        int checks = 0;
        void Test(bool ok, string label)
        {
            if (!ok) throw new Exception("播放状态异常 " + label);
            checks++;
        }

        var camera = new Camera();
        var player = new Playback(failures.Add);
        var mixer = PrefabSingleton<AudioManager>.Instance;
        var native = mixer.BgmSource;
        var clip = native.clip = new AudioClip();
        native.time = 3;
        native.isPlaying = true;
        var picture = Path.GetFullPath("预览.jpg");
        var movie = Path.GetFullPath("领域.mp4");
        var song = Path.GetFullPath("音乐.ogg");
        player.Begin(camera, new MediaChoice(picture, song, false, true), 2, false);
        var audio = UnityWebRequestMultimedia.Last;
        var image = UnityWebRequestTexture.Last;
        image.isDone = true;
        player.Tick(camera, 3);
        Test(RawImage.Last.enabled && image.Disposed && !native.mute, "图片先到，原曲继续");
        audio.isDone = true;
        player.Tick(camera, 16);
        var playing = AudioSource.Last;
        Test(playing.isPlaying && playing.time == 4 && playing.loop && audio.Disposed && native.mute, "开始后追帧并静音");
        Test(playing.outputAudioMixerGroup == mixer.MixerGroups[0] && native.clip == clip && native.time == 3 && native.isPlaying,
            "使用原混音器，不替换原曲");
        mixer.BgmSource = new AudioSource { mute = true };
        player.Tick(camera, 17);
        Test(!native.mute && mixer.BgmSource.mute, "游戏更换了音源");
        player.Stop();
        Test(mixer.BgmSource.mute && !playing.isPlaying && !RawImage.Last.enabled, "保持用户原有静音");
        mixer.BgmSource = native;

        player.Begin(camera, new MediaChoice(picture, song, false, false), 10, false);
        image = UnityWebRequestTexture.Last;
        image.result = UnityWebRequest.Result.Failure;
        image.isDone = UnityWebRequestMultimedia.Last.isDone = true;
        player.Tick(camera, 12);
        Test(native.mute && !RawImage.Last.enabled && !AudioSource.Last.loop && AudioSource.Last.time == 2, "坏图不影响单曲");
        AudioSource.Last.Stop();
        player.Tick(camera, 20);
        Test(!native.mute, "单曲播完恢复原曲");
        player.Begin(camera, new MediaChoice(picture, song, false, false), 10, false);
        audio = UnityWebRequestMultimedia.Last;
        audio.result = UnityWebRequest.Result.Failure;
        audio.isDone = UnityWebRequestTexture.Last.isDone = true;
        player.Tick(camera, 11);
        Test(!native.mute && RawImage.Last.enabled && failures.Count == 2, "坏曲不影响图片");
        player.Begin(camera, new MediaChoice(null, song, false, false), 10, false);
        UnityWebRequestMultimedia.Last.isDone = true;
        player.Tick(camera, 20);
        Test(!native.mute && !AudioSource.Last.isPlaying, "重连时不重放已结束的单曲");

        player.Begin(camera, new MediaChoice(movie, null, true, false), 5, true);
        var video = VideoPlayer.Last;
        video.isPrepared = true;
        player.Tick(camera, 32);
        var surface = video.targetTexture;
        Test(video.time == 7 && video.isPlaying && !native.mute && surface.width == 1920, "仅预备好，首帧未出");
        video.frame = 7;
        player.Tick(camera, 33);
        Test(RawImage.Last.enabled && native.mute && video.audioOutputMode == VideoAudioOutputMode.AudioSource, "视频声轨");
        video.errorReceived(video, "error");
        player.Tick(camera, 34);
        Test(!RawImage.Last.enabled && !native.mute && surface.Released && !video.isPlaying, "视频中断复原");
        player.Begin(camera, new MediaChoice(movie, null, false, false), 0, false);
        video = VideoPlayer.Last;
        video.isPrepared = true;
        video.frame = 0;
        player.Tick(camera, 1);
        Test(RawImage.Last.enabled && !native.mute && video.audioOutputMode == VideoAudioOutputMode.None,
            "缺独立音乐使用原曲");
        player.Begin(camera, new MediaChoice(movie, null, false, false), 0, true);
        video = VideoPlayer.Last;
        video.isPrepared = true;
        video.frame = 0;
        video.audioTrackCount = 0;
        player.Tick(camera, 1);
        Test(RawImage.Last.enabled && !native.mute, "无声视频保留原曲");

        player.Begin(camera, new MediaChoice(picture, song, false, false), 0, false);
        audio = UnityWebRequestMultimedia.Last;
        image = UnityWebRequestTexture.Last;
        player.Stop();
        player.Stop();
        Test(audio.Aborted && image.Aborted && audio.Disposed && image.Disposed && !native.mute, "切场取消两项");
        player.Begin(camera, new MediaChoice(picture, song, false, false), 0, false);
        Time.realtimeSinceStartup = 21;
        player.Tick(camera, 21);
        Test(!native.mute && UnityWebRequestMultimedia.Last.Aborted && UnityWebRequestTexture.Last.Aborted,
            "超时释放并保持原版");
        player.Stop();
        return checks;
    }
}
