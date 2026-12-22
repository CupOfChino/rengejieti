using System;
using System.IO;
using System.Reflection;
using Game;
using MOD;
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
#if DEP_CURRENT
        private const string HallTextureKey = "valenna_thumb_hall";
        private static BattleFightContent _windowFight;
        private static SpriteRenderer _windowHall;
        private static ReceptionWindow _window;
        private static bool _windowFailed;
        private static int _nextHallScan;
#endif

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

#if DEP_CURRENT
        // 两条接待均在进入战斗前建立作用域。只在拿到本场对象后申请，不依赖敌方出场顺序。
        private static ReceptionMedia _media;

        private sealed class ReceptionMedia : IDisposable
        {
            internal readonly ModuleRecordData Record = BattleHelper.Record;
            internal BattleFightContent Fight;
            internal IDisposable Lease;
            internal bool Denied, Waiting = true;

            internal void Release()
            {
                Waiting = false;
                var lease = Lease;
                var fight = Fight;
                Lease = null;
                Fight = null;
                if (lease == null) return;
                try { ValennaReceptionMusic.EndFor(fight); }
                finally { lease.Dispose(); }
            }

            public void Dispose()
            {
                if (ReferenceEquals(this, _media)) _media = null;
                Release();
            }
        }

        internal static IDisposable OpenReception()
        {
            _media?.Dispose();
            return _media = new ReceptionMedia();
        }

        internal static void ProtectReception(bool starting = false)
        {
            var media = _media;
            if (media == null || (!starting && !media.Waiting) ||
                !ReferenceEquals(media.Record, BattleHelper.Record)) return;
            var fight = BattleHelper.FightContent;
            if (fight == null || ReferenceEquals(media.Fight, fight) || fight.IsFightOver ||
                fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return;
            media.Release();
            media.Fight = fight;
            var lease = BusCombat.BattleMedia.Protect(fight, Owner);
            if (!ReferenceEquals(media.Fight, fight)) { lease?.Dispose(); return; }
            media.Lease = lease;
            media.Denied = lease == null;
        }

        // 重开可复用同一个 fight。卸载后不在 Update 中重抢，等下一场的战前回调。
        internal static void ReleaseReception(BattleFightContent fight)
        {
            if (_media != null && ReferenceEquals(_media.Fight, fight)) _media.Release();
        }

        internal static void CloseReception() => _media?.Dispose();
        internal static bool MediaDenied => _media?.Denied == true;

        private static bool CanPlay(BattleFightContent fight)
        {
            ProtectReception();
            return _media?.Lease != null && ReferenceEquals(_media.Fight, fight) &&
                ReferenceEquals(fight, BattleHelper.FightContent) && ReferenceEquals(_media.Record, BattleHelper.Record);
        }
#endif

        internal static void PlayOpening(BattleFightContent fight)
        {
#if DEP_CURRENT
            if (!CanPlay(fight)) return;
#endif
            ValennaReceptionMusic.Begin(fight, Path.Combine(_assets, FullTrack));
        }

        // 接待战已改为独立世界场景 VALENNAHALL，此处仅接管短版 BGM，不再叠加相机绑定背景板。
        internal static bool PlayIntroVisual()
        {
#if DEP_CURRENT
            if (!CanPlay(BattleHelper.FightContent)) return false;
#endif
            return DomainApi.PlayBgm(Owner, IntroScene, "卢西奥接待");
        }

        // 伙伴瓦伦希娜在其他副本手动装填/切背景时仍沿用自定义背景板。
        internal static void Play()
        {
#if DEP_CURRENT
            if (_media != null) return;
#endif
            bool applied = ValennaReceptionMusic.Active
                ? DomainApi.PlayBackground(Owner, Scene, Action)
                : DomainApi.PlayVisual(Owner, Scene, Action);
            if (applied) AttachBackground();
        }

        internal static void PlayFullMusic()
        {
#if DEP_CURRENT
            if (!CanPlay(BattleHelper.FightContent)) return;
#endif
            DomainApi.PlayBgm(Owner, Scene, "瓦伦希娜登场");
        }

#if DEP_CURRENT
        internal static void ClearReceptionWindow()
        {
            _window?.Dispose();
            _window = null;
            _windowHall = null;
            _windowFight = null;
            _windowFailed = false;
            _nextHallScan = 0;
        }

        internal static void TickReceptionWindow()
        {
            if (!ValennaReceptionMusic.Active || ValennaReceptionMusic.Joined || ReceptionCinema.Breached)
            {
                if (_window != null || _windowHall != null || _windowFight != null) ClearReceptionWindow();
                return;
            }
            var fight = BattleHelper.FightContent;
            if (fight == null) { ClearReceptionWindow(); return; }
            if (!ReferenceEquals(_windowFight, fight))
            {
                ClearReceptionWindow();
                _windowFight = fight;
            }
            if (_windowFailed) return;
            try
            {
                if (_windowHall == null || !_windowHall.gameObject.activeInHierarchy || _windowHall.sprite == null)
                {
                    if (_window != null) { _window.Dispose(); _window = null; }
                    if (Time.frameCount < _nextHallScan) return;
                    _nextHallScan = Time.frameCount + 15;
                    _windowHall = FindHallRenderer(fight);
                    if (_windowHall == null || _windowHall.sprite == null) return;
                }
                if (_window == null || !_window.Matches(_windowHall))
                {
                    _window?.Dispose();
                    _window = new ReceptionWindow(_windowHall);
                }
                _window.Tick();
            }
            catch (Exception e)
            {
                _windowFailed = true;
                _window?.Dispose();
                _window = null;
                ValennaPlugin.Instance.Warn("拇指大厅远景关闭 " + e.Message);
            }
        }

        private static SpriteRenderer FindHallRenderer(BattleFightContent fight)
        {
            var entity = fight?.Room?.RoomEntity;
            if (entity == null) return null;
            foreach (var editor in entity.GetComponentsInChildren<CustomSpriteRenderEditor>(true))
            {
                if (editor == null) continue;
                string key = editor.Config?.SpriteTexture?.Key;
                if (!string.Equals(key, HallTextureKey, StringComparison.Ordinal) &&
                    !string.Equals(editor.gameObject.name, HallTextureKey, StringComparison.Ordinal))
                    continue;
                var sr = editor.GetComponent<SpriteRenderer>();
                if (sr != null && sr.sprite != null) return sr;
            }
            return null;
        }
#endif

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

        internal void Attach(RawImage image, object layer, FieldInfo coverUv)
        {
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
