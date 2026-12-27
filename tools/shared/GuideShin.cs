using System;
using System.IO;
using ProjectX.Modding;
using UnityEngine;
using XinEditor;

namespace BusCombat
{
    // 每个战斗角色独占时钟。脚点跟随原始模型，遮挡跟随当前实际绘制角色的渲染器。
    internal sealed class GuideShin : IDisposable
    {
        private GameObject _anchor;
        private ShinPlayer _player;
        private bool _failed;

        private static string EditorLocation()
        {
            foreach (var mod in RuntimeModLoader.LoadedMods)
            {
                if (!string.Equals(mod.Id, "cupofchino.XinEditor", StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrWhiteSpace(mod.SourcePath)) continue;
                string source = Path.GetFullPath(mod.SourcePath);
                string root = Directory.Exists(source) ? source : Path.GetDirectoryName(source);
                if (!File.Exists(Path.Combine(root, "ShinNative.bytes"))) root = Path.Combine(root, "Bus");
                return Path.Combine(root, "XinEditor.dll.bytes");
            }
            return null;
        }

        internal void Tick(RoleModel model, SpriteRenderer visible, string localAssembly = null)
        {
            if (_failed) return;
            try
            {
                var body = model != null ? model.SpriteRender : null;
                if (body == null || visible == null || !body.gameObject.activeInHierarchy)
                {
                    Dispose();
                    return;
                }
                if (_anchor == null || _anchor.transform.parent != body.transform)
                {
                    Dispose();
                    // 拇指大厅沿用已加载的自定义心，独立版随自己的运行件携带同源数据。
                    if (!ShinPlayer.Available) ShinPlayer.Locate(localAssembly ?? EditorLocation());
                    if (!ShinPlayer.Available) throw new FileNotFoundException("缺少向导心光 ShinNative.bytes");
                    _anchor = new GameObject("Guide.Shin");
                    _anchor.transform.SetParent(body.transform, false);
                    _anchor.transform.localScale = new Vector3(.35f, .35f, 1f);
                    _player = ShinPlayer.TryOpen(_anchor.transform);
                    if (_player == null) { _failed = true; Dispose(); return; }
                }
                else
                {
                    _anchor.SetActive(true);
                    _player.Advance(Time.deltaTime);
                }
                _anchor.transform.localPosition = model.Trans_Base != null
                    ? body.transform.InverseTransformPoint(model.Trans_Base.position) : Vector3.zero;
                _player.Sort(visible);
            }
            catch (Exception error)
            {
                _failed = true;
                Dispose();
                Debug.LogWarning("[Shin] 向导心光已停用，保留战斗效果。" + error.Message);
            }
        }

        internal void Hide()
        {
            if (_anchor != null) _anchor.SetActive(false);
        }

        public void Dispose()
        {
            _player?.Dispose();
            _player = null;
            Hide();
            if (_anchor != null) UnityEngine.Object.Destroy(_anchor);
            _anchor = null;
        }
    }
}
