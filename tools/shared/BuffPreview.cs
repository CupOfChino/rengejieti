using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if CUSTOM_BATTLE_BG
using UIFactory = CustomBattleBg.UIFactory;
#else
using UIFactory = XinEditor.UIFactory;
#endif

namespace DepersonalModUI
{
    internal sealed class BuffPreview : MonoBehaviour
    {
        private const float HoverDelay = 0.25f;
        private const float PreferredWidth = 330f;
        private const float ScreenMargin = 12f;
        private const float ListGap = 8f;
        private const float Padding = 12f;
        private const float TextGap = 5f;

        private RectTransform _canvas;
        private RectTransform _panel;
        private Text _title;
        private Text _summary;
        private Text _description;
        private RectTransform _list;
        private RectTransform _row;
        private string _label;
        private int _value;
        private Func<int, BuffPreviewInfo> _getPreview;
        private float _showAt;

        private void Awake()
        {
            _canvas = (RectTransform)GetComponentInParent<Canvas>().transform;
            Image background = UIFactory.Panel(_canvas, "BuffPreview", UIFactory.PanelColor);
            background.raycastTarget = false;
            _panel = background.rectTransform;

            _title = UIFactory.Label(_panel, "Name", "", 20, TextAnchor.UpperLeft);
            _title.color = UIFactory.HintColor;
            _title.verticalOverflow = VerticalWrapMode.Truncate;
            _summary = UIFactory.Label(_panel, "Summary", "", 16, TextAnchor.UpperLeft);
            _summary.verticalOverflow = VerticalWrapMode.Truncate;
            _description = UIFactory.Label(_panel, "Description", "", 18, TextAnchor.UpperLeft);
            _description.verticalOverflow = VerticalWrapMode.Truncate;
            _panel.gameObject.SetActive(false);
        }

        internal void Enter(RectTransform list, RectTransform row, string label, int value,
            Func<int, BuffPreviewInfo> getPreview)
        {
            _list = list;
            _row = row;
            _label = label;
            _value = value;
            _getPreview = getPreview;
            Defer();
        }

        internal void Exit(RectTransform row)
        {
            if (_row == row)
            {
                Clear();
            }
        }

        internal void ClearList(RectTransform list)
        {
            if (_list == list)
            {
                Clear();
            }
        }

        internal void ListScrolled(RectTransform list)
        {
            if (_list == list)
            {
                Defer();
            }
        }

        private void Defer()
        {
            _showAt = Time.unscaledTime + HoverDelay;
            _panel.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_row == null || _panel.gameObject.activeSelf || Time.unscaledTime < _showAt)
            {
                return;
            }
            if (!_row.gameObject.activeInHierarchy)
            {
                Clear();
                return;
            }

            Show();
        }

        private void Show()
        {
            Rect bounds = _canvas.rect;
            float width = Mathf.Min(PreferredWidth, bounds.width - ScreenMargin * 2f);
            float maxHeight = bounds.height - ScreenMargin * 2f;
            float textWidth = width - Padding * 2f;

            BuffPreviewInfo info = _getPreview(_value);
            _title.text = _label;
            _summary.text = info.Summary;
            _description.text = info.Description;
            UIFactory.Place(_title.rectTransform, Padding, Padding, textWidth, 0f);
            UIFactory.Place(_summary.rectTransform, Padding, 0f, textWidth, 0f);
            UIFactory.Place(_description.rectTransform, Padding, 0f, textWidth, 0f);

            float textHeight = Mathf.Max(0f, maxHeight - Padding * 2f - TextGap * 2f);
            float summaryLine = _summary.fontSize * 1.5f;
            float descriptionLine = _description.fontSize * 1.5f;
            float titleHeight = Mathf.Min(Mathf.Ceil(_title.preferredHeight),
                Mathf.Max(0f, textHeight - summaryLine - descriptionLine));
            float summaryHeight = Mathf.Min(Mathf.Ceil(_summary.preferredHeight),
                Mathf.Max(0f, textHeight - titleHeight - descriptionLine));
            float descriptionHeight = Mathf.Min(Mathf.Ceil(_description.preferredHeight),
                textHeight - titleHeight - summaryHeight);
            float summaryY = Padding + titleHeight + TextGap;
            float descriptionY = summaryY + summaryHeight + TextGap;
            float height = descriptionY + descriptionHeight + Padding;

            UIFactory.Place(_title.rectTransform, Padding, Padding, textWidth, titleHeight);
            UIFactory.Place(_summary.rectTransform, Padding, summaryY, textWidth, summaryHeight);
            UIFactory.Place(_description.rectTransform, Padding, descriptionY, textWidth, descriptionHeight);

            float listLeft = _canvas.InverseTransformPoint(
                _list.TransformPoint(new Vector3(_list.rect.xMin, 0f, 0f))).x;
            float listRight = _canvas.InverseTransformPoint(
                _list.TransformPoint(new Vector3(_list.rect.xMax, 0f, 0f))).x;
            float rowTop = _canvas.InverseTransformPoint(
                _row.TransformPoint(new Vector3(0f, _row.rect.yMax, 0f))).y;
            float rightSpace = bounds.xMax - ScreenMargin - listRight - ListGap;
            float leftSpace = listLeft - ListGap - bounds.xMin - ScreenMargin;
            bool useRight = rightSpace >= width || rightSpace >= leftSpace;
            float left = useRight ? listRight + ListGap : listLeft - ListGap - width;
            left = Mathf.Clamp(left, bounds.xMin + ScreenMargin, bounds.xMax - ScreenMargin - width);
            float top = Mathf.Clamp(rowTop, bounds.yMin + ScreenMargin + height, bounds.yMax - ScreenMargin);

            UIFactory.Place(_panel, left - bounds.xMin, bounds.yMax - top, width, height);
            _panel.SetAsLastSibling();
            _panel.gameObject.SetActive(true);
        }

        private void Clear()
        {
            _list = null;
            _row = null;
            _label = null;
            _getPreview = null;
            if (_panel != null)
            {
                _panel.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            Clear();
        }
    }

    internal sealed class BuffPreviewRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private BuffPreview _preview;
        private RectTransform _list;
        private RectTransform _row;
        private string _label;
        private int _value;
        private Func<int, BuffPreviewInfo> _getPreview;

        internal void Bind(BuffPreview preview, RectTransform list, RectTransform row, string label, int value,
            Func<int, BuffPreviewInfo> getPreview)
        {
            _preview = preview;
            _list = list;
            _row = row;
            _label = label;
            _value = value;
            _getPreview = getPreview;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _preview.Enter(_list, _row, _label, _value, _getPreview);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _preview.Exit(_row);
        }
    }
}
