using System;
using System.Collections.Generic;
using Game;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ValennaBattle
{
    internal sealed class StrikeSorting : IDisposable
    {
        // 最靠后的攻击残影比人物低一层，两者都需要在目标前面。
        private const int TargetClearance = 2;

        private readonly SpriteRenderer _body;
        private readonly RoleModel _target;
        private readonly SortingGroup _bodyGroup;
        private readonly bool _createdGroup;
        private readonly (int Layer, int Order, bool AtRoot, bool Enabled) _originalGroup;
        private readonly List<Renderer> _targetRenderers = new List<Renderer>();
        private (int Layer, int Order) _native;
        private bool _applied;

        internal (int Layer, int Order) Current { get; private set; }

        internal StrikeSorting(SpriteRenderer body, RoleModel target)
        {
            _body = body;
            _target = target;
            _native = EffectiveOrder(body);
            if (FindGroup(body.transform) != null)
            {
                // 只抬起攻击者的画面，外层原生组可能同时包含其它角色。
                _bodyGroup = body.GetComponent<SortingGroup>();
                _createdGroup = _bodyGroup == null;
                if (_createdGroup) _bodyGroup = body.gameObject.AddComponent<SortingGroup>();
                _originalGroup = (_bodyGroup.sortingLayerID, _bodyGroup.sortingOrder,
                    _bodyGroup.sortAtRoot, _bodyGroup.enabled);
                _bodyGroup.sortAtRoot = true;
                _bodyGroup.enabled = true;
            }
        }

        internal void Refresh()
        {
            if (_body == null || _target == null || _target.SpriteRender == null) return;
            if (_bodyGroup == null)
            {
                // 原版可以在动作中改排序，记下它最近一次写入的值供收招恢复。
                if (!_applied || _body.sortingLayerID != Current.Layer) _native.Layer = _body.sortingLayerID;
                if (!_applied || _body.sortingOrder != Current.Order) _native.Order = _body.sortingOrder;
            }
            var desired = _native;
            int rank = SortingLayer.GetLayerValueFromID(desired.Layer);
            CollectTargetModelRenderers();
            foreach (Renderer renderer in _targetRenderers)
            {
                if (renderer == null || !renderer.enabled || renderer.forceRenderingOff) continue;
                var target = EffectiveOrder(renderer);
                int targetRank = SortingLayer.GetLayerValueFromID(target.Layer);
                int requiredOrder = target.Order + TargetClearance;
                if (targetRank < rank || (targetRank == rank && requiredOrder <= desired.Order)) continue;
                desired = (target.Layer, requiredOrder);
                rank = targetRank;
            }

            if (desired.Order > short.MaxValue)
            {
                foreach (SortingLayer layer in SortingLayer.layers)
                {
                    if (layer.value <= rank) continue;
                    desired = (layer.id, TargetClearance);
                    break;
                }
            }
            Current = (desired.Layer, Mathf.Min(desired.Order, short.MaxValue));
            _applied = true;
            if (_bodyGroup != null)
            {
                if (_bodyGroup.sortingLayerID != Current.Layer) _bodyGroup.sortingLayerID = Current.Layer;
                if (_bodyGroup.sortingOrder != Current.Order) _bodyGroup.sortingOrder = Current.Order;
            }
            else
            {
                if (_body.sortingLayerID != Current.Layer) _body.sortingLayerID = Current.Layer;
                if (_body.sortingOrder != Current.Order) _body.sortingOrder = Current.Order;
            }
        }

        private void CollectTargetModelRenderers()
        {
            // 原版在模型根部另挂受击和恢复等特效。它们可能在 Front，不能把人物一起带出角色照明层。
            Transform scale = _target.Scale;
            Transform model = scale != null && scale != _target.transform ? scale : _target.SpriteRender.transform;
            model.GetComponentsInChildren(false, _targetRenderers);
            if (!_targetRenderers.Contains(_target.SpriteRender)) _targetRenderers.Add(_target.SpriteRender);
        }

        private static (int Layer, int Order) EffectiveOrder(Renderer renderer)
        {
            SortingGroup group = FindGroup(renderer.transform);
            return group == null ? (renderer.sortingLayerID, renderer.sortingOrder) :
                (group.sortingLayerID, group.sortingOrder);
        }

        private static SortingGroup FindGroup(Transform start, bool respectSortAtRoot = true)
        {
            SortingGroup outermost = null;
            for (Transform node = start; node != null; node = node.parent)
            {
                if (!node.TryGetComponent(out SortingGroup group) || !group.enabled) continue;
                outermost = group;
                if (respectSortAtRoot && group.sortAtRoot) break;
            }
            return outermost;
        }

        internal static Transform OutsideGroups(Transform scene)
        {
            var group = FindGroup(scene, respectSortAtRoot: false);
            return group == null ? scene : group.transform.parent;
        }

        public void Dispose()
        {
            if (_bodyGroup != null)
            {
                if (_createdGroup)
                {
                    _bodyGroup.enabled = false;
                    Object.Destroy(_bodyGroup);
                    return;
                }
                _bodyGroup.sortingLayerID = _originalGroup.Layer;
                _bodyGroup.sortingOrder = _originalGroup.Order;
                _bodyGroup.sortAtRoot = _originalGroup.AtRoot;
                _bodyGroup.enabled = _originalGroup.Enabled;
                return;
            }
            if (!_applied || _body == null) return;
            if (_body.sortingLayerID == Current.Layer) _body.sortingLayerID = _native.Layer;
            if (_body.sortingOrder == Current.Order) _body.sortingOrder = _native.Order;
        }
    }
}
