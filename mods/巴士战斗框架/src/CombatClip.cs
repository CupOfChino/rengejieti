using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace BusCombat
{
    // 与编辑器共用秒、184 像素角色高度和左侧出招坐标。向右为正，向上为正。
    public sealed class Step
    {
        public float at, reach, x, y;
        public int face = 1;
        public bool snap;
        public string action;
    }

    public sealed class EffectLayer
    {
        public string name, asset, side = "left", anchor = "body", motion = "still";
        public float x, y, travelX, travelY, turn, motionTime, start, angle;
        public float size = 180, duration = .4f, playbackRate = 1, opacity = 1, scaleX = 1, scaleY = 1;
        public bool behind, flipX, flipY;
    }

    public sealed class Frames
    {
        public string id;
        public string[] frames;
        public float[] times;
        public float fps = 10;
        public bool loop = true;
        public int Index(float time)
        {
            if (frames.Length == 1) return 0;
            if (times == null || times.Length != frames.Length)
            {
                int i = (int)Math.Floor(time * fps + .000001f);
                return loop ? i % frames.Length : Math.Min(i, frames.Length - 1);
            }
            float t = loop ? time % times.Sum() : time;
            for (int i = 0; i < times.Length; i++)
            {
                if (t + .000001f < times[i]) return i;
                t -= times[i];
            }
            return loop ? 0 : frames.Length - 1;
        }
    }

    public sealed class CombatClip
    {
        public string name;
        public float duration;
        public Step[] steps = Array.Empty<Step>();
        public float[] hits = Array.Empty<float>();
        public EffectLayer[] layers = Array.Empty<EffectLayer>();
        public Frames[] imported = Array.Empty<Frames>();

        public static CombatClip Read(string json)
        {
            var clip = JsonConvert.DeserializeObject<CombatClip>(json, new JsonSerializerSettings
                { TypeNameHandling = TypeNameHandling.None, MaxDepth = 48 });
            if (clip == null) throw new FormatException("工程为空。");
            clip.Validate();
            return clip;
        }

        public void Validate()
        {
            if (steps == null || hits == null || layers == null || imported == null || layers.Length > 96)
                throw new FormatException("工程缺少有效的轨道或图层超过 96 个。");
            bool Valid(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
            float end = 0;
            void Track(IEnumerable<float> keys)
            {
                float last = -1;
                foreach (float at in keys)
                {
                    if (!Valid(at) || at < 0 || at <= last) throw new FormatException("时间须非负，且同轨严格递增。");
                    last = at; end = Math.Max(end, at);
                }
            }
            if (steps.Any(k => k == null || !Valid(k.reach) || !Valid(k.x) || !Valid(k.y)))
                throw new FormatException("位移关键帧无效。");
            Track(steps.Select(k => k.at)); Track(hits);
            var ids = new HashSet<string>();
            foreach (var f in imported)
            {
                if (f == null || string.IsNullOrEmpty(f.id) || !ids.Add(f.id) || f.frames == null || f.frames.Length == 0 ||
                    f.frames.Any(s => string.IsNullOrEmpty(s) || !(s.StartsWith("data:image/png;base64,") || s.StartsWith("data:image/jpeg;base64,"))) ||
                    f.times != null && (f.times.Length != f.frames.Length || f.times.Any(v => !Valid(v) || v <= 0)) ||
                    f.times == null && (!Valid(f.fps) || f.fps <= 0))
                    throw new FormatException("请检查内嵌 PNG/JPEG、素材编号与逐帧时长。");
            }
            foreach (var l in layers)
            {
                if (l == null || string.IsNullOrEmpty(l.asset) || l.side is not ("left" or "right" or "center") ||
                    l.anchor is not ("feet" or "body" or "head") || l.motion is not ("still" or "fade" or "reveal" or "fall" or "spin" or "rise" or "pulse" or "orbit") ||
                    l.start < 0 || l.duration <= 0 || l.size <= 0 || l.playbackRate <= 0 ||
                    !new[]{l.start,l.duration,l.angle,l.opacity,l.size,l.travelX,l.travelY,l.turn,l.motionTime,
                        l.playbackRate,l.scaleX,l.scaleY,l.x,l.y}.All(Valid))
                    throw new FormatException("图层参数无效，检查锚点、素材编号和时长。");
                end = Math.Max(end, l.start + l.duration);
            }
            if (duration == 0) duration = end;
            if (!Valid(duration) || duration <= 0 || duration + .00001f < end) throw new FormatException("时长未覆盖全部关键帧。");
        }

        public static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }

        public Step Sample(float time)
        {
            var a = new Step();
            foreach (var b in steps)
            {
                if (b.at <= time + .00001f) { a = b; continue; }
                var p = b.snap ? 0f : Ease((time - a.at) / (b.at - a.at));
                return new Step { at = time, reach = Mathf.Lerp(a.reach, b.reach, p), x = Mathf.Lerp(a.x, b.x, p),
                    y = Mathf.Lerp(a.y, b.y, p), face = a.face, action = a.action };
            }
            return new Step { at = time, reach = a.reach, x = a.x, y = a.y, face = a.face, action = a.action };
        }
    }
}
