using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using System.IO;
using UnityEngine.Networking;
namespace CustomBattleBg.Status
{
    internal static class BurstArt
    {
        private static readonly Dictionary<string, Sprite> Sprites = new();
        internal static Sprite StaggerNib => Get("stagger_nib");
        internal static Sprite StaggerBadge => Get("stagger_badge");
        internal static Sprite TremorBurstIcon => Get("tremor_burst_icon");
        internal static Sprite ScorchBurstIcon => Get("scorch_burst_icon");
        private static Task<AudioClip> sound;

        private static Sprite Get(string key)
        {
            if (Sprites.TryGetValue(key, out var cached) && cached != null) return cached;
            using var file = typeof(BurstArt).Assembly.GetManifestResourceStream("CustomBattleBg.Status." + key + ".png");
            if (file == null) return null;
            using var buffer = new MemoryStream();
            file.CopyTo(buffer);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = key,
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(texture, buffer.ToArray(), true))
            {
                UnityEngine.Object.Destroy(texture);
                return null;
            }
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), texture.width, 0, SpriteMeshType.FullRect);
            sprite.name = key;
            Sprites[key] = sprite;
            return sprite;
        }

        internal static void Play(BattleRole source, int count)
        {
            if (StatusHooks.BurstSound != null) StatusHooks.BurstSound(source, count);
            else if (count > 0) _ = PlayDefault(BattleHelper.FightContent, count);
        }

        private static async Task<AudioClip> Load()
        {
            var path = Path.Combine(CustomBattleBgPlugin.Store.ModRoot, "resource", "status", "tremor.ogg");
            using var request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
            var operation = request.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            if (request.result != UnityWebRequest.Result.Success) throw new IOException(request.error);
            return DownloadHandlerAudioClip.GetContent(request);
        }

        private static async Task PlayDefault(BattleFightContent fight, int count)
        {
            try
            {
                AudioClip clip = await (sound ??= Load());
                if (clip == null) { sound = null; return; }
                if (!BattleHelper.IsInBattle || !ReferenceEquals(fight, BattleHelper.FightContent) || fight.IsFightOver ||
                    !PrefabSingleton<AudioManager>.HasInstance) return;
                var manager = PrefabSingleton<AudioManager>.Instance;
                if (manager.AudioNode == null) return;
                var child = new GameObject("TremorAudio");
                child.transform.SetParent(manager.AudioNode, false);
                var voice = child.AddComponent<AudioSource>();
                voice.outputAudioMixerGroup = manager.MixerGroups[1];
                voice.PlayOneShot(clip, manager.SoundVolume * (1f + 0.125f * Math.Min(4, count - 1)));
                UnityEngine.Object.Destroy(child, clip.length + 0.25f);
            }
            catch (Exception error)
            {
                sound = null;
                CustomBattleBgPlugin.LogError("震颤引爆音效加载失败 " + error.Message);
            }
        }
    }
}
