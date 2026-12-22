#if DEP_CURRENT
using System;
using System.Collections.Generic;
using BusCombat;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ValennaBattle
{
    // 挂在拇指大厅真战场节点（2000×1200）下，随场景与战斗镜头同步缩放、平移。
    internal sealed class ReceptionWindow : IDisposable
    {
        private readonly List<SpriteRenderer> _slots = new List<SpriteRenderer>();
        private readonly Dictionary<Texture2D, Sprite> _sprites = new Dictionary<Texture2D, Sprite>();
        private readonly SpriteRenderer _hall;
        private readonly Transform _stage;
        private readonly CinemaBoard _duel;
        private readonly float _start;
        private int _used;
        private float _next;
        private bool _disposed;

        internal ReceptionWindow(SpriteRenderer hall)
        {
            _hall = hall;
            _duel = ReceptionCinema.ReadDuel();
            _start = Time.unscaledTime;
            _stage = new GameObject("Thumb Reception").transform;
            _stage.SetParent(hall.transform, false);
            _stage.localPosition = Vector3.zero;
            _stage.localRotation = Quaternion.identity;
            _stage.localScale = Vector3.one;
        }

        internal bool Matches(SpriteRenderer hall) =>
            !_disposed && _hall != null && ReferenceEquals(_hall, hall) && _stage != null;

        private Sprite SpriteFor(Texture2D texture)
        {
            if (texture == null) return null;
            if (_sprites.TryGetValue(texture, out var cached) && cached != null && cached.texture != null)
                return cached;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _sprites[texture] = sprite;
            return sprite;
        }

        private void Paint(string id, Rect rect, float angle, float alpha, Vector3 center, float pxX, float pxY)
        {
            string art = ReceptionCinema.WindowArt(id);
            Texture2D texture = ReceptionCinema.Image(art);
            Sprite sprite = SpriteFor(texture);
            if (sprite == null) return;
            if (_used == _slots.Count)
            {
                var go = new GameObject("Thumb Layer");
                go.transform.SetParent(_stage, false);
                var sr = go.AddComponent<SpriteRenderer>();
                _slots.Add(sr);
            }
            int index = _used++;
            SpriteRenderer slot = _slots[index];
            slot.gameObject.layer = _hall.gameObject.layer;
            slot.sortingLayerID = _hall.sortingLayerID;
            slot.sortingOrder = _hall.sortingOrder + 1 + index;
            slot.sprite = sprite;
            slot.flipX = art != id;
            slot.color = new Color(1f, 1f, 1f, alpha);
            Vector2 natural = sprite.bounds.size;
            Transform tr = slot.transform;
            tr.localPosition = new Vector3(center.x + (rect.center.x - 1000f) * pxX,
                center.y + (600f - rect.center.y) * pxY, 0f);
            tr.localRotation = Quaternion.Euler(0f, 0f, -angle);
            tr.localScale = new Vector3(
                natural.x > 0f ? (rect.width * pxX) / natural.x : 1f,
                natural.y > 0f ? (rect.height * pxY) / natural.y : 1f,
                1f);
            slot.enabled = true;
        }

        internal void Tick()
        {
            if (_disposed || _hall == null || _hall.sprite == null || _stage == null) return;
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + 1f / 30f;
            Bounds bounds = _hall.sprite.bounds;
            Vector3 size = bounds.size;
            if (size.x <= 0f || size.y <= 0f) return;
            float pxX = size.x / 2000f;
            float pxY = size.y / 1200f;
            int previous = _used;
            _used = 0;
            float t = (now - _start) % _duel.duration;
            foreach (var layer in _duel.layers)
                if (t < layer.keys[layer.keys.Length - 1][0] &&
                    layer.Sample(t, 2000f, out Rect rect, out float angle, out float opacity))
                    Paint(layer.art, rect, angle, opacity, bounds.center, pxX, pxY);
            for (int i = _used; i < previous; i++) _slots[i].enabled = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_stage != null)
            {
                _stage.gameObject.SetActive(false);
                Object.Destroy(_stage.gameObject);
            }
            foreach (var sprite in _sprites.Values)
                if (sprite != null) Object.Destroy(sprite);
            _sprites.Clear();
            _slots.Clear();
        }
    }
}
#endif
