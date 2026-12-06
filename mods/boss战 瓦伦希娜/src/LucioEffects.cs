using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed partial class StrikeEffects
    {
        private static readonly Color LucioGold = new Color(1f, 0.87f, 0.54f);
        private static readonly Color LucioPink = new Color(1f, 0.90f, 0.87f);
        private static readonly Color CounterBlue = new Color(0.46f, 0.79f, 1f);

        internal void DrawLucioEffect(JToken cue, Vector3 feet, Vector3 target,
            Vector3 stride = default, float strideTime = 0f)
        {
            if (!HasTextured) return;
            string effect = (string)cue[1];
            Vector3 blade = feet + (_right * 0.22f + _up * 0.45f) * _height;
            float amount = (float)cue[2];
            switch (effect)
            {
                case "blade":
                    DrawLucioBlade(cue, blade, stride, strideTime);
                    break;
                case "burst":
                    Vector3 start = feet + (_right * 0.02f + _up * 0.26f) * _height;
                    Flash("卢西奥脚边起步金闪", StrikeArt.Flare, start, _right * _height * 0.11f,
                        LucioGold, 0.91f * amount, 0.75f * amount, 28f, 0.12f, 0f, 5);
                    PlayFrames("卢西奥起步金丝", StrikeArt.Aim, () => start,
                        1.13f * amount, 0.94f * amount, -14f, 0f, 4, LucioGold, 1.7f);
                    break;
                case "charge":
                    // 瞬步前腰侧连续亮起三圈，起光位置沿出刀方向稍稍错开。
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 pulse = feet + (_up * (0.28f + i * 0.07f) + _right * (0.08f + i * 0.09f)) * _height;
                        float delay = i * 0.022f;
                        Flash("卢西奥瞬步蓄光", StrikeArt.Flare, pulse, _right * _height * 0.06f,
                            LucioGold, (0.48f + i * 0.11f) * amount, 0.84f * amount, 64f, 0.12f, delay, 5);
                        if (HasStrokeMaterial)
                            Arc(pulse, 45f + 35f * i, 378f + 35f * i, (0.23f + i * 0.04f) * amount,
                                LucioGold, 0.025f, 0.14f, delay, 5);
                    }
                    break;
                case "cross":
                    float angle = (float?)cue.ElementAtOrDefault(3) ?? 15f;
                    Flash("卢西奥靶心纵切", StrikeArt.Streak, target, Vector3.zero, LucioGold,
                        2.54f * amount, 0.084f * amount, angle + 88f, 0.16f, 0f, 7);
                    Flash("卢西奥靶心横切", StrikeArt.Streak, target, Vector3.zero, LucioPink,
                        1.85f * amount, 0.060f * amount, angle, 0.13f, 0.015f, 7);
                    HitStroke(target, angle + 88f, 2.54f * amount, 0.64f * amount, 0.045f, 0.24f, 0.46f);
                    PlayFrames("卢西奥交叉切星屑", StrikeArt.Impact, () => target, 0.78f * amount,
                        0.61f * amount, angle, 0.025f, 7, Tint(LucioGold, 0.65f), 1.55f);
                    break;
                case "wind":
                    Vector3 trail = blade - _right * _height * 0.47f;
                    Sprite[] wind = StrikeArt.LucioWind ?? StrikeArt.CuttingWind;
                    PlayFrames("卢西奥前冲粉色剑风", wind, () => trail,
                        2.56f * amount, 1.24f * amount, -22f, 0f, 2, Tint(LucioPink, 0.85f), 1.52f);
                    PlayFrames("卢西奥前冲第二层余风", wind, () => trail - _right * _height * 0.21f,
                        2.10f * amount, 1.08f * amount, 19f, 0.055f, 1,
                        Tint(LucioPink, 0.40f), 1.55f);
                    if (HasStrokeMaterial)
                    {
                        Arc(trail - _right * _height * 0.30f, 28f, 166f, 0.91f * amount,
                            new Color(1f, 0.72f, 0.70f, 0.54f), 0.036f, 0.23f, 0f, 2);
                        Arc(trail - _up * _height * 0.09f, 329f, 188f, 0.94f * amount,
                            new Color(1f, 0.75f, 0.73f, 0.58f), 0.045f, 0.19f, 0.026f, 2);
                    }
                    break;
                case "thrust":
                    Vector3 tip = blade + (_right * 0.40f + _up * 0.13f) * _height;
                    Vector3 end = target - tip;
                    Vector3 direction = Vector3.Dot(end, _right) >= 0f ? _right : -_right;
                    FiringLine(tip, target, direction, amount, 0f, false, StrikeArt.LucioShot);
                    Flash("卢西奥平剑冷斩亮线", StrikeArt.Streak, Vector3.Lerp(tip, target, 0.70f),
                        direction * _height * 0.15f, LucioGold, 1.55f * amount, 0.14f * amount,
                        4f, 0.10f, 0f, 6);
                    PlayFrames("卢西奥平剑余线", StrikeArt.LucioWake ?? StrikeArt.Wake, () => Vector3.Lerp(tip, target, 0.55f),
                        2.16f * amount, 0.51f * amount, 0f, 0.038f, 4, Tint(LucioPink, 0.80f), 1.4f);
                    break;
                case "ring":
                    TargetRing(target, LucioGold, 0.41f, 0.70f * amount, 0f);
                    TargetRing(target, LucioGold, 0.34f, 0.44f * amount, 0.035f);
                    break;
                case "glint":
                    Flash("卢西奥刃口预闪", StrikeArt.Flare, blade + _up * _height * 0.11f, Vector3.zero,
                        LucioGold, 0.85f * amount, 0.35f * amount, 3f, 0.11f, 0f, 6);
                    break;
                case "counter":
                    PlayFrames("卢西奥反击蓝光", StrikeArt.Parry, () => blade + _right * _height * 0.19f,
                        1.07f * amount, 0.96f * amount, -12f, 0f, 5, CounterBlue, 1.46f);
                    break;
                case "guard":
                    Vector3 crossing = feet + (_right * 0.29f + _up * 0.69f) * _height;
                    PlayFrames("卢西奥架刀格挡", StrikeArt.Parry, () => crossing,
                        1.29f * amount, 1.16f * amount, 15f, 0f, 5, LucioGold, 1.05f);
                    Flash("卢西奥格挡交点", StrikeArt.Flare, crossing, Vector3.zero, Color.white,
                        0.89f * amount, 0.54f * amount, -19f, 0.14f, 0f, 6);
                    break;
            }
        }

        private void DrawLucioBlade(JToken cue, Vector3 origin, Vector3 stride, float strideTime)
        {
            float angle = (float)cue[2];
            float width = (float)cue[3];
            float height = (float)cue[4];
            int style = (int)cue[5];
            float speed = (float)cue[6];
            // 向上的弧、压低的反弧、横扫各自带一层错时的薄余风。
            var shape = new SweepShape(angle, width, height, reverse: style == 1,
                speed: speed, mirrorX: style == 2, travel: 0.20f, lift: style == 1 ? -0.06f : 0.10f,
                turn: style == 1 ? -12f : 11f, motionTime: 0.19f / speed);
            SweepSprite(origin, shape, 1f, Color.white, 0f,
                frames: StrikeArt.LucioBlade ?? StrikeArt.PeakSweep, fadeFrom: 0.53f, stride: stride, strideTime: strideTime);
            var wake = new SweepShape(angle - 12f, width * 1.12f, height * 0.75f, reverse: style == 1,
                speed: speed * 0.96f, mirrorX: style == 2, travel: 0.34f, lift: 0.13f, turn: 13f,
                motionTime: 0.27f / speed);
            SweepSprite(origin - _right * _height * 0.11f, wake, 1f,
                Tint(LucioPink, 0.29f), 0.073f / speed, companion: true,
                frames: StrikeArt.LucioCompanion ?? StrikeArt.Companion, fadeFrom: 0.45f, stride: stride, strideTime: strideTime);
        }

        internal void LucioContact(Vector3 target, float scale, float angle)
        {
            if (!HasTextured) return;
            Flash("卢西奥命中纵向金线", StrikeArt.Streak, target, Vector3.zero,
                new Color(1f, 0.93f, 0.72f), 2.58f * scale, 0.125f * scale, angle + 90f, 0.114f, 0f, 8);
            HitStroke(target, angle + 90f, 2.42f * scale, scale, 0f, 0.32f, 0.62f);
            HitStroke(target, angle, 1.54f * scale, scale * 0.65f, 0.025f, 0.26f, 0.43f);
            PlayFrames("卢西奥命中星屑", StrikeArt.Impact, () => target,
                1.98f * scale, 1.60f * scale, angle, 0f, 8, Color.white, 1.13f);
        }
    }
}
