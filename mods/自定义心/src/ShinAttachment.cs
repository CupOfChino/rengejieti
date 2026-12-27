using System;
using UnityEngine;

namespace XinEditor
{
    // 单机和联机共用。原对象仍由游戏按状态增删，挂点补偿只作用于新建的子节点。
    internal sealed class ShinAttachment : IDisposable
    {
        private readonly Transform _fx;
        private GameObject _anchor;
        private ShinPlayer _player;
        private bool _failed;

        internal ShinAttachment(Transform fx) { _fx = fx; }

        internal void Tick(RoleModel model, float delta)
        {
            if (_failed || !ShinPlayer.Available) return;
            try
            {
                if (_fx == null || model == null || model.SpriteRender == null || model.Trans_Base == null ||
                    _fx.parent == null || !_fx.gameObject.activeInHierarchy)
                {
                    Dispose();
                    return;
                }
                if (_player == null)
                {
                    _anchor = new GameObject("Shin.Foot");
                    _anchor.transform.SetParent(_fx, false);
                    _player = ShinPlayer.TryOpen(_anchor.transform);
                    if (_player == null) { _failed = true; Dispose(); return; }
                }
                else _player.Advance(delta);
                // fx 自身的位置就是用户偏移。脚点与原挂点的差不受外观缩放或朝向影响。
                _anchor.transform.localPosition = _fx.InverseTransformVector(model.Trans_Base.position - _fx.parent.position);
                _player.Sort(model.SpriteRender);
            }
            catch (Exception error)
            {
                _failed = true;
                Dispose();
                Debug.LogWarning("[Shin] 停止心光播放，保留状态效果。" + error.Message);
            }
        }

        public void Dispose()
        {
            _player?.Dispose();
            _player = null;
            if (_anchor != null) { _anchor.SetActive(false); UnityEngine.Object.Destroy(_anchor); }
            _anchor = null;
        }
    }
}
