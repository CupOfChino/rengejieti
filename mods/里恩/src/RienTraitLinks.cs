using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BusCombat;
using Game;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RienPartner
{
    // Unity Text 按实际字形给出顶点。用富文本的 alpha 暂存链接编号，写出网格前还原，
    // 故内联图标异步插入、换行和拖动都不需要推测汉字宽度或手算字符下标。
    internal sealed class RienTraitLinks : BaseMeshEffect, IPointerClickHandler
    {
        const int BaseId = 886163;
        const int Marker = 210;
        static readonly Regex Keyword = new Regex(
            @"(\[\[buff:([0-9]+)\]\]<color=#[0-9a-fA-F]{6})(>[^<]+</color>)", RegexOptions.Compiled);

        internal static bool Compact(int id) => (id >= 886163 && id <= 886169) || (id >= 886171 && id <= 886179);
        readonly Dictionary<byte, int> targets = new();
        internal static string Mark(string text) => Encode(text, 0, new Dictionary<byte, int>());

        // 每栏独立编号。沿用武器、解放、指令的字形标记，其余状态按出现顺序分配。
        // 0/1 是行内图标的透明占位，255 是普通字形，均不作链接。
        static string Encode(string text, int current, Dictionary<byte, int> ids)
        {
            var markers = new Dictionary<int, byte>();
            return Keyword.Replace(text, m =>
            {
                if (!int.TryParse(m.Groups[2].Value, out int id) || id <= 0 || id == current) return m.Value;
                if (!markers.TryGetValue(id, out byte code))
                {
                    int next = Compact(id) ? Marker + id - BaseId : Marker - 1 - markers.Count;
                    if (next < 2) return m.Value;
                    markers[id] = code = (byte)next;
                    ids[code] = id;
                }
                return m.Groups[1].Value + code.ToString("X2") + m.Groups[3].Value;
            });
        }

        internal string Bind(string text, int current)
        {
            targets.Clear();
            hits.Clear();
            foreach (var line in lines) line.enabled = false;
            return Encode(text, current, targets);
        }

        readonly List<(int id, Rect box, Color32 color)> hits = new();
        readonly List<Image> lines = new();
        internal Action<int> Select;
        bool dirty;

        public override void ModifyMesh(VertexHelper vertices)
        {
            hits.Clear();
            dirty = true;
            if (!IsActive()) return;
            var v = default(UIVertex);
            for (int i = 0; i + 3 < vertices.currentVertCount; i += 4)
            {
                vertices.PopulateUIVertex(ref v, i);
                if (!targets.TryGetValue(v.color.a, out int id)) continue;
                Color32 color = v.color;
                color.a = 255;
                Vector2 min = v.position, max = min;
                for (int j = i; j < i + 4; j++)
                {
                    vertices.PopulateUIVertex(ref v, j);
                    min = Vector2.Min(min, v.position);
                    max = Vector2.Max(max, v.position);
                    v.color = color;
                    vertices.SetUIVertex(v, j);
                }
                if (max.x - min.x < .1f) continue;
                if (hits.Count > 0)
                {
                    var last = hits[hits.Count - 1];
                    if (last.id == id && min.x >= last.box.xMin && min.x - last.box.xMax < 10 &&
                        min.y <= last.box.yMax + 2 && max.y >= last.box.yMin - 2)
                    {
                        min = Vector2.Min(min, last.box.min);
                        max = Vector2.Max(max, last.box.max);
                        hits.RemoveAt(hits.Count - 1);
                    }
                }
                hits.Add((id, Rect.MinMaxRect(min.x, min.y, max.x, max.y), color));
            }
        }

        void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            for (int i = 0; i < hits.Count; i++)
            {
                if (i == lines.Count)
                {
                    var line = new GameObject("RienKeyword", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                    line.raycastTarget = false;
                    var r = line.rectTransform;
                    r.SetParent(transform, false);
                    r.anchorMin = r.anchorMax = ((RectTransform)transform).pivot;
                    r.pivot = Vector2.up;
                    lines.Add(line);
                }
                var hit = hits[i];
                var image = lines[i];
                image.enabled = true;
                image.color = hit.color;
                image.rectTransform.sizeDelta = new Vector2(hit.box.width, 1f);
                image.rectTransform.anchoredPosition = new Vector2(hit.box.xMin, hit.box.yMin - 1);
            }
            for (int i = hits.Count; i < lines.Count; i++) lines[i].enabled = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (e.dragging || e.button != PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,
                    e.position, e.pressEventCamera, out var point)) return;
            foreach (var hit in hits)
                if (point.x >= hit.box.xMin - 2 && point.x <= hit.box.xMax + 2 &&
                    point.y >= hit.box.yMin - 3 && point.y <= hit.box.yMax + 2)
                {
                    Select?.Invoke(hit.id);
                    return;
                }
        }
    }
}
