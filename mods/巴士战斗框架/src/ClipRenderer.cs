using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BusCombat
{
    internal sealed class ClipRenderer : IDisposable
    {
        private readonly CombatClip _clip;
        private readonly Playback _options;
        private readonly Dictionary<string, Frames> _assets;
        private readonly Dictionary<string, Sprite> _images = new();
        private readonly SpriteRenderer[] _layers;
        private readonly Sprite[] _cut;
        private readonly GameObject _root;
        internal ClipRenderer(CombatClip clip, Playback options, SpriteRenderer actor, SpriteRenderer target)
        {
            _clip = clip;
            _options = options;
            _assets = clip.imported.ToDictionary(f => f.id);
            _layers = new SpriteRenderer[clip.layers.Length];
            _cut = new Sprite[_layers.Length];
            _root = new GameObject("BusCombat.Effects");
            try
            {
                for (int i = 0; i < _layers.Length; i++)
                {
                    var layer = clip.layers[i];
                    if (!_assets.ContainsKey(layer.asset) && options.SpriteFor == null && options.Draw == null)
                        throw new FormatException("未内嵌素材，请提供 SpriteFor 或 Draw。缺少 " + layer.asset);
                    var obj = new GameObject(layer.name ?? layer.asset);
                    obj.transform.SetParent(_root.transform, false);
                    obj.layer = actor.gameObject.layer;
                    var r = _layers[i] = obj.AddComponent<SpriteRenderer>();
                    r.sortingLayerID = actor.sortingLayerID;
                    int min = Math.Min(actor.sortingOrder, target.sortingOrder);
                    int max = Math.Max(actor.sortingOrder, target.sortingOrder);
                    r.sortingOrder = layer.behind ? min - _layers.Length + i : max + 1 + i;
                    r.enabled = false;
                }
            }
            catch { Dispose(); throw; }
        }

        private Sprite Resolve(string key, float time)
        {
            var custom = _options.SpriteFor?.Invoke(key, time);
            if (custom != null) return custom;
            if (!_assets.TryGetValue(key, out var asset)) return null;
            string url = asset.frames[asset.Index(time)];
            if (_images.TryGetValue(url, out var sprite)) return sprite;
            byte[] bytes = Convert.FromBase64String(url.Substring(url.IndexOf(',') + 1));
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            try
            {
                if (!ImageConversion.LoadImage(tex, bytes, true)) throw new FormatException("素材解码失败 " + key);
                tex.filterMode = tex.width > 128 || tex.height > 128 ? FilterMode.Bilinear : FilterMode.Point;
                sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f,.5f), 100, 0, SpriteMeshType.FullRect);
                return _images[url] = sprite;
            }
            catch { Object.Destroy(tex); throw; }
        }

        internal void Paint(float time, Vector3 actor, Vector3 target, Vector3 middle, Vector3 forward, Vector3 up, float height)
        {
            float unit = height / 184;
            var normal = Vector3.Cross(forward, up).normalized;
            var basis = Quaternion.LookRotation(normal, up);
            for (int i = 0; i < _layers.Length; i++)
            {
                var l = _clip.layers[i];
                var r = _layers[i];
                r.enabled = false;
                if (_cut[i] != null) { Object.Destroy(_cut[i]); _cut[i] = null; }
                float local = time - l.start;
                // JSON 会把 11/30 秒写成 0.366667，按帧采样时与命中事件共用容差。
                if (local < -.00001f || local > l.duration + .00001f) continue;
                local = Mathf.Clamp(local, 0, l.duration);
                float t = Mathf.Clamp01(local / l.duration);
                float sweep = l.motionTime > 0 ? CombatClip.Ease(local / l.motionTime) : 0;
                float x = l.x + l.travelX * sweep, y = l.y + l.travelY * sweep;
                float angle = l.angle + l.turn * sweep, size = l.size, alpha = l.opacity, reveal = 1;
                float phase = 2 * Mathf.PI * t;
                switch (l.motion)
                {
                    case "fade": alpha *= CombatClip.Ease(t * 2.5f); break;
                    case "reveal": reveal = CombatClip.Ease(t * 1.8f); break;
                    case "fall": y -= (t*t - .55f) * 184; angle += 110 * t; alpha *= Mathf.Clamp01((1-t)*4); break;
                    case "spin": angle += 360*t; break;
                    case "rise": y += 92*CombatClip.Ease(t); alpha *= 1-CombatClip.Ease(t); break;
                    case "pulse":
                        float p = .5f - .5f*Mathf.Cos(phase);
                        size *= Mathf.Lerp(.84f,1.1f,p); alpha *= Mathf.Lerp(.7f,1,p); break;
                    case "orbit": x += 73.6f*Mathf.Sin(phase); y -= 33.12f*Mathf.Cos(phase); break;
                }
                var feet = l.side == "left" ? actor : l.side == "right" ? target : middle;
                y += l.anchor == "head" ? 184 : l.anchor == "body" ? 93 : 0;
                r.transform.position = feet + (forward*x + up*y)*unit;
                r.transform.rotation = basis * Quaternion.Euler(0,0,angle);
                r.color = new Color(1,1,1,Mathf.Clamp01(alpha));
                r.enabled = alpha > 0 && reveal > 0;
                if (!r.enabled || _options.Draw?.Invoke(l,r,local) == true) continue;
                var sprite = Resolve(l.asset, local * l.playbackRate);
                if (sprite == null) { r.enabled = false; continue; }
                var rect = sprite.rect;
                float scale = unit*size*sprite.pixelsPerUnit/Mathf.Max(rect.width,rect.height);
                r.transform.localScale = new Vector3(l.scaleX*(l.flipX?-1:1),l.scaleY*(l.flipY?-1:1),1)*scale;
                if (reveal < 1 && !sprite.packed)
                {
                    float original = rect.width;
                    rect.width = Mathf.Max(1, Mathf.Floor(original * reveal));
                    sprite = _cut[i] = Sprite.Create(sprite.texture,rect,new Vector2(.5f,.5f),sprite.pixelsPerUnit,0,SpriteMeshType.FullRect);
                    r.transform.position += r.transform.TransformVector(Vector3.right) * ((rect.width-original)*.5f/sprite.pixelsPerUnit);
                }
                r.sprite = sprite;
            }
        }

        public void Dispose()
        {
            if (_root != null) { _root.SetActive(false); Object.Destroy(_root); }
            foreach (var s in _cut) if (s != null) Object.Destroy(s);
            foreach (var s in _images.Values) if (s != null) { Object.Destroy(s.texture); Object.Destroy(s); }
            _images.Clear();
        }
    }
}
