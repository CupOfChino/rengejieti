using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace ValennaBattle
{
    [DefaultExecutionOrder(200)]
    internal sealed class ValennaMythicalDescriptionScroll : MonoBehaviour
    {
        private const float ReadingDelay = 1.35f;
        private const float LinesPerSecond = 1.25f;

        private Text _label;
        private RectTransform _text;
        private RectMask2D _mask;
        private Vector2 _originalSize;
        private Vector2 _originalPosition;
        private float _viewportHeight;
        private float _distance;
        private float _start;

        private void Restart(Text label)
        {
            Restore();
            _label = label;
            _text = label.rectTransform;
            _originalSize = _text.sizeDelta;
            _originalPosition = _text.anchoredPosition;
            _viewportHeight = _text.rect.height;
            OnEnable();
            LateUpdate();
        }

        private void OnEnable() => _start = Time.unscaledTime + ReadingDelay;

        private void LateUpdate()
        {
            if (_label == null || !_label.isActiveAndEnabled || _viewportHeight <= 0f) return;

            float height = Mathf.Ceil(_label.preferredHeight);
            float distance = height - _viewportHeight;
            if (distance <= 0.5f)
            {
                Restore();
                return;
            }

            if (_distance == 0f) EnableMask();
            if (_distance != distance)
            {
                _distance = distance;
                _text.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            }

            float speed = _label.fontSize * _label.lineSpacing * LinesPerSecond;
            float offset = Mathf.Clamp((Time.unscaledTime - _start) * speed, 0f, distance);
            // 扩展正文高度时让首行留在原位，然后只移动正文及其行内图标。
            _text.anchoredPosition = _originalPosition + Vector2.up * (offset - (1f - _text.pivot.y) * distance);
        }

        private void EnableMask()
        {
            // 原版效果栏的 Bottom 只包含 Text_Effect。保留原文字框边距，并沿用它的父子关系。
            var frame = (RectTransform)_text.parent;
            if (_mask == null && frame.GetComponent<RectMask2D>() != null) return;
            if (_mask == null) _mask = frame.gameObject.AddComponent<RectMask2D>();

            Rect rect = frame.rect;
            Vector3 min = frame.InverseTransformPoint(_text.TransformPoint(_text.rect.min));
            Vector3 max = frame.InverseTransformPoint(_text.TransformPoint(_text.rect.max));
            _mask.padding = new Vector4(Mathf.Max(0f, min.x - rect.xMin), Mathf.Max(0f, min.y - rect.yMin),
                Mathf.Max(0f, rect.xMax - max.x), Mathf.Max(0f, rect.yMax - max.y));
            _mask.enabled = true;
        }

        private void Restore()
        {
            if (_distance == 0f || _text == null) return;
            _text.sizeDelta = _originalSize;
            _text.anchoredPosition = _originalPosition;
            if (_mask != null) _mask.enabled = false;
            _distance = 0f;
        }

        private void OnDisable() => Restore();

        [HarmonyPatch(typeof(UICharacterMythicalItemInfoPanel), nameof(UICharacterMythicalItemInfoPanel.FreshMythicalItemView))]
        private static class Description
        {
            private static void Postfix(UICharacterMythicalItemInfoPanel __instance, MythicalItemData __0)
            {
                Text label = __instance.Text_Effect;
                if (label == null || __0?.Localization_Effct == null || __0.Index == -1) return;
                var scroll = label.GetComponent<ValennaMythicalDescriptionScroll>() ??
                    label.gameObject.AddComponent<ValennaMythicalDescriptionScroll>();
                scroll.Restart(label);
            }
        }
    }
}
