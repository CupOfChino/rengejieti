using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace XinEditor
{
    // 单机与联机从自定义心条目读取同一份双层资源，底光和微粒共用时钟。
    internal sealed class ShinPlayer : IDisposable
    {
        private static string _path;
        internal static bool Available => _path != null;
        private static ushort[] _linear;
        private ShinSequence _clip;
        private double _elapsed;
        private readonly Layer _rear = new Layer(), _front = new Layer();

        internal static void Locate(string location)
        {
            _path = null;
            if (string.IsNullOrEmpty(location) || !Path.IsPathRooted(location)) return;
            string file = Path.Combine(Path.GetDirectoryName(location), "ShinNative.bytes");
            if (File.Exists(file)) _path = file;
            else Debug.LogWarning("[Shin] 未找到 ShinNative.bytes，请更新自定义心。");
        }

        internal static ShinPlayer TryOpen(Transform parent, Image body = null)
        {
            if (!Available) return null;
            var player = new ShinPlayer();
            try
            {
                if (!SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf))
                    throw new NotSupportedException("缺少半浮点纹理支持");
                Shader shader = null;
                if (body == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    if (shader == null || !shader.isSupported) shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader == null || !shader.isSupported) throw new NotSupportedException("缺少粒子材质");
                }
                player._clip = new ShinSequence(_path);
                player._rear.Create(parent, body, shader, true);
                player._front.Create(parent, body, shader, false);
                player.Advance(0);
                return player;
            }
            catch (Exception error)
            {
                player.Dispose();
                Debug.LogWarning("[Shin] 原版心光不可用，保留状态效果。" + error.Message);
                return null;
            }
        }

        internal void Advance(float delta)
        {
            _elapsed += delta;
            if (!_clip.Read(ShinSequence.FrameAt(_elapsed), true)) return;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            _rear.Upload(_clip.Rear, linear);
            _front.Upload(_clip.Front, linear);
        }

        internal void Sort(SpriteRenderer body)
        {
            _rear.Sort(body, -1);
            _front.Sort(body, 2);
        }

#if !BUS_COOP && !BUS_GUIDE_SHIN
        internal void Place(Vector2 foot, HeartVisualSettings v, float pixelsPerUnit)
        {
            Vector2 origin = (foot + new Vector2(v.X, v.Y)) * pixelsPerUnit;
            Vector2 scale = new Vector2(v.ScaleX, v.ScaleY) * (pixelsPerUnit / ShinSequence.Ppu);
            _rear.Place(origin, scale);
            _front.Place(origin, scale);
        }
#endif

        public void Dispose()
        {
            _clip?.Dispose();
            _clip = null;
            _rear.Dispose();
            _front.Dispose();
        }

        private sealed class Layer : IDisposable
        {
            private GameObject _node;
            private Texture2D _texture;
            private Material _material;
            private Mesh _mesh;
            private MeshRenderer _world;
            private RawImage _ui;
            private Vector2 _offset;

            internal void Create(Transform parent, Image body, Shader shader, bool rear)
            {
                int w = rear ? ShinSequence.RearWidth : ShinSequence.FrontWidth;
                int h = rear ? ShinSequence.RearHeight : ShinSequence.FrontHeight;
                _offset = rear ? new Vector2(ShinSequence.RearX, ShinSequence.RearY)
                    : new Vector2(ShinSequence.FrontX, ShinSequence.FrontY);
                _texture = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true)
                    { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                string name = rear ? "Shin.Back" : "Shin.Sparks";
                if (body != null)
                {
                    // CanvasRenderer 使用 UGUI 默认材质。战斗粒子材质只交给下方的 MeshRenderer。
                    _node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
                    _node.layer = parent.gameObject.layer;
                    _node.transform.SetParent(parent, false);
                    _node.transform.SetSiblingIndex(body.transform.GetSiblingIndex() + (rear ? 0 : 1));
                    _ui = _node.AddComponent<RawImage>();
                    _ui.rectTransform.anchorMin = _ui.rectTransform.anchorMax = _ui.rectTransform.pivot = new Vector2(.5f, .5f);
                    _ui.enabled = false;
                    _ui.raycastTarget = false;
                    _ui.texture = _texture;
                    return;
                }

                _material = new Material(shader) { renderQueue = (int)RenderQueue.Transparent };
                if (!_material.HasProperty("_SrcBlend") || !_material.HasProperty("_DstBlend") ||
                    !_material.HasProperty("_BaseMap")) throw new NotSupportedException("材质缺少混合参数");
                _material.SetTexture("_BaseMap", _texture);
                _material.SetColor("_BaseColor", Color.white);
                _material.SetOverrideTag("RenderType", "Transparent");
                _material.SetFloat("_Surface", 1);
                _material.SetFloat("_SrcBlend", (float)BlendMode.One);
                _material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                _material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                _material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                _material.SetFloat("_ZWrite", 0);
                _material.SetFloat("_Cull", (float)CullMode.Off);
                _material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                // 采集数据已经预乘。这里再乘一次 A 会抹掉金色光晕。
                _material.DisableKeyword("_ALPHAPREMULTIPLY_ON");

                _node = new GameObject(name);
                _node.transform.SetParent(parent, false);
                _node.transform.localPosition = new Vector3(_offset.x, _offset.y, 0) / ShinSequence.Ppu;
                float x = w / (2 * ShinSequence.Ppu), y = h / (2 * ShinSequence.Ppu);
                _mesh = new Mesh {
                    vertices = new[] { new Vector3(-x,-y), new Vector3(-x,y), new Vector3(x,y), new Vector3(x,-y) },
                    uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                    triangles = new[] { 0,1,2, 0,2,3 }
                };
                _node.AddComponent<MeshFilter>().sharedMesh = _mesh;
                _world = _node.AddComponent<MeshRenderer>();
                _world.sharedMaterial = _material;
                _world.shadowCastingMode = ShadowCastingMode.Off;
                _world.receiveShadows = false;
            }

            internal void Upload(byte[] data, bool linear)
            {
#if !BUS_COOP && !BUS_GUIDE_SHIN
                if (_ui != null)
                {
                    UploadPreview(data, linear);
                    return;
                }
#endif
                if (linear)
                {
                    // 采集使用 Gamma 读回。线性项目按黑底辐亮度转换，保留 HDR，A 不参与转换。
                    if (_linear == null)
                    {
                        _linear = new ushort[0x4c01]; // 0..16
                        for (ushort i = 0; i < _linear.Length; i++)
                            _linear[i] = Mathf.FloatToHalf(Mathf.GammaToLinearSpace(Mathf.HalfToFloat(i)));
                    }
                    for (int i = 0; i < data.Length; i += 8)
                        for (int k = i; k < i + 6; k += 2)
                        {
                            ushort half = _linear[data[k] | (data[k+1] << 8)];
                            data[k] = (byte)half;
                            data[k+1] = (byte)(half >> 8);
                        }
                }
                _texture.LoadRawTextureData(data);
                _texture.Apply(false, false);
            }

#if !BUS_COOP && !BUS_GUIDE_SHIN
            // UI/Default 自行乘透明度。先在当前色彩空间还原直通色，保留大于 1 的金色高光。
            // 采集为非负 RGBAHalf，峰值 15。查表和复用缓冲避免逐像素跨到 Unity 执行半浮点转换。
            private static float[] _gamma, _linearRgb;
            private ushort[] _raw;
            private Color[] _pixels;

            private static float[] PreviewTable(bool linear)
            {
                var table = new float[0x4c01]; // 0..16
                for (ushort i = 0; i < table.Length; i++)
                {
                    float value = Mathf.HalfToFloat(i);
                    table[i] = linear ? Mathf.GammaToLinearSpace(value) : value;
                }
                return table;
            }

            private void UploadPreview(byte[] data, bool linear)
            {
                if (_pixels == null)
                {
                    _raw = new ushort[data.Length / 2];
                    _pixels = new Color[data.Length / 8];
                }
                if (_gamma == null) _gamma = PreviewTable(false);
                if (linear && _linearRgb == null) _linearRgb = PreviewTable(true);
                var rgb = linear ? _linearRgb : _gamma;
                var raw = _raw;
                var pixels = _pixels;
                Buffer.BlockCopy(data, 0, raw, 0, data.Length);
                for (int p = 0, i = 0; p < pixels.Length; p++, i += 4)
                {
                    float a = _gamma[raw[i+3]];
                    if (a == 0f)
                    {
                        pixels[p] = default;
                        continue;
                    }
                    float inverse = 1f / a;
                    pixels[p].r = rgb[raw[i]] * inverse;
                    pixels[p].g = rgb[raw[i+1]] * inverse;
                    pixels[p].b = rgb[raw[i+2]] * inverse;
                    pixels[p].a = a;
                }
                _texture.SetPixels(pixels);
                _texture.Apply(false, false);
            }
#endif

            internal void Sort(SpriteRenderer body, int relative)
            {
                _node.layer = body.gameObject.layer;
                _world.sortingLayerID = body.sortingLayerID;
                _world.sortingOrder = Mathf.Clamp(body.sortingOrder + relative, -32768, 32767);
                _world.enabled = body.enabled && body.gameObject.activeInHierarchy && !body.forceRenderingOff;
            }

            internal void Place(Vector2 origin, Vector2 scale)
            {
                // 裁切几何和 UV 同步，缩放或移出视口时不拉伸剩余部分。
                var rect = _ui.rectTransform;
                Rect view = ((RectTransform)rect.parent).rect;
                Vector2 size = Vector2.Scale(new Vector2(_texture.width, _texture.height), scale);
                Vector2 min = view.center + origin + Vector2.Scale(_offset, scale) - size * .5f;
                Vector2 lo = Vector2.Max(view.min, min), hi = Vector2.Min(view.max, min + size);
                _ui.enabled = hi.x > lo.x && hi.y > lo.y;
                if (!_ui.enabled) return;
                rect.anchoredPosition = (lo + hi) * .5f - view.center;
                rect.sizeDelta = hi - lo;
                _ui.uvRect = new Rect((lo.x-min.x)/size.x, (lo.y-min.y)/size.y,
                    (hi.x-lo.x)/size.x, (hi.y-lo.y)/size.y);
            }

            public void Dispose()
            {
                if (_node != null) { _node.SetActive(false); Object.Destroy(_node); }
                if (_mesh != null) Object.Destroy(_mesh);
                if (_material != null) Object.Destroy(_material);
                if (_texture != null) Object.Destroy(_texture);
            }
        }
    }
}
