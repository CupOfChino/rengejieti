using System;
using Game;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed class ExecutionReadyEffect : MonoBehaviour
    {
        private const int Columns = 6;
        private const int Rows = 8;
        private const int FrameCount = Columns * Rows;
        private const float FramesPerSecond = 16f;
        private const float PixelsPerBodyHeight = 128f;
        private sealed class Frames
        {
            internal Sprite[] Rear, Front, Weapon;
            internal bool Attempted;
        }

        private static readonly Frames Master = new(), Disciple = new();
        private Frames _frames;
        private bool _isLucio;

        private BattleFightContent _fight;
        private BattleRole _role;
        private SpriteRenderer _body, _rear, _front, _weapon;
        private GameObject _art;
        private float _nextCheck, _age;
        private int _frame = -1;

        internal static void Attach(BattleRole role)
        {
            var body = role.Model?.SpriteRender;
            if (body == null || body.GetComponent<ExecutionReadyEffect>() != null) return;
            var effect = body.gameObject.AddComponent<ExecutionReadyEffect>();
            effect._role = role;
            effect._body = body;
            effect._fight = BattleHelper.FightContent;
            effect._isLucio = LucioShows.IsFighter(role);
            effect._frames = effect._isLucio ? Disciple : Master;
        }

        private void LoadFrames()
        {
            if (_frames.Attempted) return;
            _frames.Attempted = true;
            try
            {
                if (_isLucio)
                {
                    _frames.Rear = Slice("ready_lucio_rear", 192, 80, 96, 57);
                    _frames.Front = Slice("ready_lucio_front", 192, 80, 96, 57);
                }
                else
                {
                    _frames.Rear = Slice("ready_rear", 320, 176, 160, 106);
                    _frames.Front = Slice("ready_front", 224, 88, 112, 73);
                    _frames.Weapon = Slice("ready_weapon", 156, 166, 78, 83);
                }
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"师徒就绪图集加载失败：{error.Message}");
            }
        }

        // 源图从顶行起算，Unity 的 Rect 和 pivot 从底边起算。两个不同裁幅共用同一个脚点。
        private static Sprite[] Slice(string key, int width, int height, int footX, int footY)
        {
            Texture2D texture = StrikeArt.LoadSprite(key).texture;
            if (texture.width != width * Columns || texture.height != height * Rows)
                throw new InvalidOperationException($"就绪图集尺寸不符 {key}");
            var frames = new Sprite[FrameCount];
            var pivot = new Vector2((float)footX / width, 1f - (float)footY / height);
            try
            {
                for (int i = 0; i < frames.Length; i++)
                {
                    var rect = new Rect(i % Columns * width, (Rows - 1 - i / Columns) * height, width, height);
                    frames[i] = Sprite.Create(texture, rect, pivot, PixelsPerBodyHeight, 0, SpriteMeshType.FullRect);
                }
                return frames;
            }
            catch
            {
                DestroyFrames(frames);
                throw;
            }
        }

        private static void DestroyFrames(Sprite[] frames)
        {
            if (frames == null) return;
            foreach (var frame in frames) if (frame != null) Destroy(frame);
        }

        internal static void ReleaseFrames()
        {
            foreach (var set in new[] { Master, Disciple })
            {
                DestroyFrames(set.Rear);
                DestroyFrames(set.Front);
                DestroyFrames(set.Weapon);
                set.Rear = set.Front = set.Weapon = null;
                set.Attempted = false;
            }
        }

        private void Build()
        {
            _art = new GameObject(_isLucio ? "解鹿就绪" : "处置就绪");
            _art.transform.SetParent(transform, false);
            _rear = AddLayer(_art.transform, "身后气旋");
            _front = AddLayer(_art.transform, "身前气旋");
            if (_frames.Weapon != null)
            {
                _weapon = AddLayer(_body.transform, "双刃走光");
                _weapon.enabled = false;
            }
        }

        private SpriteRenderer AddLayer(Transform parent, string name)
        {
            var node = new GameObject(name) { layer = _body.gameObject.layer };
            node.transform.SetParent(parent, false);
            return node.AddComponent<SpriteRenderer>();
        }

        private void LateUpdate()
        {
            if (_body == null || !ReferenceEquals(BattleHelper.FightContent, _fight) ||
                !StrikeSequence.CanContinueBattle(_fight) || _fight.IsFightOver || !StrikeSequence.CanHit(_role))
            {
                if (_art != null) _art.SetActive(false);
                if (_weapon != null) _weapon.enabled = false;
                Destroy(this);
                return;
            }
            if (_isLucio || Time.unscaledTime >= _nextCheck)
            {
                _nextCheck = Time.unscaledTime + .09f;
                bool ready = _isLucio ? LucioShows.ShowingReadyPose(_role) : PartnerAttackHand.ExecutionReady(_role);
                if (ready && _art == null)
                {
                    LoadFrames();
                    if (_frames.Front != null && _frames.Rear != null) Build();
                }
                if (_art != null && ready != _art.activeSelf)
                {
                    _art.SetActive(ready);
                    if (!ready && _weapon != null) _weapon.enabled = false;
                    _age = 0f;
                    _frame = -1;
                }
            }
            if (_art == null || !_art.activeSelf || _frames.Rear == null || _frames.Front == null) return;

            var bounds = _body.bounds;
            float height = Mathf.Clamp(bounds.size.y, .4f, 2.45f);
            var root = _art.transform;
            var camera = BattleHelper.BattleCam;
            if (camera != null) root.rotation = camera.transform.rotation;
            root.position = bounds.center - Vector3.up * (bounds.extents.y * .95f);
            var scale = transform.lossyScale;
            root.localScale = new Vector3(height / Mathf.Max(.001f, Mathf.Abs(scale.x)),
                height / Mathf.Max(.001f, Mathf.Abs(scale.y)), height / Mathf.Max(.001f, Mathf.Abs(scale.z)));

            _rear.enabled = _front.enabled = _body.enabled;
            _rear.sortingLayerID = _front.sortingLayerID = _body.sortingLayerID;
            _rear.sortingOrder = _body.sortingOrder - 1;
            _front.sortingOrder = _body.sortingOrder + 2;
            int frame = Mathf.FloorToInt(_age * FramesPerSecond) % FrameCount;
            if (frame != _frame)
            {
                _frame = frame;
                _rear.sprite = _frames.Rear[frame];
                _front.sprite = _frames.Front[frame];
                if (_weapon != null) _weapon.sprite = _frames.Weapon[frame];
            }
            float fade = Mathf.Clamp01(_age * 7f);
            _rear.color = _front.color = new Color(1f, 1f, 1f, fade);
            if (_weapon != null) PlaceWeaponLight(fade);
            _age += Time.deltaTime;
        }

        private void PlaceWeaponLight(float fade)
        {
            Sprite pose = _body.sprite;
            _weapon.enabled = _body.enabled && pose != null && ValennaPoses.IsIdleFrame(pose.name);
            if (!_weapon.enabled) return;

            // 裁幅来自原待机图左上角 (-12, 286)，宽 156、高 166。随角色的脚点、翻面和缩放走。
            var center = new Vector2(66f, pose.rect.height - 369f);
            var offset = (center - pose.pivot) / pose.pixelsPerUnit;
            _weapon.flipX = _body.flipX;
            _weapon.flipY = _body.flipY;
            _weapon.transform.localPosition = new Vector3(_body.flipX ? -offset.x : offset.x,
                _body.flipY ? -offset.y : offset.y, 0f);
            _weapon.transform.localScale = Vector3.one * (PixelsPerBodyHeight / pose.pixelsPerUnit);
            _weapon.sortingLayerID = _body.sortingLayerID;
            _weapon.sortingOrder = _body.sortingOrder + 1;
            _weapon.color = new Color(1f, 1f, 1f, fade * _body.color.a);
        }

        private void OnDestroy()
        {
            if (_art != null) Destroy(_art);
            if (_weapon != null) Destroy(_weapon.gameObject);
        }
    }
}
