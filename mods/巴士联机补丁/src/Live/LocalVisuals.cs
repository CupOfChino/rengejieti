using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game;
using ProjectX.Modding;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using XinEditor;
using Object = UnityEngine.Object;

namespace BusCoop
{
    public sealed partial class Entry
    {
        sealed class Glow
        {
            internal RoleModel Model;
            internal ShinAttachment Attachment;
            internal Vector3 Before, Scale, Offset, Size;
            internal bool Seen;
        }

        // SourcePath 通常指向 Bus 里的入口 DLL。仅定位已经启用的自定义心，不从网络接收路径。
        static string ShinLocation()
        {
            foreach (var mod in RuntimeModLoader.LoadedMods)
            {
                if (!string.Equals(mod.Id, "cupofchino.XinEditor", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(mod.SourcePath)) continue;
                string source = Path.GetFullPath(mod.SourcePath);
                string folder = Directory.Exists(source) ? source : Path.GetDirectoryName(source);
                string file = Path.Combine(folder, "XinEditor.dll.bytes");
                return File.Exists(file) ? file : Path.Combine(folder, "Bus", "XinEditor.dll.bytes");
            }
            return null;
        }

        void RestoreGlow(Transform t, Glow g)
        {
            var attachment = g.Attachment;
            g.Attachment = null;
            try { attachment?.Dispose(); }
            catch (Exception e) { Warn("释放心光失败 " + e.GetType().Name); }
            if (t == null) return;
            // 脚点补偿在子节点完成。只复原仍由本补丁设置的载体参数。
            if (t.localPosition == g.Offset) t.localPosition = g.Before;
            if (t.localScale == g.Size) t.localScale = g.Scale;
        }

        readonly Dictionary<Transform, Glow> glows = new();
        readonly Dictionary<BattleRole, int[]> placements = new();
        BattlePlan placedPlan;
        float nextGlow;
        void FindGlows(BattleFightContent fight)
        {
            foreach (var g in glows.Values) g.Seen = false;
            if (scene.Active)
            {
                var plan = scene.Peer.Current.Plan;
                if (placedPlan == null)
                {
                    try { ShinPlayer.Locate(ShinLocation()); }
                    catch (Exception e)
                    {
                        ShinPlayer.Locate(null);
                        Warn("定位心光失败 " + e.GetType().Name);
                    }
                }
                if (placedPlan != plan) { placements.Clear(); placedPlan = plan; }
                foreach (var a in fight.Allies)
                {
                    if (a?.Data == null || !scene.HasPlayer(a.Key) || a.IsDeath || a.IsRemoved || a.IsEscape ||
                        a.GetBuff(Hearts.Id) == null) continue;
                    var model = a.Model;
                    if (model == null || model.FxList == null) continue;
                    foreach (var fx in model.FxList)
                    {
                        if (fx == null || !fx.activeInHierarchy ||
                            fx.GetComponent<RTECustomAnimConfig>()?.ConfigData?.EffectName != "xin_glow") continue;
                        var t = fx.transform;
                        if (!placements.TryGetValue(a, out var p))
                        {
                            var def = plan.Definition(a.Key, Profiles.Heart);
                            p = def.Length == Profiles.VisualHeart ? def.Skip(Profiles.HeartValues).ToArray() :
                                def.Length == 0 && a.Key == scene.LocalRole ?
                                Profiles.HeartPlacement(Application.persistentDataPath, a.Data.RoleLibraryKey) : null;
                            placements[a] = p;
                        }
                        if (!glows.TryGetValue(t, out var g) || g.Model != model)
                        {
                            if (g != null) RestoreGlow(t, g);
                            glows[t] = g = new Glow { Model = model, Before = t.localPosition,
                                Scale = t.localScale, Attachment = new ShinAttachment(t) };
                        }
                        g.Seen = true;
                        float Value(int i, float fallback) => p == null ? fallback : p[i] / (float)Profiles.Units;
                        g.Offset = new Vector3(Value(0, 0f), Value(1, 0f), 0);
                        g.Size = new Vector3(Value(2, .30f), Value(3, .30f), 1);
                    }
                }
            }
            foreach (var t in glows.Keys.Where(t => t == null || !glows[t].Seen).ToArray())
            {
                RestoreGlow(t, glows[t]);
                glows.Remove(t);
            }
        }
        // 使用官方生成的帧特效及其父挂点。Start 或配置重载覆盖局部参数时，随 LateUpdate 重新应用。
        partial void FrameVisuals(BattleFightContent fight)
        {
            float now = Time.realtimeSinceStartup;
            if (domain) TickOpening(now);
            if (!heart || !scene.Active)
            {
                if (placedPlan != null || glows.Count != 0) ClearGlows();
                return;
            }
            if (now >= nextGlow)
            {
                nextGlow = now + .15f;
                try { FindGlows(fight); }
                catch { ClearGlows(); throw; }
            }
            foreach (var pair in glows)
            {
                var t = pair.Key;
                var g = pair.Value;
                if (!g.Seen) continue;
                if (t == null || g.Model == null || !t.gameObject.activeInHierarchy)
                {
                    RestoreGlow(t, g);
                    g.Model = null;
                    g.Seen = false;
                    continue;
                }
                try
                {
                    if (t.localPosition != g.Offset) t.localPosition = g.Offset;
                    if (t.localScale != g.Size) t.localScale = g.Size;
                    g.Attachment?.Tick(g.Model, Time.deltaTime);
                }
                catch (Exception e)
                {
                    RestoreGlow(t, g);
                    Warn("本地心光播放失败 " + e.GetType().Name);
                }
            }
        }

        GameObject cueRoot;
        RectTransform bubble;
        Transform anchor;
        float lineEnd, audioDeadline;
        UnityWebRequest openingRequest;
        AudioSource openingSource;
        AudioClip openingClip;
        partial void ShowDomainOpening(BattleRole actor, string line, string sound)
        {
            StopOpening();
            if (line == null && sound == null) return;
            cueRoot = new GameObject("BusCoopOpening", typeof(RectTransform));
            if (line != null)
            {
                var model = actor?.Model;
                var hud = model != null ? model.Hud : null;
                var label = hud != null ? hud.Text_CharacterName ?? hud.Text_RoleName ?? hud.Text_Name : null;
                if (label != null && label.font != null)
                {
                    anchor = model.Trans_Head != null ? model.Trans_Head : model.Trans_Center;
                    var canvas = cueRoot.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 3000;
                    var box = new GameObject("Opening", typeof(RectTransform));
                    bubble = (RectTransform)box.transform;
                    bubble.SetParent(cueRoot.transform, false);
                    bubble.anchorMin = bubble.anchorMax = Vector2.zero;
                    var image = box.AddComponent<Image>();
                    image.color = new Color(.035f, .025f, .019f, .93f);
                    image.raycastTarget = false;
                    var text = new GameObject("Line", typeof(RectTransform)).AddComponent<Text>();
                    text.transform.SetParent(bubble, false);
                    text.rectTransform.anchorMin = Vector2.zero;
                    text.rectTransform.anchorMax = Vector2.one;
                    text.rectTransform.offsetMin = new Vector2(12, 5);
                    text.rectTransform.offsetMax = new Vector2(-12, -5);
                    text.font = label.font;
                    text.alignment = TextAnchor.MiddleCenter;
                    text.supportRichText = text.raycastTarget = false;
                    text.color = new Color(1f, .91f, .72f);
                    int size = Mathf.Clamp(Screen.height / 40, 18, 38);
                    text.fontSize = text.resizeTextMaxSize = size;
                    text.resizeTextMinSize = 11;
                    text.resizeTextForBestFit = true;
                    text.text = line;
                    bubble.sizeDelta = new Vector2(Mathf.Min(Screen.width * .8f, size * (line.Length > 8 ? 15 : 8)),
                        size * (line.Contains("\n") ? 3.2f : 1.8f));
                    lineEnd = Time.realtimeSinceStartup + 2.5f;
                }
            }
            if (sound == null) return;
            AudioType type = Path.GetExtension(sound).ToLowerInvariant() switch
            {
                ".ogg" => AudioType.OGGVORBIS, ".mp3" => AudioType.MPEG, _ => AudioType.WAV
            };
            openingRequest = UnityWebRequestMultimedia.GetAudioClip(new Uri(Path.GetFullPath(sound)).AbsoluteUri, type);
            audioDeadline = Time.realtimeSinceStartup + 5;
            openingRequest.SendWebRequest();
        }
        void TickOpening(float now)
        {
            if (cueRoot == null) return;
            if (!scene.Active) { StopOpening(); return; }
            if (bubble != null)
            {
                if (now >= lineEnd) { Object.Destroy(bubble.gameObject); bubble = null; }
                else
                {
                    Vector3 point = anchor == null ? new Vector3(Screen.width / 2f, Screen.height * .7f, 1) :
                        sceneCamera.WorldToScreenPoint(anchor.position);
                    bubble.gameObject.SetActive(point.z > 0);
                    var half = bubble.sizeDelta * .5f;
                    bubble.anchoredPosition = new Vector2(Mathf.Clamp(point.x, half.x, Screen.width - half.x),
                        Mathf.Clamp(point.y + half.y + 15f, half.y, Screen.height - half.y));
                }
            }
            if (openingRequest != null && (openingRequest.isDone || now >= audioDeadline))
            {
                try
                {
                    if (openingRequest.isDone && openingRequest.result == UnityWebRequest.Result.Success)
                        openingClip = DownloadHandlerAudioClip.GetContent(openingRequest);
                    if (openingClip != null && PrefabSingleton<AudioManager>.HasInstance)
                    {
                        var manager = PrefabSingleton<AudioManager>.Instance;
                        openingSource = cueRoot.AddComponent<AudioSource>();
                        openingSource.playOnAwake = false;
                        if (manager.MixerGroups?.Length > 1) openingSource.outputAudioMixerGroup = manager.MixerGroups[1];
                        openingSource.volume = manager.SoundVolume;
                        openingSource.clip = openingClip;
                        openingSource.Play();
                    }
                }
                finally { CloseOpeningRequest(); }
            }
            if (bubble == null && openingRequest == null && (openingSource == null || !openingSource.isPlaying))
                StopOpening();
        }
        void CloseOpeningRequest()
        {
            var req = openingRequest;
            openingRequest = null;
            if (req == null) return;
            try { if (!req.isDone) req.Abort(); }
            finally { req.Dispose(); }
        }
        void StopOpening()
        {
            CloseOpeningRequest();
            if (openingSource != null) openingSource.Stop();
            if (openingClip != null) Object.Destroy(openingClip);
            if (cueRoot != null) Object.Destroy(cueRoot);
            openingSource = null;
            openingClip = null;
            cueRoot = null;
            bubble = null;
            anchor = null;
        }
        void ClearGlows()
        {
            foreach (var pair in glows) RestoreGlow(pair.Key, pair.Value);
            glows.Clear();
            placements.Clear();
            placedPlan = null;
            nextGlow = 0;
        }
        partial void ClearVisuals()
        {
            ClearGlows();
            StopOpening();
        }
    }
}
