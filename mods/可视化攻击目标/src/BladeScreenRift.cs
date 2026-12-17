using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace AttackTargetVisualizer
{
    /// <summary>沿葬花刀口对两侧进行反向采样，在亮刃消退前让画面合拢。</summary>
    internal sealed class BladeScreenRift : RawImage
    {
        private const int Segments = 14;
        private static readonly float[] Distance = { 0.022f, 0.09f, 0.26f };
        private static readonly float[] Weight = { 0f, 1f, 0f };
        private readonly List<Arm> _arms = new List<Arm>(4);
        private Canvas _overlay;
        private RenderTexture _frame;
        private bool _capturing;
        private bool _ready;

        internal static BladeScreenRift Create()
        {
            var root = new GameObject("ZangHuaScreenRift", typeof(RectTransform), typeof(Canvas));
            Canvas overlay = root.GetComponent<Canvas>();
            overlay.renderMode = RenderMode.ScreenSpaceOverlay;
            overlay.enabled = false;
            var image = new GameObject("CutSeams", typeof(RectTransform)).AddComponent<BladeScreenRift>();
            image.transform.SetParent(root.transform, false);
            image.rectTransform.anchorMin = Vector2.zero;
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = Vector2.zero;
            image.rectTransform.offsetMax = Vector2.zero;
            image.raycastTarget = false;
            image._overlay = overlay;
            return image;
        }

        internal void Capture()
        {
            if (_capturing) return;
            _capturing = true;
            // 新的切口复用一份战斗画面，取样时先隐藏上一道折射。
            _overlay.enabled = false;
            StartCoroutine(CaptureFrame());
        }

        private IEnumerator CaptureFrame()
        {
            yield return new WaitForEndOfFrame();
            try
            {
                int width = Screen.width;
                int height = Screen.height;
                if (_frame == null || _frame.width != width || _frame.height != height)
                {
                    ReleaseFrame();
                    _frame = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                    {
                        name = "ZangHuaRiftFrame",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp
                    };
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(_frame);
                texture = _frame;
                _ready = _frame.IsCreated();
            }
            catch (System.Exception error)
            {
                _ready = false;
                AttackTargetPlugin.LogError("葬花裂口折射取样失败：" + error.Message);
            }
            finally
            {
                _capturing = false;
            }
        }

        internal void BeginFrame() => _arms.Clear();

        internal void AddArm(Camera camera, Transform origin, float angle, float offset, float length,
            float bodyHeight, float strength)
        {
            if (camera == null || length <= 0f || strength <= 0f) return;
            Vector3 axis = origin.rotation * (Quaternion.Euler(0f, 0f, angle) * Vector3.right);
            Vector3 start = camera.WorldToScreenPoint(origin.position + axis * (offset - length * 0.5f));
            Vector3 end = camera.WorldToScreenPoint(origin.position + axis * (offset + length * 0.5f));
            Vector3 up = camera.WorldToScreenPoint(origin.position + camera.transform.up * bodyHeight);
            Vector3 center = camera.WorldToScreenPoint(origin.position);
            if (start.z <= 0f || end.z <= 0f) return;
            _arms.Add(new Arm(start, end, Mathf.Abs(up.y - center.y), strength));
        }

        internal void EndFrame()
        {
            _overlay.enabled = !_capturing && _ready && _arms.Count != 0
                && _frame.width == Screen.width && _frame.height == Screen.height;
            if (_overlay.enabled) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            foreach (Arm arm in _arms)
            {
                Vector2 direction = (arm.End - arm.Start).normalized;
                Vector2 normal = new Vector2(-direction.y, direction.x);
                AddBank(vertices, arm, normal, direction);
                AddBank(vertices, arm, -normal, -direction);
            }
        }

        private void AddBank(VertexHelper vertices, Arm arm, Vector2 normal, Vector2 tangent)
        {
            int first = vertices.currentVertCount;
            var screen = new Vector2(Screen.width, Screen.height);
            int rows = Distance.Length;
            for (int i = 0; i <= Segments; i++)
            {
                float u = i / (float)Segments;
                float taper = Mathf.Sin(Mathf.PI * u);
                Vector2 point = Vector2.Lerp(arm.Start, arm.End, u);
                for (int j = 0; j < rows; j++)
                {
                    float influence = Weight[j] * Mathf.Max(0f, taper) * arm.Strength;
                    Vector2 position = point + normal * (Distance[j] * arm.Height * (0.22f + 0.78f * taper));
                    Vector2 sample = position + (normal - tangent * 0.52f) * (influence * arm.Height * 0.24f);
                    var opacity = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(influence * 230f));
                    vertices.AddVert(position - screen * 0.5f, opacity, sample / screen);
                }
                if (i == 0) continue;
                int last = first + (i - 1) * rows;
                for (int j = 0; j < rows - 1; j++)
                {
                    int a = last + j;
                    vertices.AddTriangle(a, a + rows, a + 1);
                    vertices.AddTriangle(a + 1, a + rows, a + rows + 1);
                }
            }
        }

        internal void Dispose()
        {
            if (_overlay != null)
            {
                _overlay.enabled = false;
                Destroy(_overlay.gameObject);
            }
        }

        protected override void OnDestroy()
        {
            ReleaseFrame();
            base.OnDestroy();
        }

        private void ReleaseFrame()
        {
            texture = null;
            if (_frame != null) Destroy(_frame);
            _frame = null;
        }

        private readonly struct Arm
        {
            internal readonly Vector2 Start, End;
            internal readonly float Height, Strength;

            internal Arm(Vector2 start, Vector2 end, float height, float strength)
            {
                Start = start;
                End = end;
                Height = height;
                Strength = strength;
            }
        }
    }
}
