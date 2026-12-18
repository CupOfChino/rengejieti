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

#if BUS_GAMEPLAY
    // 状态弹窗只保留可见行。已选项单独留在编辑器中，追加搜索结果不会覆盖值或滚动位置。
    internal sealed class StatusRows
    {
        internal readonly struct Choice
        {
            internal readonly int Value;
            internal readonly string Label;
            internal Choice(int value,string label) { Value=value; Label=label; }
        }
        static readonly System.Collections.Generic.List<Choice> catalog=new();
        static int generation=-1,cursor;
        static bool english,sorted;
        static StatusRows opened;
        readonly System.Collections.Generic.List<Choice> filtered=new();
        readonly System.Collections.Generic.HashSet<int> seen=new();
        readonly RectTransform list,content;
        readonly ScrollRect scroll;
        readonly BuffPreview preview;
        readonly Func<int,BuffPreviewInfo> describe;
        readonly Action<int,string> select;
        readonly Func<Choice[]> initial;
        readonly Button[] rows;
        readonly Text[] labels;
        readonly BuffPreviewRow[] tips;
        readonly float width;
        int first=-1;
        string filter="";

        internal StatusRows(RectTransform list,ScrollRect scroll,BuffPreview preview,Func<int,BuffPreviewInfo> describe,
            int visible,float width,Func<Choice[]> initial,Action<int,string> select)
        {
            this.list=list; this.scroll=scroll; this.content=scroll.content; this.preview=preview;
            this.width=width; this.describe=describe; this.select=select; this.initial=initial;
            rows=new Button[visible+2]; labels=new Text[rows.Length]; tips=new BuffPreviewRow[rows.Length];
            scroll.onValueChanged.AddListener(delegate { if (opened==this) Draw(false); });
        }

        internal static void Step()
        {
            BusCombat.Gameplay.EditorStatuses.Step();
            int current=BusCombat.Gameplay.EditorStatuses.Generation;
#if CUSTOM_BATTLE_BG
            bool en=CustomBattleBg.DomainText.IsEnglish;
#else
            bool en=XinEditor.XinText.IsEnglish;
#endif
            if (current!=generation || english!=en)
            {
                cursor=0; english=en; generation=current; sorted=false; catalog.Clear();
                opened?.Filter(opened.filter);
            }
            var configs=BusCombat.Gameplay.EditorStatuses.Rows;
            long start=System.Diagnostics.Stopwatch.GetTimestamp();
            int before=catalog.Count;
            int end=Math.Min(cursor+32,configs.Count);
            while(cursor<end)
            {
                var cfg=configs[cursor++];
#if CUSTOM_BATTLE_BG
                if(cfg.Comment?.StartsWith(CustomBattleBg.DomainConstants.CommentTag)==true)continue;
                string name=CustomBattleBg.DomainEditorWindow.ResolveBuffName(cfg);
                int value=CustomBattleBg.DomainEffectPreset.BuffOffset+cfg.Id;
#else
                if(!XinEditor.HeartBuffCatalog.IsUsableStatic(cfg))continue;
                string name=XinEditor.HeartBuffCatalog.ResolveBuffName(cfg);
                int value=XinEditor.HeartConstants.EffectBuffOffset+cfg.Id;
#endif
                if(!string.IsNullOrEmpty(name))catalog.Add(new Choice(value,(en?"[Status] ":"【状态】")+name));
                if(System.Diagnostics.Stopwatch.GetTimestamp()-start>=System.Diagnostics.Stopwatch.Frequency/2000)break;
            }
            if (opened!=null && opened.list!=null && opened.list.gameObject.activeInHierarchy)
            {
                if(catalog.Count!=before)opened.Append(before);
            }
            else if(!sorted && BusCombat.Gameplay.EditorStatuses.Ready && cursor==configs.Count)
            {
                catalog.Sort((a,b)=>a.Value.CompareTo(b.Value));
                sorted=true;
            }
        }

        internal void Close() { if(opened==this)opened=null; }
        internal void Filter(string text)
        {
            if (!list.gameObject.activeInHierarchy)return;
            opened=this; filter=text??""; first=-1; seen.Clear(); filtered.Clear();
            foreach(var item in initial())Include(item);
            scroll.StopMovement();
            content.anchoredPosition=Vector2.zero;
            Append(0);
        }
        void Include(Choice item)
        {
            if ((filter.Length==0 || (item.Label??"").IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0) &&
                seen.Add(item.Value))filtered.Add(item);
        }
        void Append(int offset)
        {
            for(int i=offset;i<catalog.Count;i++)Include(catalog[i]);
            content.sizeDelta=new Vector2(0f,Mathf.Max(8f,filtered.Count*36f+4f));
            Draw(true);
        }
        void Draw(bool force)
        {
            int top=Mathf.Max(0,Mathf.FloorToInt(content.anchoredPosition.y/36f));
            if(!force && top==first)return;
            first=top;
            for(int i=0;i<rows.Length;i++)
            {
                int index=top+i;
                if(index>=filtered.Count)
                {
                    if(rows[i]!=null)rows[i].gameObject.SetActive(false);
                    continue;
                }
                if(rows[i]==null)
                {
                    int row=i;
                    var button=rows[i]=UIFactory.TextButton(content,"Visible"+i,"",delegate {
                        int at=first+row;
                        if(at>=0 && at<filtered.Count)select(filtered[at].Value,filtered[at].Label);
                    },false,18);
                    var text=labels[i]=button.transform.Find("Text").GetComponent<Text>();
                    text.alignment=TextAnchor.MiddleLeft;
                    text.horizontalOverflow=HorizontalWrapMode.Overflow;
                    UIFactory.Stretch(text.rectTransform,10f,6f,2f,2f);
                    tips[i]=button.gameObject.AddComponent<BuffPreviewRow>();
                }
                var item=filtered[index];
                var rt=(RectTransform)rows[i].transform;
                rt.gameObject.SetActive(true);
                UIFactory.Place(rt,2f,2f+index*36f,width-24f,34f);
                labels[i].text=item.Label;
                tips[i].enabled=item.Value!=0;
                tips[i].Bind(preview,list,rt,item.Label,item.Value,describe);
            }
        }
    }
#endif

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
