using System;
using System.Collections.Generic;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace TableCompanions
{
    internal static class CompanionSpellVfx
    {
        private const int Fireball = 884121, Dispel = 884122, Fog = 884134, HolyLight = 884126, Soothe = 884128;
        private static readonly Color Gold = new Color(1f, .77f, .40f);
        private static readonly Color Ivory = new Color(1f, .95f, .79f);
        private static readonly Color Blue = new Color(.42f, .77f, 1f);
        private static readonly Color Rose = new Color(1f, .69f, .66f);
        private static readonly Color Mist = new Color(.67f, .80f, .94f);

        private static readonly Dictionary<SpellMark, Sprite> Marks = new Dictionary<SpellMark, Sprite>();
        private static readonly Dictionary<BuffData, Aura> Auras = new Dictionary<BuffData, Aura>();
        private static readonly List<BuffData> Expired = new List<BuffData>();
        private static readonly List<Cue> Cues = new List<Cue>();
        private static BattleFightContent fight;
        private static RawImage flash;
        private static RectTransform flashViewport;
        private static Vector2 flashOrigin;
        private static float flashAge;
        private static float flashAngle;
        private static int flashFrame;
        private static Aura fog;

        internal static void BeginCast(MagicSkillData spell, BattleRole caster, List<BattleRole> targets)
        {
            if (!BattleHelper.IsInBattle || spell?.Config == null || spell.TotalRound + 1 < spell.Config.CostRound) return;
            int id = CardRules.PartnerId(caster);
            if (id == CardRules.Coco && spell.Id == HolyLight)
                StartCue(caster, CueKind.Staff, Ivory, Direction(caster, targets));
            if (id == CardRules.Dorothy && spell.Id == Fireball)
                StartCue(caster, CueKind.Ember, new Color(1f, .43f, .19f), Direction(caster, targets));
        }

        internal static void Release(BattleActiveBehaviorData action)
        {
            if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak) return;
            var caster = action.Self;
            int id = CardRules.PartnerId(caster);
            int spell = action.MagicData?.Id ?? 0;
            var targets = action.CurDiceCheckTargets;
            if (id == CardRules.Coco && spell == HolyLight)
            {
                var camera = BattleHelper.BattleCam;
                if (Frame.TryGet(caster, camera, out var frame))
                {
                    var delta = TargetOffset(caster, targets, camera, frame);
                    int direction = Mathf.Abs(delta.x) > 1f ? (delta.x > 0 ? 1 : -1) : (frame.Body.flipX ? -1 : 1);
                    var origin = StaffTip(caster, camera, frame, direction);
                    var target = frame.Foot + new Vector3(delta.x, delta.y, 0);
                    float slope = Mathf.Clamp(Mathf.Atan2(target.y - origin.y, Mathf.Max(1f, Mathf.Abs(target.x - origin.x))) *
                        Mathf.Rad2Deg, -16f, 16f);
                    float angle = direction > 0 ? slope : 180f - slope;
                    StartCue(caster, CueKind.Ray, Ivory, direction, angle, origin);
                    ShowFlash(camera, origin, angle);
                }
            }
            if (id == CardRules.Coco && spell == Dispel)
            {
                foreach (var ally in BattleHelper.FightContent.Allies)
                    if (ally != null && !ally.IsDeath) StartCue(ally, CueKind.Cleansing, Ivory, 1);
            }
            if (id == CardRules.Dorothy && spell == Soothe && targets != null)
            {
                foreach (var target in targets)
                    if (target != null && !target.IsDeath) StartCue(target, CueKind.Comfort, Rose, 1);
            }
        }

        private static int Direction(BattleRole caster, List<BattleRole> targets)
        {
            var camera = BattleHelper.BattleCam;
            if (!Frame.TryGet(caster, camera, out var origin)) return 1;
            var delta = TargetOffset(caster, targets, camera, origin);
            return Mathf.Abs(delta.x) > 1f ? (delta.x > 0 ? 1 : -1) : (origin.Body.flipX ? -1 : 1);
        }

        private static Vector2 TargetOffset(BattleRole caster, List<BattleRole> targets, Camera camera, Frame origin)
        {
            Vector2 offset = Vector2.zero;
            int count = 0;
            if (targets != null)
                foreach (var target in targets)
                    if (target != caster && target != null && target.IsAlly != caster.IsAlly &&
                        Frame.TryGet(target, camera, out var frame))
                    {
                        offset += (Vector2)(frame.Foot - origin.Foot) + Vector2.up * (.76f * frame.Height);
                        count++;
                    }
            return count > 0 ? offset / count :
                new Vector2((origin.Body.flipX ? -1 : 1) * origin.Height * 3.4f, origin.Height * .88f);
        }

        private static Vector3 StaffTip(BattleRole role, Camera camera, Frame frame, int direction)
        {
            var visual = frame.Body.sprite;
            if (role.Model.SpriteAnim?.CurrentPlayAnimKey == "cast" && visual != null &&
                visual.rect.width == 64 && visual.rect.height == 80)
            {
                Vector2 gem = new Vector2(54.5f, 50.5f) - visual.pivot;
                if (frame.Body.flipX) gem.x = -gem.x;
                if (frame.Body.flipY) gem.y = -gem.y;
                return camera.WorldToScreenPoint(frame.Body.transform.TransformPoint(gem / visual.pixelsPerUnit));
            }
            return frame.Foot + new Vector3(direction * frame.Height * .61f, frame.Height * .90f, 0);
        }

        private static void StartCue(BattleRole role, CueKind kind, Color color, int direction, float angle = 0f,
            Vector3 origin = default)
        {
            MatchFight();
            if (fight == null || !Frame.TryGet(role, BattleHelper.BattleCam, out var frame)) return;
            if (kind == CueKind.Ray)
                for (int i = Cues.Count - 1; i >= 0; i--)
                    if (Cues[i].Role == role && Cues[i].Kind == CueKind.Staff) RemoveCue(i);
            Cues.Add(new Cue(role, kind, frame, color, direction, angle, origin));
        }

        private static void ShowFlash(Camera camera, Vector3 origin, float angle)
        {
            if (fight == null) return;
            if (flash == null)
            {
                var canvas = new GameObject("TableCompanions Holy Light", typeof(Canvas)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -200;
                flashViewport = new GameObject("Battle viewport", typeof(RectTransform), typeof(RectMask2D))
                    .GetComponent<RectTransform>();
                flashViewport.SetParent(canvas.transform, false);
                flash = new GameObject("Staff-tip fan", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                flash.transform.SetParent(flashViewport, false);
                flash.raycastTarget = false;
                flash.texture = Mark(SpellMark.Flash).texture;
            }
            var view = camera.pixelRect;
            flashOrigin = new Vector2((origin.x - view.xMin) / view.width, (origin.y - view.yMin) / view.height);
            flashAngle = angle;
            flashAge = 0f;
            flashFrame = Time.frameCount;
            flash.gameObject.SetActive(true);
            RenderFlash();
        }

        private static void RenderFlash()
        {
            var camera = BattleHelper.BattleCam;
            if (flash == null || camera == null) return;
            Rect view = camera.rect;
            flashViewport.anchorMin = view.min;
            flashViewport.anchorMax = view.max;
            flashViewport.offsetMin = flashViewport.offsetMax = Vector2.zero;
            var rect = flash.rectTransform;
            rect.anchorMin = rect.anchorMax = flashOrigin;
            rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.localRotation = Quaternion.Euler(0, 0, flashAngle);
            float extent = camera.pixelWidth * (Mathf.Cos(flashAngle * Mathf.Deg2Rad) > 0 ? 1f - flashOrigin.x : flashOrigin.x);
            float reach = Mathf.Clamp(extent + camera.pixelWidth * .1f, camera.pixelWidth * .46f, camera.pixelWidth * 1.06f);
            reach *= Mathf.Lerp(.66f, 1f, Mathf.Clamp01(flashAge / .073f));
            rect.sizeDelta = new Vector2(reach, reach * 2f);
            float opacity = .84f * Mathf.Pow(1f - Mathf.Clamp01((flashAge - .035f) / .195f), 2f);
            flash.color = new Color(1f, .99f, .96f, opacity);
        }

        internal static void Tick()
        {
            MatchFight();
            if (fight == null) return;
            var camera = BattleHelper.BattleCam;
            // A newly visible flash must survive at least one rendered frame.
            float step = Mathf.Min(Time.deltaTime, .08f);
            if (flash != null && flash.gameObject.activeSelf)
            {
                if (Time.frameCount != flashFrame) flashAge += Mathf.Min(Time.unscaledDeltaTime, .08f);
                RenderFlash();
                if (flashAge >= .23f) flash.gameObject.SetActive(false);
            }
            if (camera == null) return;
            for (int i = Cues.Count - 1; i >= 0; i--)
                if (!Cues[i].Tick(camera, step)) RemoveCue(i);

            foreach (var aura in Auras.Values) aura.Seen = false;
            if (fog != null) fog.Seen = false;
            foreach (var role in fight.Allies) Observe(role, camera);
            foreach (var role in fight.CurWaveEnemies) Observe(role, camera);
            foreach (var pair in Auras)
                if (!pair.Value.Tick(camera, step, pair.Key)) Expired.Add(pair.Key);
            foreach (var key in Expired)
            {
                Auras[key].Close();
                Auras.Remove(key);
            }
            Expired.Clear();
            if (fog != null && !fog.Tick(camera, step, null))
            {
                fog.Close();
                fog = null;
            }
        }

        private static void MatchFight()
        {
            var active = BattleHelper.IsInBattle ? BattleHelper.FightContent : null;
            if (ReferenceEquals(active, fight)) return;
            Clear();
            fight = active;
        }

        internal static void Clear()
        {
            foreach (var aura in Auras.Values) aura.Close();
            Auras.Clear();
            Expired.Clear();
            fog?.Close();
            fog = null;
            for (int i = Cues.Count - 1; i >= 0; i--) RemoveCue(i);
            if (flashViewport != null) Object.Destroy(flashViewport.root.gameObject);
            flash = null;
            flashViewport = null;
            fight = null;
        }

        internal static void Dispose()
        {
            Clear();
            foreach (var sprite in Marks.Values)
            {
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
            Marks.Clear();
        }

        private static void Observe(BattleRole role, Camera camera)
        {
            if (role == null || role.IsDeath || !Frame.TryGet(role, camera, out var frame)) return;
            Watch(role.GetBuff(CardRules.Shield), role, AuraKind.Shield, frame);
            Watch(role.GetBuff(CardRules.Blessing), role, AuraKind.Blessing, frame);
            if (role.IsAlly && CardRules.PartnerId(role) == CardRules.Coco)
                Watch(role.GetBuff(CardRules.WallFocus), role, AuraKind.Wall, frame);
            if (role.GetBuff(Fog) != null)
            {
                if (fog == null) fog = new Aura(role, AuraKind.Fog, frame.Body);
                if (!fog.Seen) fog.Owner = role;
                fog.Seen = true;
            }
        }

        private static void Watch(BuffData buff, BattleRole role, AuraKind kind, Frame frame)
        {
            if (buff == null) return;
            if (!Auras.TryGetValue(buff, out var aura))
            {
                aura = new Aura(role, kind, frame.Body);
                Auras.Add(buff, aura);
            }
            aura.Seen = true;
        }

        private static void RemoveCue(int index)
        {
            Cues[index].Close();
            Cues.RemoveAt(index);
        }

        private static Sprite Mark(SpellMark type)
        {
            if (Marks.TryGetValue(type, out var sprite)) return sprite;
            int width = type == SpellMark.Vault || type == SpellMark.Flash ? 384 : 192;
            int height = type == SpellMark.Vault ? 224 : type == SpellMark.Flash ? 384 : 160;
            var colors = CompanionSpellArt.Draw(type, width, height);
            var pixels = new Color32[colors.Length];
            for (int i = 0; i < colors.Length; i++) pixels[i] = new Color32(255, 255, 255, (byte)(colors[i] >> 24));
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "TableCompanions " + type;
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(.5f, .5f),
                width, 0, SpriteMeshType.FullRect);
            Marks.Add(type, sprite);
            return sprite;
        }

        private struct Frame
        {
            internal SpriteRenderer Body;
            internal Vector3 Foot;
            internal float Height;

            internal static bool TryGet(BattleRole role, Camera camera, out Frame frame)
            {
                frame = default;
                RoleModel model = role?.Model;
                if (camera == null || model == null || model.SpriteRender == null || !model.gameObject.activeInHierarchy) return false;
                var body = model.SpriteRender;
                var bounds = body.bounds;
                Vector3 foot = model.Trans_Base != null ? model.Trans_Base.position : bounds.center - camera.transform.up * bounds.extents.y;
                Vector3 top = model.Trans_Head != null ? model.Trans_Head.position : bounds.center + camera.transform.up * bounds.extents.y;
                var start = camera.WorldToScreenPoint(foot);
                var end = camera.WorldToScreenPoint(top);
                if (end.y - start.y < 8f)
                {
                    var up = camera.transform.up;
                    float half = Vector3.Dot(bounds.extents, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
                    start = camera.WorldToScreenPoint(bounds.center - up * half);
                    end = camera.WorldToScreenPoint(bounds.center + up * half);
                }
                if (start.z <= camera.nearClipPlane || end.y - start.y < 8f) return false;
                frame = new Frame { Body = body, Foot = start, Height = end.y - start.y };
                return true;
            }
        }

        private sealed class Layers
        {
            private readonly GameObject root;
            private readonly SpriteRenderer[] layers;

            internal Layers(string name, SpriteRenderer body, int order, params SpellMark[] marks)
            {
                root = new GameObject(name);
                layers = new SpriteRenderer[marks.Length];
                for (int i = 0; i < marks.Length; i++)
                {
                    var part = new GameObject(marks[i].ToString());
                    part.layer = body.gameObject.layer;
                    part.transform.SetParent(root.transform, false);
                    var sprite = part.AddComponent<SpriteRenderer>();
                    sprite.sprite = Mark(marks[i]);
                    sprite.sortingLayerID = body.sortingLayerID;
                    sprite.sortingOrder = body.sortingOrder + order;
                    layers[i] = sprite;
                }
            }

            internal void Place(int index, Camera camera, Vector3 screen, float width, float height, Color tint,
                float opacity, float angle = 0f, bool flip = false)
            {
                var renderer = layers[index];
                var center = camera.ScreenToWorldPoint(screen);
                float unit = Vector3.Distance(center, camera.ScreenToWorldPoint(screen + Vector3.right));
                renderer.transform.SetPositionAndRotation(center, camera.transform.rotation * Quaternion.Euler(0, 0, angle));
                renderer.transform.localScale = new Vector3(width * unit / renderer.sprite.bounds.size.x,
                    height * unit / renderer.sprite.bounds.size.y, 1);
                renderer.flipX = flip;
                renderer.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(opacity));
            }

            internal void Sort(int index, SortKey key, int offset)
            {
                layers[index].sortingLayerID = key.Layer;
                layers[index].sortingOrder = Mathf.Clamp(key.Order + offset, short.MinValue, short.MaxValue);
            }

            internal void Close() => Object.Destroy(root);
        }

        private readonly struct SortKey
        {
            internal readonly int Layer, Order;
            private readonly int rank;

            internal SortKey(SpriteRenderer body)
            {
                Layer = body.sortingLayerID;
                Order = body.sortingOrder;
                // The outer group determines where an actor sits relative to separate scene renderers.
                var group = body.GetComponentInParent<SortingGroup>();
                while (group != null)
                {
                    Layer = group.sortingLayerID;
                    Order = group.sortingOrder;
                    group = group.transform.parent?.GetComponentInParent<SortingGroup>();
                }
                rank = SortingLayer.GetLayerValueFromID(Layer);
            }

            internal bool IsBefore(SortKey other) => rank < other.rank || (rank == other.rank && Order < other.Order);
        }

        private struct Formation
        {
            internal float Left, Right, Near, Far, Top;
            internal SortKey Back, Front;

            internal Formation(Frame frame)
            {
                Left = Right = frame.Foot.x;
                Near = Far = frame.Foot.y;
                Top = Near + frame.Height;
                Back = Front = new SortKey(frame.Body);
            }

            internal void Include(Frame frame)
            {
                Left = Mathf.Min(Left, frame.Foot.x);
                Right = Mathf.Max(Right, frame.Foot.x);
                Near = Mathf.Min(Near, frame.Foot.y);
                Far = Mathf.Max(Far, frame.Foot.y);
                Top = Mathf.Max(Top, frame.Foot.y + frame.Height);
                var key = new SortKey(frame.Body);
                if (key.IsBefore(Back)) Back = key;
                if (Front.IsBefore(key)) Front = key;
            }
        }

        private enum AuraKind { Shield, Wall, Blessing, Fog }

        private sealed class Aura
        {
            internal BattleRole Owner;
            internal bool Seen;
            private readonly AuraKind kind;
            private readonly Layers layers;
            private Frame last;
            private float width, height, depth;
            private Vector3 floor;
            private float age, visibility, brightness = 1f;

            internal Aura(BattleRole owner, AuraKind kind, SpriteRenderer body)
            {
                Owner = owner;
                this.kind = kind;
                switch (kind)
                {
                    case AuraKind.Wall:
                        layers = new Layers("Holy Wall", body, -1, SpellMark.Ring, SpellMark.Vault, SpellMark.Star, SpellMark.Star);
                        break;
                    case AuraKind.Shield:
                        layers = new Layers("Dorothy Blue Barrier", body, -1, SpellMark.Shield);
                        break;
                    case AuraKind.Fog:
                        layers = new Layers("Dorothy Ground Mist", body, -2, SpellMark.Mist, SpellMark.Mist, SpellMark.Mist);
                        break;
                    default:
                        layers = new Layers("Dorothy Blessing", body, -1, SpellMark.Ring, SpellMark.Star, SpellMark.Star, SpellMark.Star);
                        break;
                }
            }

            internal bool Tick(Camera camera, float step, BuffData buff)
            {
                if (Seen && Frame.TryGet(Owner, camera, out var frame))
                {
                    last = frame;
                    if (kind == AuraKind.Fog || kind == AuraKind.Wall) LayoutGroup(camera, frame);
                }
                else Seen = false;
                if (last.Body == null) return false;
                age += step;
                visibility = Mathf.MoveTowards(visibility, Seen ? 1f : 0f, step * (Seen ? 3.1f : 4.5f));
                if (!Seen && visibility == 0f) return false;
                float health = 1f;
                if (buff != null && (kind == AuraKind.Wall || kind == AuraKind.Shield) &&
                    CardRules.Shields.TryGetValue(buff, out var pool))
                    health = CompanionSpellArt.DurabilityLight(pool.Remaining,
                        kind == AuraKind.Wall ? CardRules.WallCapacity : CardRules.ShieldCapacity);
                brightness = Mathf.MoveTowards(brightness, health, step * 3.2f);
                float alpha = visibility * brightness;
                float h = last.Height;
                var foot = last.Foot;
                var rise = 1f - Mathf.Pow(1f - Mathf.Clamp01(age / .48f), 3f);
                switch (kind)
                {
                    case AuraKind.Wall:
                        layers.Place(0, camera, floor, width * Mathf.Lerp(.55f, 1f, rise),
                            depth * 1.55f + h * .48f, Gold, alpha * .72f);
                        layers.Place(1, camera, floor + Vector3.up * height * .48f * rise,
                            width, height * rise, Ivory, alpha * (.82f + .1f * (1f - rise)));
                        for (int i = 0; i < 2; i++)
                        {
                            float t = Mathf.Repeat(age * .29f + i * .49f, 1f);
                            float x = (i == 0 ? -.38f : .37f) + .04f * Mathf.Sin(t * Mathf.PI);
                            var at = floor + new Vector3(width * x, height * (.16f + t * .47f), 0);
                            layers.Place(2 + i, camera, at, h * .27f, h * .27f, Gold, alpha * Mathf.Sin(t * Mathf.PI));
                        }
                        break;
                    case AuraKind.Shield:
                        layers.Sort(0, new SortKey(last.Body), -1);
                        layers.Place(0, camera, foot + Vector3.up * h * .56f, h * 1.34f, h * 1.29f, Blue, alpha * .84f);
                        break;
                    case AuraKind.Fog:
                        for (int i = 0; i < 3; i++)
                        {
                            float phase = age * .6f + i * 2.1f;
                            float row = i == 0 ? .37f : i == 1 ? -.04f : -.43f;
                            float riseFromFloor = i == 0 ? .28f : i == 1 ? .15f : .11f;
                            var at = floor + new Vector3(Mathf.Sin(phase) * width * .08f, depth * row + h * riseFromFloor, 0);
                            layers.Place(i, camera, at, width * (1f - i * .065f), h * (i == 2 ? .42f : .64f), Mist,
                                visibility * (i == 0 ? .38f : i == 1 ? .30f : .29f), flip: i == 1);
                        }
                        break;
                    default:
                        layers.Place(0, camera, foot, h * 1.17f, h * .24f, Rose, visibility * .56f);
                        for (int i = 0; i < 3; i++)
                        {
                            float t = Mathf.Repeat(.42f * age + i / 3f, 1f);
                            var at = foot + new Vector3(h * (.44f + .07f * Mathf.Sin(t * 4f + i)) * (i == 1 ? -1 : 1),
                                h * (.23f + t * .65f), 0);
                            layers.Place(i + 1, camera, at, h * .16f, h * .16f, i == 1 ? Ivory : Rose,
                                visibility * Mathf.Sin(t * Mathf.PI) * .76f);
                        }
                        break;
                }
                return true;
            }

            private void LayoutGroup(Camera camera, Frame center)
            {
                var formation = new Formation(center);
                foreach (var role in fight.Allies) Include(role, camera, ref formation);
                if (kind == AuraKind.Fog)
                    foreach (var role in fight.CurWaveEnemies) Include(role, camera, ref formation);
                float h = center.Height;
                depth = formation.Far - formation.Near;
                floor = new Vector3((formation.Left + formation.Right) * .5f,
                    (formation.Near + formation.Far) * .5f, center.Foot.z);
                width = Mathf.Min(camera.pixelWidth * .96f,
                    Mathf.Max(h * 3.35f, (formation.Right - formation.Left) * 1.31f + h * 1.55f));
                height = Mathf.Max(h * 1.65f, formation.Top - floor.y + h * .60f);
                layers.Sort(0, formation.Back, -2);
                layers.Sort(1, formation.Back, -1);
                if (kind == AuraKind.Fog)
                    layers.Sort(2, formation.Front, 1);
                else
                {
                    layers.Sort(2, formation.Back, -1);
                    layers.Sort(3, formation.Back, -1);
                }
            }

            private void Include(BattleRole role, Camera camera, ref Formation formation)
            {
                if (role == null || role == Owner || role.IsDeath || (kind == AuraKind.Wall && role.GetBuff(CardRules.Wall) == null) ||
                    !Frame.TryGet(role, camera, out var f)) return;
                formation.Include(f);
            }

            internal void Close() => layers.Close();
        }

        private enum CueKind { Staff, Ray, Ember, Cleansing, Comfort }

        private sealed class Cue
        {
            internal readonly BattleRole Role;
            internal readonly CueKind Kind;
            private readonly Layers layers;
            private readonly Color color;
            private readonly int direction;
            private readonly float angle;
            private readonly Vector3 origin;
            private float age;

            internal Cue(BattleRole role, CueKind kind, Frame frame, Color color, int direction, float angle, Vector3 origin)
            {
                Role = role;
                Kind = kind;
                this.color = color;
                this.direction = direction;
                this.angle = angle;
                this.origin = origin;
                var main = kind == CueKind.Ray ? SpellMark.Flash : kind == CueKind.Cleansing ? SpellMark.Ring : SpellMark.Star;
                layers = new Layers("Companion cast " + kind, frame.Body, 2, main, SpellMark.Star, SpellMark.Star, SpellMark.Star);
            }

            internal bool Tick(Camera camera, float step)
            {
                age += step;
                float duration = Kind == CueKind.Staff ? .68f : Kind == CueKind.Ray ? .39f : .66f;
                float t = age / duration;
                if (t >= 1f || Role.IsDeath || !Frame.TryGet(Role, camera, out var f)) return false;
                float h = f.Height, ease = 1f - Mathf.Pow(1f - t, 3f);
                float alpha = Mathf.Clamp01(t * 7f) * (1f - t);
                Vector3 point = Kind == CueKind.Ray ? origin : Kind == CueKind.Staff ?
                    StaffTip(Role, camera, f, direction) + new Vector3(direction * h * .09f, h * .035f, 0) :
                    f.Foot + new Vector3(Kind == CueKind.Ember ? direction * h * .39f : 0,
                        h * (Kind == CueKind.Comfort ? .81f : Kind == CueKind.Ember ? .59f : .14f + .60f * ease), 0);
                float spread = h * (.15f + ease * .47f);
                switch (Kind)
                {
                    case CueKind.Ray:
                        float width = camera.pixelWidth * Mathf.Lerp(.24f, .44f, ease);
                        var along = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad), 0);
                        layers.Place(0, camera, point + along * (width * .5f),
                            width, width * 2f, color, (1f - t) * .32f, angle);
                        break;
                    case CueKind.Staff:
                        spread = h * (.57f - .45f * ease);
                        layers.Place(0, camera, point, h * (.22f + .58f * ease), h * (.22f + .48f * ease),
                            color, Mathf.Clamp01(t * 7f) * (1f - Mathf.SmoothStep(0, 1, (t - .71f) / .29f)));
                        break;
                    case CueKind.Cleansing:
                        layers.Place(0, camera, point, h * (.55f + .79f * ease), h * .27f, color, alpha * .85f);
                        break;
                    default:
                        layers.Place(0, camera, point, h * .39f, h * .40f, color, alpha * .95f);
                        break;
                }
                for (int i = 0; i < 3; i++)
                {
                    float angle = i * 2.094f + t * 2.4f;
                    var at = point + new Vector3(Mathf.Cos(angle) * spread, Mathf.Sin(angle) * spread * .69f + h * t * .13f, 0);
                    layers.Place(1 + i, camera, at, h * .17f, h * .17f, color, alpha * .94f);
                }
                return true;
            }

            internal void Close() => layers.Close();
        }
    }

    [HarmonyPatch(typeof(MagicSkillData), nameof(MagicSkillData.PlayMagicAnimAndAudio))]
    internal static class CompanionCastCue
    {
        private static void Postfix(MagicSkillData __instance, BattleRole self, List<BattleRole> targets)
        {
            try { CompanionSpellVfx.BeginCast(__instance, self, targets); }
            catch (Exception error) { PartnerRuntime.Instance.Report(error); }
        }
    }

    [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect))]
    internal static class CompanionReleaseCue
    {
        private static void Prefix(BattleActiveBehaviorData __instance, EBattleSkillTrigger trigger)
        {
            if (trigger != EBattleSkillTrigger.DiceSuccess || __instance.MagicData == null) return;
            try { CompanionSpellVfx.Release(__instance); }
            catch (Exception error) { PartnerRuntime.Instance.Report(error); }
        }
    }
}
