using System;
using UnityEngine;

namespace ValennaBattle
{
    internal sealed partial class StrikeEffects
    {
        internal void RepeatThrust(StrikeCue cue, Vector3 origin, Vector3 hit, Vector3 direction, float age,
            Func<Vector3> sourcePosition)
        {
            if (!HasTextured) return;

            bool reverse = Vector3.Dot(direction, _right) < 0f;
            Vector3 center = Vector3.Lerp(origin, hit, 0.58f);
            Vector3 sourceAtSchedule = sourcePosition();
            float scale = cue.Scale;
            // 亮起时采一次人物的实际位置。靶点和已经扫出的光迹都留在世界坐标。
            float originWeight = cue.SplitThrust || cue.Pose == "valenna_elephant_volley" ? 0f : 0.42f;

            Func<Vector3> AtLaunch(Vector3 point, float weight)
            {
                Vector3? anchored = null;
                return () =>
                {
                    anchored ??= point + (sourcePosition() - sourceAtSchedule) * weight;
                    return anchored.Value;
                };
            }

            void Pulse(string name, Sprite[] frames, float delay, float forward, float lift,
                float width, float height, float angle, float speed, float opacity)
            {
                var point = AtLaunch(center + (direction * forward + _up * lift) * _height, originWeight);
                PlayFrames(name, frames, () => point(), width * scale, height * scale, reverse ? -angle : angle,
                    delay - age, 7, new Color(1f, 0.94f, 0.85f, opacity), speed, reverse: reverse);
            }

            void Finish(string name, float delay, float forward, float lift, float width, float angle)
            {
                var point = AtLaunch(center + (direction * forward + _up * lift) * _height, originWeight);
                PlayFrames(name, StrikeArt.LongThrust, () => point(), width * scale, 0.86f * scale,
                    reverse ? -angle : angle, delay - age, 8, Color.white, 1.58f,
                    tailExtension: cue.TwinThrust ? 0.18f : 0f, reverse: reverse);
                ThrustWhiteStreak(point, scale, width * 0.95f, angle, delay - age + 0.013f, reverse);
            }

            // 尖端的上、下两道光各自从金白转暗红，上一刺的暗边衬出下一刺的亮芯。
            if (cue.TwinThrust)
            {
                void Jab(string name, float delay, float duration, float forward, float lift,
                    float width, float height, float angle)
                {
                    var anchor = AtLaunch(center + (direction * forward + _up * lift) * _height, originWeight);
                    var frames = StrikeArt.LongThrust;
                    var line = NewSprite(name, frames[0], 8);
                    var core = NewSprite("错峰刺光", StrikeArt.Streak, 9);
                    Vector3 axis = direction * Mathf.Cos(angle * Mathf.Deg2Rad) + _up * Mathf.Sin(angle * Mathf.Deg2Rad);
                    // 伸出时后端固定，抽手时前端留红。亮芯短于红刃，稍晚才收。
                    Add(line.gameObject, duration, t =>
                    {
                        float advance = Mathf.SmoothStep(0f, 1f, t / 0.26f);
                        float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, 1f, t));
                        float reach = Mathf.Lerp(0.52f, 1f, advance) - 0.32f * release;
                        float shift = 0.5f * width * scale * (-0.48f * (1f - advance) + 0.32f * release);
                        line.sprite = frames[Mathf.Min((int)(t * frames.Length), frames.Length - 1)];
                        line.color = Tint(Color.white, 1f - release);
                        Place(line, anchor() + axis * (shift * _height), width * scale * reach,
                            height * scale * (1f - 0.38f * release), angle);
                    }, delay - age);
                    Add(core.gameObject, duration * 0.65f, t =>
                    {
                        float reach = Mathf.SmoothStep(0.35f, 1f, t / 0.46f);
                        float glow = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, t));
                        core.color = Color.Lerp(new Color(1f, 0.31f, 0.04f, 0f), Core, glow);
                        Place(core, anchor() + axis * (_height * width * scale * (0.39f * reach - 0.32f)),
                            width * scale * 0.78f * reach, scale * (0.065f + 0.09f * glow), angle);
                    }, delay - age);
                }

                // 第 793–804 帧。上下两路轮流亮起，805 帧收成一条长直线。
                Jab("尖端打击上路长刺", 0f, 0.163f, 0.22f, 0.135f, StrikeProfiles.TwinWidth, 0.63f, 0.8f);
                Jab("尖端打击下路短刺", 0.042f, 0.142f, 0.06f, -0.205f, 2.88f, 0.48f, -1.6f);
                Jab("尖端打击二次上刺", 0.113f, 0.149f, 0.34f, 0.17f, 3.53f, 0.49f, -0.7f);
                Jab("尖端打击二次下刺", 0.159f, 0.139f, 0.15f, -0.15f, 3.29f, 0.51f, 1.4f);
                Finish("尖端打击连刺长光", delay: 0.234f, forward: 0.23f, lift: 0.015f, width: 4.70f, angle: 0.8f);
                // 第 805 帧再次迸出白星，跟着长光向前，仍属首段的表现。
                Vector3 sparks = hit + direction * (_height * 0.31f);
                PlayFrames("长刺星屑", StrikeArt.Impact, () => sparks, 2.83f, 1.35f, -9f,
                    0.235f - age, 9, Tint(Color.white, 0.89f), 2.12f);
                // 末道长光变暗时，靶点外侧出现两条交叉回卷的细风，延续到收肩。
                PointCrossWind(hit, 0.28f - age);
                return;
            }

            if (cue.SplitThrust)
            {
                Pulse("处置上段续刺", StrikeArt.Shot, delay: 0.084f, forward: 0.22f, lift: 0.29f,
                    width: 3.22f, height: 0.38f, angle: -4.7f, speed: 1.63f, opacity: 0.84f);
                Pulse("处置下段续刺", StrikeArt.LongThrust, delay: 0.166f, forward: 0.48f, lift: -0.25f,
                    width: 3.56f, height: 0.53f, angle: 4.1f, speed: 1.66f, opacity: 0.79f);
                return;
            }

            switch (cue.Pose)
            {
                case "valenna_bullet_thrust":
                    Pulse("贯穿起手续刺", StrikeArt.Shot, delay: 0.084f, forward: 0.18f, lift: -0.21f,
                        width: 3.21f, height: 0.46f, angle: 3.7f, speed: 1.56f, opacity: 0.90f);
                    break;
                case "valenna_bullet_double":
                    Pulse("贯穿上段双刺", StrikeArt.TwinThrust, delay: 0.105f, forward: 0.13f, lift: 0.13f,
                        width: 3.53f, height: 0.81f, angle: -2.8f, speed: 1.63f, opacity: 0.87f);
                    Pulse("贯穿下段续刺", StrikeArt.Shot, delay: 0.208f, forward: 0.24f, lift: -0.21f,
                        width: 3.62f, height: 0.47f, angle: 3.6f, speed: 1.68f, opacity: 0.92f);
                    break;
                case "valenna_bullet_shot":
                    Pulse("贯穿回斩后续刺", StrikeArt.Shot, delay: 0.086f, forward: 0.12f, lift: 0.19f,
                        width: 3.54f, height: 0.47f, angle: -3.2f, speed: 1.43f, opacity: 0.91f);
                    Finish("贯穿连刺长光", delay: 0.185f, forward: -0.22f, lift: 0.025f, width: 4.48f, angle: 0.85f);
                    break;
                case "valenna_point_pass":
                    var point = AtLaunch(Vector3.Lerp(origin, hit, 0.50f) + direction * (_height * 0.36f), 0.50f);
                    ThrustWhiteStreak(point, scale, 4.50f, -3f, 0.020f - age, reverse);
                    break;
                case "valenna_elephant_volley":
                    const float upperDelay = 0.101f;
                    const float lowerDelay = 0.205f;
                    const float upperAngle = -4.1f;
                    const float lowerAngle = 3.7f;
                    Pulse("解象上段续刺", StrikeArt.Shot, delay: upperDelay, forward: 0.21f, lift: 0.22f,
                        width: 3.48f, height: 0.50f, angle: upperAngle, speed: 1.42f, opacity: 0.94f);
                    Pulse("解象下段续刺", StrikeArt.Shot, delay: lowerDelay, forward: 0.48f, lift: -0.27f,
                        width: 3.90f, height: 0.45f, angle: lowerAngle, speed: 1.38f, opacity: 0.90f);
                    Flash("解象上段续刺枪芒", StrikeArt.Flare, origin + _up * (_height * 0.07f), Vector3.zero,
                        Tint(Core, 0.83f), 0.35f * scale, 0.29f * scale, reverse ? -upperAngle : upperAngle, 0.088f, upperDelay - age, 7);
                    Flash("解象下段续刺枪芒", StrikeArt.Flare, origin - _up * (_height * 0.06f), Vector3.zero,
                        Tint(Core, 0.78f), 0.33f * scale, 0.27f * scale, reverse ? -lowerAngle : lowerAngle, 0.085f, lowerDelay - age, 7);
                    break;
            }
        }

        // 第 810–825 帧的交叉风只压过刺线，不能再触发命中。
        private void PointCrossWind(Vector3 hit, float delay)
        {
            var up = new SweepShape(56f, 0.84f, 0.47f, true, elevation: 0.05f, speed: 1.71f,
                forward: 0.38f, travel: -0.65f, turn: -18f, motionTime: 0.24f);
            var down = new SweepShape(-54f, 0.82f, 0.44f, elevation: -0.04f, speed: 1.79f,
                forward: 0.34f, travel: -0.56f, turn: 22f, motionTime: 0.24f);
            var tint = new Color(1f, 0.68f, 0.42f, 0.80f);
            SweepSprite(SweepOrigin(hit, up), up, 1f, tint, delay, frames: StrikeArt.CuttingWind);
            SweepSprite(SweepOrigin(hit, down), down, 1f, tint, delay + 0.026f, frames: StrikeArt.CuttingWind);
        }

        private void PointImpact(Vector3 hit, float scale, bool passing)
        {
            // 保留原片上斜长切痕。火花由亮转红，穿身时和弧光分开，锁在命中位置。
            HitStroke(hit, passing ? 82f : 74f, (passing ? 2.12f : 1.87f) * scale,
                1.26f * scale, 0f, passing ? 0.54f : 0.38f);
            HitStroke(hit, passing ? 4f : 2f, 2.63f * scale, 0.75f * scale, 0f, 0.34f, 0.82f);
            PlayFrames("尖端金星与红屑", StrikeArt.Impact, () => hit, 2.52f * scale, 1.90f * scale,
                12f, 0f, 8, Color.white, passing ? 1.21f : 1.84f);
            Flash("尖端接触金闪", StrikeArt.Flare, hit, Vector3.zero, Core,
                0.84f * scale, 0.57f * scale, 9f, 0.145f, 0f, 9);
        }

        private void ThrustWhiteStreak(Func<Vector3> point, float scale, float width, float angle, float delay,
            bool reverse)
        {
            SpriteRenderer streak = NewSprite("末刺白金亮芯", StrikeArt.Streak, 9);
            if (reverse) streak.flipX = !streak.flipX;
            Add(streak.gameObject, 0.170f, t =>
            {
                float reach = Mathf.Lerp(0.81f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.25f));
                float fade = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.46f) / 0.54f));
                Vector3 center = point() + _up * (_height * (0.037f * scale));
                streak.color = new Color(1f, 0.98f, 0.91f, 0.98f * fade);
                Place(streak, center, width * scale * reach, 0.142f * scale * Mathf.Lerp(1f, 0.52f, t),
                    reverse ? -angle : angle);
            }, delay);
        }
    }
}
