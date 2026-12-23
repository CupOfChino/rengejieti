// 仅在验收进程使用。由测试控制异步完成、首帧、音源状态和错误，运行正式 Playback 的全部分支。
using System;
using UnityEngine;
using UnityEngine.Networking;

public class PrefabSingleton<T> where T : new()
{
    public static T Instance = new();
    public static bool HasInstance => Instance != null;
}
public class AudioManager
{
    public AudioSource BgmSource = new();
    public object[] MixerGroups = { new object() };
}
namespace UnityEngine
{
    public class Object { public static void Destroy(object o) { } }
    public class Camera
    {
        public bool orthographic = true;
        public float orthographicSize = 4, fieldOfView = 50, aspect = 1.5f;
        public RectTransform transform = new();
    }
    public class GameObject
    {
        public RectTransform transform = new();
        public GameObject(string name, params Type[] types) { }
        public T AddComponent<T>() where T : new() => new T();
        public void SetActive(bool active) { }
    }
    public class RectTransform
    {
        public void SetParent(RectTransform parent, bool local) { }
        public Vector2 sizeDelta, anchoredPosition;
        public Vector3 localScale, localPosition;
        public Quaternion localRotation;
    }
    public struct Vector3 { public static Vector3 one; public Vector3(float x, float y, float z) { } }
    public struct Vector2 { public Vector2(float x, float y) { } }
    public struct Quaternion { public static Quaternion identity; }
    public struct Rect { public Rect(float x, float y, float w, float h) { } }
    public enum RenderMode { WorldSpace }
    public class Canvas { public string sortingLayerName; public int sortingOrder; public RenderMode renderMode; }
    public class CanvasRenderer { }
    public static class Time { public static float realtimeSinceStartup; }
    public static class Mathf
    {
        public const float Deg2Rad = 0.01745329f;
        public static float Tan(float a) => MathF.Tan(a);
        public static int Max(int a, int b) => Math.Max(a,b);
        public static float Max(float a, float b) => Math.Max(a,b);
        public static float Min(float a, float b) => Math.Min(a,b);
    }
    public enum AudioType { MPEG, OGGVORBIS, WAV, UNKNOWN }
    public class AudioClip { public float length = 10; }
    public class AudioSource
    {
        public static AudioSource Last;
        public bool playOnAwake, loop, mute, isPlaying;
        public float spatialBlend, time;
        public object outputAudioMixerGroup;
        public AudioClip clip;
        public void Play() { Last = this; isPlaying = true; }
        public void Stop() => isPlaying = false;
    }
    public class Texture2D { public int width = 4, height = 3; }
    public enum RenderTextureFormat { ARGB32 }
    public class RenderTexture : Texture2D
    {
        public bool Released;
        public RenderTexture(int w, int h, int depth, RenderTextureFormat format) { width = w; height = h; }
        public bool Create() => true;
        public void Release() => Released = true;
    }
}
namespace UnityEngine.UI
{
    public class RawImage
    {
        public static RawImage Last;
        public RawImage() { Last = this; }
        public bool raycastTarget, enabled;
        public RectTransform rectTransform = new();
        public Texture2D texture;
        public Rect uvRect;
    }
}
namespace UnityEngine.Networking
{
    public class UnityWebRequest
    {
        public enum Result { Success, Failure }
        public Result result;
        public bool isDone, Aborted, Disposed;
        public void SendWebRequest() { }
        public void Dispose() => Disposed = true;
        public void Abort() => Aborted = true;
    }
    public static class UnityWebRequestTexture
    {
        public static UnityWebRequest Last;
        public static UnityWebRequest GetTexture(string uri, bool flag) => Last = new();
    }
    public static class UnityWebRequestMultimedia
    {
        public static UnityWebRequest Last;
        public static UnityWebRequest GetAudioClip(string uri, AudioType kind) => Last = new();
    }
    public static class DownloadHandlerTexture { public static Texture2D GetContent(UnityWebRequest req) => new(); }
    public static class DownloadHandlerAudioClip { public static AudioClip GetContent(UnityWebRequest req) => new(); }
}
namespace UnityEngine.Video
{
    public enum VideoAudioOutputMode { None, AudioSource }
    public enum VideoRenderMode { RenderTexture }
    public enum VideoSource { Url }
    public class VideoPlayer
    {
        public static VideoPlayer Last;
        public VideoAudioOutputMode audioOutputMode;
        public VideoRenderMode renderMode;
        public VideoSource source;
        public string url;
        public int controlledAudioTrackCount, audioTrackCount = 1, frame = -1;
        public uint width = 3840, height = 2160;
        public bool isLooping, skipOnDrop, isPrepared, isPlaying, canSetTime = true, playOnAwake;
        public double time, length = 20;
        public RenderTexture targetTexture;
        public Action<VideoPlayer,string> errorReceived;
        public void EnableAudioTrack(int i, bool active) { }
        public void SetTargetAudioSource(int i, AudioSource output) { }
        public void Prepare() => Last = this;
        public void Play() => isPlaying = true;
        public void Stop() => isPlaying = false;
    }
}
