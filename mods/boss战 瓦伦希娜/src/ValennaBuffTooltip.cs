using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace ValennaBattle
{
    [DefaultExecutionOrder(200)]
    internal sealed class ValennaBuffTooltip : MonoBehaviour
    {
        private const float HeightFraction = 0.46f;
        private const float ReadingDelay = 1.35f;
        private const float LinesPerSecond = 1.25f;

        private UIDetailedTipPanel _panel;
        private Text _label;
        private RectTransform _body, _background, _canvas, _viewport;
        private LayoutElement _viewportLayout;
        private ContentSizeFitter _bodyFitter, _backgroundFitter;
        private ContentSizeFitter.FitMode _originalFit;
        private bool _bodyFitterEnabled, _offsetPosition, _limited;
        private VerticalWrapMode _wrap;
        private ETipAlignmentType _alignment;
        private Transform _parent;
        private int _index;
        private Vector2 _min, _max, _pivot, _bodySize, _backgroundSize;
        private Vector3 _bodyPosition, _origin;
        private string _previousText;
        private float _previousWidth, _previousCanvasHeight, _headerHeight, _distance, _start;

        internal static void Start(UIDetailedTipPanel panel, LocalizationKeyData description, Vector3 position,
            ETipAlignmentType alignment, bool offsetPosition)
        {
            if (description?.TarKey?.StartsWith("valenna.Buff.", StringComparison.Ordinal) != true ||
                !panel.IsOpen || panel.PanelType != EDetailTipType.Common || panel.Text_NameContent == null)
                return;
            var scroll = panel.GetComponent<ValennaBuffTooltip>() ?? panel.gameObject.AddComponent<ValennaBuffTooltip>();
            scroll.Restore();
            scroll._panel = panel;
            scroll._label = panel.Text_NameContent;
            scroll._body = scroll._label.rectTransform;
            scroll._background = panel.Image_BG.rectTransform;
            Canvas canvas = panel.SelfCanvas != null ? panel.SelfCanvas : panel.GetComponentInParent<Canvas>();
            scroll._canvas = canvas != null ? canvas.rootCanvas.transform as RectTransform : panel.transform as RectTransform;
            scroll._origin = position;
            scroll._alignment = alignment;
            scroll._offsetPosition = offsetPosition;
            scroll._previousText = null;
        }

        private void LateUpdate()
        {
            if (_label == null || !_panel.IsOpen || _panel.PanelType != EDetailTipType.Common ||
                !_label.isActiveAndEnabled || _canvas == null || _canvas.rect.height <= 0f) return;
            RefreshLayout();
            if (_limited)
            {
                float speed = _label.fontSize * _label.lineSpacing * LinesPerSecond;
                _body.anchoredPosition = new Vector2(0f, Mathf.Clamp((Time.unscaledTime - _start) * speed, 0f, _distance));
            }
        }

        private void RefreshLayout()
        {
            float canvasHeight = _canvas.rect.height;
            float width = _body.rect.width;
            if (_previousText == _label.text && _previousWidth == width && _previousCanvasHeight == canvasHeight) return;
            _previousText = _label.text;
            _previousWidth = width;
            _previousCanvasHeight = canvasHeight;
            float limit = canvasHeight * HeightFraction;
            if (!_limited)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_background);
                width = _body.rect.width;
                _previousWidth = width;
                if (_background.rect.height <= limit || width <= 0f) return;
                _headerHeight = Mathf.Max(0f, _background.rect.height - _body.rect.height);
                Mount(width);
            }

            float bodyHeight = Mathf.Max(1f, Mathf.Ceil(_label.preferredHeight));
            float height = Mathf.Min(bodyHeight, Mathf.Max(1f, limit - _headerHeight));
            _viewportLayout.minHeight = _viewportLayout.preferredHeight = height;
            _viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            _body.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, bodyHeight);
            _background.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, _headerHeight + height);
            _distance = bodyHeight - height;
#if DEP_CURRENT
            _panel.FreshOriginUIPos(_origin, _alignment);
            _ = _panel.CheckDisplayPosAndClampPosToSafeArea();
#else
            if (_offsetPosition) _panel.FreshOriginPos(_origin, _alignment);
            else _panel.FreshPos(_origin, _alignment);
#endif
        }

        private void Mount(float width)
        {
            _parent = _body.parent;
            _index = _body.GetSiblingIndex();
            _min = _body.anchorMin;
            _max = _body.anchorMax;
            _pivot = _body.pivot;
            _bodySize = _body.sizeDelta;
            _bodyPosition = _body.anchoredPosition3D;
            _backgroundSize = _background.sizeDelta;
            _wrap = _label.verticalOverflow;
            _bodyFitter = _body.GetComponent<ContentSizeFitter>();
            if (_bodyFitter != null)
            {
                _bodyFitterEnabled = _bodyFitter.enabled;
                _bodyFitter.enabled = false;
            }
            _backgroundFitter = _background.GetComponent<ContentSizeFitter>();
            if (_backgroundFitter != null)
            {
                _originalFit = _backgroundFitter.verticalFit;
                _backgroundFitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            }
            if (_viewport == null)
            {
                var clip = new GameObject("ValennaBuffDescriptionClip", typeof(RectTransform), typeof(RectMask2D),
                    typeof(LayoutElement));
                _viewport = (RectTransform)clip.transform;
                _viewportLayout = clip.GetComponent<LayoutElement>();
            }

            RestoreBodyRect(_viewport);
            _viewportLayout.minWidth = _viewportLayout.preferredWidth = width;
            _viewport.gameObject.SetActive(true);
            _body.SetParent(_viewport, false);
            _body.anchorMin = Vector2.up;
            _body.anchorMax = Vector2.one;
            _body.pivot = new Vector2(0.5f, 1f);
            _body.sizeDelta = Vector2.zero;
            _body.anchoredPosition3D = Vector3.zero;
            _label.verticalOverflow = VerticalWrapMode.Overflow;
            _start = Time.unscaledTime + ReadingDelay;
            _limited = true;
        }

        private void RestoreBodyRect(RectTransform rect)
        {
            rect.SetParent(_parent, false);
            rect.SetSiblingIndex(_index);
            rect.anchorMin = _min;
            rect.anchorMax = _max;
            rect.pivot = _pivot;
            rect.sizeDelta = _bodySize;
            rect.anchoredPosition3D = _bodyPosition;
        }

        private void Restore()
        {
            if (_limited)
            {
                RestoreBodyRect(_body);
                _viewport.gameObject.SetActive(false);
                _label.verticalOverflow = _wrap;
                if (_bodyFitter != null) _bodyFitter.enabled = _bodyFitterEnabled;
                if (_backgroundFitter != null) _backgroundFitter.verticalFit = _originalFit;
                _background.sizeDelta = _backgroundSize;
                _limited = false;
            }
            _label = null;
        }

        private void OnDisable() => Restore();

        [HarmonyPatch(typeof(UIDetailedTipPanel), nameof(UIDetailedTipPanel.Close))]
        private static class RestoreOnClose
        {
            private static void Prefix(UIDetailedTipPanel __instance) =>
                __instance.GetComponent<ValennaBuffTooltip>()?.Restore();
        }
    }
}
