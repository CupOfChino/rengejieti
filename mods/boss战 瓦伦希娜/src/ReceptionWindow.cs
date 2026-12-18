#if DEP_CURRENT
using System;
using System.Collections.Generic;
using System.IO;
using BusCombat;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ValennaBattle
{
    // 战斗背景本身是裁切过的 RawImage。图层按原图定位，和镜头共用同一个 uvRect。
    internal sealed class ReceptionWindow : IDisposable
    {
        private readonly List<RawImage> _slots = new List<RawImage>();
        private readonly RectTransform _stage;
        private readonly CinemaBoard _duel;
        private readonly float _start;
        private int _used;

        private float _next;

        internal ReceptionWindow(RawImage background)
        {
            _duel = ReceptionCinema.ReadDuel();
            _start = Time.unscaledTime;
            _stage = new GameObject("Thumb Reception", typeof(RectTransform)).GetComponent<RectTransform>();
            _stage.SetParent(background.rectTransform, false);
            _stage.anchorMin = _stage.anchorMax = _stage.pivot = Vector2.zero;
            _stage.sizeDelta = new Vector2(2000f, 1200f);
        }


        private void Paint(string id, Rect rect, float angle, float alpha)
        {
            if (_used == _slots.Count)
            {
                var go = new GameObject("Thumb Layer", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                go.transform.SetParent(_stage, false);
                var image = go.GetComponent<RawImage>();
                image.raycastTarget = false;
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                _slots.Add(image);
            }
            var slot = _slots[_used++];
            slot.texture = ReceptionCinema.Image(id);
            slot.color = new Color(1f, 1f, 1f, alpha);
            var rt = slot.rectTransform;
            rt.anchoredPosition = new Vector2(rect.center.x, 1200f - rect.center.y);
            rt.sizeDelta = rect.size;
            rt.localRotation = Quaternion.Euler(0f, 0f, -angle);
            slot.enabled = true;
        }

        internal void Tick(RawImage background)
        {
            var uv = background.uvRect;
            var size = background.rectTransform.rect.size;
            if (uv.width <= 0 || uv.height <= 0 || size.x <= 0 || size.y <= 0) return;
            float w = size.x / uv.width, h = size.y / uv.height;
            _stage.localScale = new Vector3(w / 2000f, h / 1200f, 1f);
            _stage.anchoredPosition = new Vector2(-uv.x * w, -uv.y * h);
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 1f / 30f;
            int previous = _used;
            _used = 0;

            {
                float t = (now - _start) % _duel.duration;
                foreach (var layer in _duel.layers)
                    if (layer.Sample(t, 2000f, out Rect rect, out float angle, out float opacity))
                        Paint(layer.art, rect, angle, opacity);
            }
            for (int i = _used; i < previous; i++) _slots[i].enabled = false;
        }

        public void Dispose()
        {
            if (_stage != null)
            {
                _stage.gameObject.SetActive(false);
                Object.Destroy(_stage.gameObject);
            }

        }
    }
}
#endif
