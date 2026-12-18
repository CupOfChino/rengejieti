using System.IO;
using System.Reflection;
using Game;
using CustomBattleBg;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ValennaBattle
{
    internal static class ValennaBattleScene
    {
        private const string Owner = "ttrpg.valenna-battle";
        private const string Scene = "thumbfinger";
        private const string IntroScene = "thumbfinger-lucio";
        internal const string IntroTrack = "Battle_Cp9_Boss_1.ogg";
        internal const string FullTrack = "Battle_Cp9_Boss_1_2.ogg";
        private static string _assets;
        internal static string Assets => _assets;
        private const string Action = "装填子弹、切换背景";
        private const string BackgroundFile = "battle_thumb.png";

        internal static void Register(string pluginPath)
        {
            string modRoot = Path.GetDirectoryName(Path.GetDirectoryName(pluginPath));
            _assets = Path.Combine(modRoot, "resource", "battle-scene");
            RegisterScene(Scene, FullTrack);
            RegisterScene(IntroScene, IntroTrack);
        }

        private static void RegisterScene(string id, string track)
        {
            DomainApi.RegisterDomain(Owner, id, new DomainDefinition
            {
                DisplayName = Action,
                AssetRoot = _assets,
                BackgroundPath = BackgroundFile,
                BgmPath = track,
                BgmLoop = true
            });
        }

        internal static void PlayOpening(BattleFightContent fight) =>
            ValennaReceptionMusic.Begin(fight, Path.Combine(_assets, FullTrack));

        internal static bool PlayIntroVisual()
        {
            if (!DomainApi.PlayVisual(Owner, IntroScene, "卢西奥接待")) return false;
            AttachBackground();
            return true;
        }

        internal static void Play()
        {
            bool applied = ValennaReceptionMusic.Active
                ? DomainApi.PlayBackground(Owner, Scene, Action)
                : DomainApi.PlayVisual(Owner, Scene, Action);
            if (applied) AttachBackground();
        }

        internal static void PlayFullMusic() => DomainApi.PlayBgm(Owner, Scene, "瓦伦希娜登场");

        private static void AttachBackground()
        {
            var layerType = typeof(DomainApi).Assembly.GetType("CustomBattleBg.BattleBgLayer");
            if (layerType == null) return;
            object layer = AccessTools.Field(layerType, "_instance")?.GetValue(null);
            FieldInfo coverUv = AccessTools.Field(layerType, "_baseUv");
            if (layer == null || AccessTools.Field(layerType, "_visual")?.GetValue(layer) is not RawImage image ||
                image == null || image.texture == null || coverUv?.FieldType != typeof(Rect)) return;
            ValennaBackgroundZoom zoom = image.GetComponent<ValennaBackgroundZoom>();
            if (zoom == null) zoom = image.gameObject.AddComponent<ValennaBackgroundZoom>();
            zoom.Attach(image, layer, coverUv);
#if DEP_CURRENT
            // 完整接待入场直接铺满，伙伴手动换图仍沿用前置的横向展开。
            if (ValennaReceptionMusic.Active && layer is MonoBehaviour host &&
                AccessTools.Field(layerType, "_maskRt")?.GetValue(layer) is RectTransform mask &&
                AccessTools.Field(layerType, "_reveal")?.GetValue(layer) is Coroutine reveal)
            {
                host.StopCoroutine(reveal);
                mask.sizeDelta = new Vector2(image.rectTransform.sizeDelta.x, mask.sizeDelta.y);
                AccessTools.Field(layerType, "_reveal").SetValue(layer, null);
            }
#endif
        }
    }

    internal sealed class ValennaBackgroundZoom : MonoBehaviour
    {
        private const float BackgroundZoom = 2f;
        private const float DownwardShift = 0.1f;
        private const float SwaySpeed = 0.5f;
        private RawImage _image;
        private Texture _texture;
        private object _layer;
        private FieldInfo _coverUv;
        private float _swayAmplitude;
        private float _swayPeriod;
#if DEP_CURRENT
        private ReceptionWindow _window;
        private bool _failed;
        private void OnDestroy() => _window?.Dispose();

        private void UpdateWindow()
        {
            if (_failed) return;
            if (!ValennaReceptionMusic.Active || ValennaReceptionMusic.Joined || ReceptionCinema.Breached)
            {
                _window?.Dispose();
                _window = null;
                return;
            }
            try
            {
                _window ??= new ReceptionWindow(_image);
                _window.Tick(_image);
            }
            catch (System.Exception e)
            {
                _failed = true;
                _window?.Dispose();
                _window = null;
                ValennaPlugin.Instance.Warn("拇指大厅远景关闭 " + e.Message);
            }
        }
#endif

        internal void Attach(RawImage image, object layer, FieldInfo coverUv)
        {
#if DEP_CURRENT
            _window?.Dispose();
            _window = null;
            _failed = false;
#endif
            _image = image;
            _texture = image.texture;
            _layer = layer;
            _coverUv = coverUv;
            _swayAmplitude = ReadSwaySetting("SwayAmplitude", DomainConstants.BgSwayAmplitude);
            _swayPeriod = ReadSwaySetting("SwayPeriod", DomainConstants.BgSwayPeriod);
            LateUpdate();
        }

        private static float ReadSwaySetting(string name, float fallback) =>
            AccessTools.Field(typeof(CustomBattleBgPlugin), name)?.GetValue(null) is float value ? value : fallback;

        private void LateUpdate()
        {
            if (_image == null || _image.texture != _texture)
            {
                Destroy(this);
                return;
            }
            // 基于当前分辨率的静态铺图范围计算，避免叠加背景模组已写入的摇晃偏移。
            _image.uvRect = SceneUv((Rect)_coverUv.GetValue(_layer), Time.unscaledTime, _swayAmplitude, _swayPeriod);
#if DEP_CURRENT
            UpdateWindow();
#endif
        }

        private static Rect SceneUv(Rect background, float seconds, float amplitude, float period)
        {
            Vector2 size = background.size / BackgroundZoom;
            float maximumAmplitude = (1f - 1f / DomainConstants.BgSwayOverscan) * 0.5f;
            float phase = seconds * (2f * Mathf.PI * SwaySpeed / Mathf.Max(period, 1f));
            float sway = Mathf.Sin(phase) * Mathf.Clamp(amplitude, 0f, maximumAmplitude);
            // UV 向上取样，画面内容向下移动可见高度的 10%。
            Vector2 offset = new Vector2(sway, size.y * DownwardShift);
            return new Rect(background.center + offset - size * 0.5f, size);
        }
    }
}
