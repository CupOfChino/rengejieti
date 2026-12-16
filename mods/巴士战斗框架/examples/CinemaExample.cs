using System;
using System.Threading.Tasks;
using BusCombat;

// 独立调用示例。传入当前战斗是否仍有效的判断，重开或离场时返回 false。
internal static class CinemaExample
{
    internal static Task<bool> Show(BusCinema.Emblem emblem, Func<bool> current)
    {
        return BusCinema.Play(new BattleReel {
            Duration = BusCinema.EmblemDuration(emblem),
            Current = current,
            Paint = (stage, seconds) => stage.PlateAt(emblem, seconds)
        });
    }

    // 每一次调用只播一种纹章。其他角色也能单独使用镜头表，姿势贴图由调用方提供。
    internal static Task<bool> CloseUp(CinemaTrack track, Func<string,byte[]> loadPng, Func<bool> current)
    {
        return BusCinema.Play(new BattleReel {
            Duration = track.duration,
            Current = current,
            Load = loadPng,
            Paint = (stage, seconds) => {
                var frame = track.Sample(seconds, stage.Width);
                var image = stage.Texture(frame.Pose);
                stage.Shade(.9f);
                stage.Draw(image, new UnityEngine.Rect(frame.X - frame.Anchor * frame.Scale,
                    frame.Top, image.width * frame.Scale, image.height * frame.Scale));
            }
        });
    }
}
