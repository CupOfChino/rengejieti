using UnityEngine;
using UnityEngine.UI;

namespace DuoActionSlot
{
    [DefaultExecutionOrder(200)]
    internal sealed class SlotSkillTooltip : MonoBehaviour
    {
        private const float HeightFraction = 0.46f;
        private const float ReadingDelay = 1.35f;
        private const float LinesPerSecond = 1.25f;

        private UIDetailedTipPanel _panel;
        private GameObject _source;
        private Text _label;
        private RectTransform _body, _background, _canvas, _viewport;
        private LayoutElement _viewportLayout;
        private ContentSizeFitter _bodyFitter, _backgroundFitter;
        private ContentSizeFitter.FitMode _backgroundFit;
        private bool _bodyFitterEnabled, _limited;
        private VerticalWrapMode _originalWrap;
        private RectState _bodyState;
        private Vector2 _backgroundSize;
        private Vector3 _position;
        private string _measuredText;
        private float _measuredWidth, _measuredCanvasHeight;
        private float _chromeHeight, _scrollDistance, _scrollStart;

#if DEP_CURRENT
        internal static async void Open(GameObject source, LocalizationKeyData description, Vector3 position,
            LocalizationKeyData name)
#else
        internal static void Open(GameObject source, LocalizationKeyData description, Vector3 position,
            LocalizationKeyData name)
#endif
        {
            var panel = PrefabSingleton<UIDetailedTipPanel>.Instance;
#if DEP_CURRENT
            await panel.Open(description, position, name, ETipAlignmentType.Center, source);
            if (panel == null || !panel.IsOpen || source == null) return;
#else
            panel.Open(description, position, name);
#endif
            var scroll = panel.GetComponent<SlotSkillTooltip>() ?? panel.gameObject.AddComponent<SlotSkillTooltip>();
            scroll.Begin(panel, source, position);
        }

        internal static void Close(GameObject source)
        {
            if (!PrefabSingleton<UIDetailedTipPanel>.HasInstance) return;
            var panel = PrefabSingleton<UIDetailedTipPanel>.Instance;
            var scroll = panel.GetComponent<SlotSkillTooltip>();
            if (scroll != null && scroll._source == source) panel.Close();
        }

        private void Begin(UIDetailedTipPanel panel, GameObject source, Vector3 position)
        {
            _panel = panel;
            _source = source;
            _position = position;
            _label = panel.Text_NameContent;
            _body = _label.rectTransform;
            _background = panel.Image_BG.rectTransform;
            Canvas canvas = panel.SelfCanvas != null ? panel.SelfCanvas : panel.GetComponentInParent<Canvas>();
            _canvas = canvas != null ? canvas.rootCanvas.transform as RectTransform : panel.transform as RectTransform;
            _measuredText = null;
            RefreshLayout();
        }

        private void LateUpdate()
        {
            if (_panel == null || !_panel.IsOpen || _panel.PanelType != EDetailTipType.Common) return;
            if (_source == null || !_source.activeInHierarchy)
            {
                if (_label != null) _panel.Close();
                return;
            }

            RefreshLayout();
            if (!_limited) return;
            float lineHeight = _label.fontSize * _label.lineSpacing;
            _body.anchoredPosition = new Vector2(0f,
                ScrollOffset(_scrollDistance, lineHeight, Time.unscaledTime - _scrollStart));
        }

        private static float ScrollOffset(float distance, float lineHeight, float seconds) =>
            Mathf.Clamp(seconds * lineHeight * LinesPerSecond, 0f, distance);

        private static float MaxPanelHeight(float canvasHeight) => canvasHeight * HeightFraction;

        private void RefreshLayout()
        {
            if (_canvas == null || _canvas.rect.height <= 0f) return;
            float canvasHeight = _canvas.rect.height;
            float width = _body.rect.width;
            if (_measuredText == _label.text && _measuredWidth == width && _measuredCanvasHeight == canvasHeight)
                return;

            _measuredText = _label.text;
            _measuredWidth = width;
            _measuredCanvasHeight = canvasHeight;
            float heightLimit = MaxPanelHeight(canvasHeight);
            if (!_limited)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_background);
                width = _body.rect.width;
                _measuredWidth = width;
                if (_background.rect.height <= heightLimit || width <= 0f) return;
                _chromeHeight = Mathf.Max(0f, _background.rect.height - _body.rect.height);
                MountViewport(width);
            }

            float viewportHeight = Mathf.Max(1f, heightLimit - _chromeHeight);
            float textHeight = Mathf.Ceil(_label.preferredHeight);
            viewportHeight = Mathf.Min(Mathf.Max(1f, textHeight), viewportHeight);
            _viewportLayout.minHeight = _viewportLayout.preferredHeight = viewportHeight;
            _viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewportHeight);
            _body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(1f, textHeight));
            _background.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Min(heightLimit, _chromeHeight + viewportHeight));
            _scrollDistance = Mathf.Max(0f, textHeight - viewportHeight);
#if DEP_CURRENT
            _panel.FreshOriginUIPos(_position, ETipAlignmentType.Center);
            _ = _panel.CheckDisplayPosAndClampPosToSafeArea();
#else
            _panel.FreshPos(_position, ETipAlignmentType.Center);
#endif
        }

        private void MountViewport(float width)
        {
            _bodyState = new RectState(_body);
            _backgroundSize = _background.sizeDelta;
            _originalWrap = _label.verticalOverflow;
            _bodyFitter = _body.GetComponent<ContentSizeFitter>();
            if (_bodyFitter != null)
            {
                _bodyFitterEnabled = _bodyFitter.enabled;
                _bodyFitter.enabled = false;
            }
            _backgroundFitter = _background.GetComponent<ContentSizeFitter>();
            if (_backgroundFitter != null)
            {
                _backgroundFit = _backgroundFitter.verticalFit;
                _backgroundFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }

            if (_viewport == null)
            {
                var clip = new GameObject("ActionSlotDescriptionClip", typeof(RectTransform),
                    typeof(RectMask2D), typeof(LayoutElement));
                _viewport = (RectTransform)clip.transform;
                _viewportLayout = clip.GetComponent<LayoutElement>();
            }
            _bodyState.Apply(_viewport);
            _viewportLayout.minWidth = _viewportLayout.preferredWidth = width;
            _viewport.gameObject.SetActive(true);
            // 保留原有正文和子图标，只移动正文。标题和分隔线仍由原版排版。
            _body.SetParent(_viewport, false);
            _body.anchorMin = new Vector2(0f, 1f);
            _body.anchorMax = new Vector2(1f, 1f);
            _body.pivot = new Vector2(0.5f, 1f);
            _body.sizeDelta = Vector2.zero;
            _body.anchoredPosition3D = Vector3.zero;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _scrollStart = Time.unscaledTime + ReadingDelay;
            _limited = true;
        }

        internal void RestoreLayout()
        {
            if (_limited)
            {
                _bodyState.Apply(_body);
                _viewport.gameObject.SetActive(false);
                _label.verticalOverflow = _originalWrap;
                if (_bodyFitter != null) _bodyFitter.enabled = _bodyFitterEnabled;
                if (_backgroundFitter != null) _backgroundFitter.verticalFit = _backgroundFit;
                _background.sizeDelta = _backgroundSize;
                _limited = false;
            }
            _label = null;
            _source = null;
        }

        private readonly struct RectState
        {
            private readonly Transform _parent;
            private readonly int _index;
            private readonly Vector2 _min, _max, _pivot, _size;
            private readonly Vector3 _position;

            internal RectState(RectTransform rect)
            {
                _parent = rect.parent;
                _index = rect.GetSiblingIndex();
                _min = rect.anchorMin;
                _max = rect.anchorMax;
                _pivot = rect.pivot;
                _size = rect.sizeDelta;
                _position = rect.anchoredPosition3D;
            }

            internal void Apply(RectTransform rect)
            {
                rect.SetParent(_parent, false);
                rect.SetSiblingIndex(_index);
                rect.anchorMin = _min;
                rect.anchorMax = _max;
                rect.pivot = _pivot;
                rect.sizeDelta = _size;
                rect.anchoredPosition3D = _position;
            }
        }
    }
}
