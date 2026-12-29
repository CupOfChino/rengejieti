using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BusCoop;
using Game;
using MOD;
using ProjectX.Modding;
using UnityEngine;

namespace BusCoop
{
    public sealed partial class Entry
    {
        internal static int OpeningEvents;
        partial void ShowDomainOpening(BattleRole actor, string line, string sound) => OpeningEvents++;
    }
}

public static partial class Scenarios
{
    static string sender, receiver;
    static int[] sampleMedia;
    static string Put(string root, string file, bool sound, string data)
    {
        var dir = Directory.CreateDirectory(Path.Combine(root, "CustomBattleBg", sound ? "Bgm" : "Background"));
        string path = Path.Combine(dir.FullName, file);
        File.WriteAllText(path, data);
        return path;
    }

    static void MediaTests()
    {
        sender = Path.Combine(Path.GetTempPath(), "素材模拟-" + Guid.NewGuid().ToString("N"));
        receiver = Path.Combine(sender, "访客");
        var choice = new MediaChoice("private.mp4", "song.ogg", true, true);
        string video = Put(sender, choice.Background, false, "VIDEO");
        string music = Put(sender, choice.Music, true, "MUSIC");
        File.Copy(Path.Combine(Application.persistentDataPath, "CustomBattleBg", "profiles.cfg"),
            Path.Combine(sender, "CustomBattleBg", "profiles.cfg"));
        Test(Profiles.SelectedMedia(sender, keys[0]).Background == choice.Background &&
             Profiles.SelectedMedia(sender, "同名") == null, "按编号读取领域媒体");
        sampleMedia = LocalMedia.Describe(sender, choice, default);
        Test(sampleMedia.Length == 21 && LocalMedia.Valid(sampleMedia) && !LocalMedia.VideoOnlyAudio(sampleMedia),
            "媒体载荷固定且外置音乐优先");
        MediaChoice Search() => LocalMedia.Resolve(receiver, sampleMedia, choice, default);
        Test(Search().Background == null && Search().Music == null, "未建目录");
        Put(receiver, choice.Background, false, "V1DEO");
        Put(receiver, choice.Music, true, "MUS1C");
        Put(receiver, "copy.png", false, "VIDEO");
        Put(receiver, "copy.ogg.tmp", true, "MUSIC");
        Test(Search().Background == null && Search().Music == null, "同名同长度但内容不同，错误类型也排除");
        string renamed = Put(receiver, "换名.MP4", false, "VIDEO");
        Test(Search().Background == renamed && Search().Music == null, "只缺音乐");
        string other = Put(receiver, "战斗.ogg", true, "MUSIC");
        var both = Search();
        Test(both.Background == renamed && both.Music == other && both.Half && both.Loop, "两项改名但内容相同");
        File.WriteAllText(renamed, "");
        Test(Search().Background == null && Search().Music == other, "只缺画面");
        var own = LocalMedia.Resolve(sender, sampleMedia, choice, default);
        Test(own.Background == video && own.Music == music, "展开者本机匹配");
        int[] Describe(string bg, string bgm) =>
            LocalMedia.Describe(sender, new MediaChoice(bg, bgm, true, false), default);
        var embedded = Describe(choice.Background, "");
        Test(LocalMedia.Valid(embedded) && LocalMedia.VideoOnlyAudio(embedded), "视频自带声音");
        Test(!LocalMedia.VideoOnlyAudio(Describe(choice.Background, "missing.ogg")), "缺独立音乐不串入视频声");
        Put(sender, "插画.jpg", false, "JPG");
        var art = LocalMedia.Resolve(sender, Describe("插画.jpg", "song.ogg"), null, default);
        Test(!art.Loop && !art.Half && art.Background.EndsWith("插画.jpg"), "图片不套半屏，单次音乐");
        foreach (var bg in new[] { video, "../private.mp4", @"..\private.mp4", "file:///private.mp4", " " })
            Test(!LocalMedia.Requested(Describe(bg, music), false) && !LocalMedia.Requested(Describe(bg, music), true),
                "仅本机媒体目录中的文件名");
        foreach (int flag in new[] { 1, 2, 4, 16 })
        {
            var fake = new int[21]; fake[0] = flag;
            Test(!LocalMedia.Valid(fake), "标志位与媒体长度矛盾");
        }
        var bad = new int[21]; bad[5] = 1;
        Reject(() => LocalMedia.Resolve(sender, bad, null, default), "空摘要污染");
        Test(!LocalMedia.Valid(new int[22]), "拒绝变长文件数据");
        bool canceled = false;
        try { LocalMedia.Resolve(sender, sampleMedia, null, new CancellationToken(true)); }
        catch (OperationCanceledException) { canceled = true; }
        Test(canceled, "取消文件比对");
        Test(DomainSchedule.Offset(101, 72, 10, true) == 9 && DomainSchedule.Offset(40, 41, 10, false) == 0,
            "循环追帧和时钟微差");
        Test(DomainSchedule.Offset(50, 40, 10, false) == -1, "一次性曲目播完后不重放");
        var rule = new int[10];
        Test(DomainSchedule.Matches(rule, 881005, 0) && !DomainSchedule.Matches(rule, 0, 0), "已存在的主动展开");
        rule[0] = 2;
        Test(DomainSchedule.Matches(rule, 0, 75) && !DomainSchedule.Matches(rule, 75, 0), "任意法术");
        rule[0] = 3; rule[1] = 75;
        Test(DomainSchedule.Matches(rule, 0, 75) && !DomainSchedule.Matches(rule, 0, 76), "指定法术");
        Test(!ArrowRules.Visible(false, true, true, true, true), "隐藏槽");
        Test(ArrowRules.Visible(true, true, true, true, false), "本地预选");
        Test(!ArrowRules.Visible(true, false, true, true, true) && !ArrowRules.Visible(true, false, true, false, false),
            "队友编辑时不展示草稿和过期确认");
        Test(ArrowRules.Visible(true, false, true, false, true) && ArrowRules.Visible(true, false, false, false, false),
            "已确认队友和亮牌敌人");
        Test(ArrowRules.Duel(true, true, 1, true, 1, true) &&
             !ArrowRules.Duel(true, true, 1, true, 1, false) && !ArrowRules.Duel(true, false, 2, true, 1, true),
            "仅单体互指判对抗");
        VisualProfiles();
    }
    static void VisualProfiles()
    {
        var root = Path.Combine(sender, "外观模拟");
        var xin = Directory.CreateDirectory(Path.Combine(root, "XinEditor")).FullName;
        var folder = Path.Combine(root, "CustomBattleBg");
        var sfx = Directory.CreateDirectory(Path.Combine(folder, "Sfx")).FullName;
        var clip = Path.Combine(sfx, "private.wav");
        File.WriteAllText(clip, "FX");
        File.WriteAllText(Path.Combine(xin, "hearts.cfg"),
            "[heart_1]\nRoleKey=lib-real\nSpeed=27\n[heart_2]\nRoleKey=lib-line\nSpeed=21\n" +
            "[heart_3]\nRoleKey=lib-zero\nSpeed=20\n[heart_4]\nRoleKey=lib-legacy\nSpeed=20\n");
        File.WriteAllText(Path.Combine(xin, "visuals.cfg"),
            "[role_lib-real]\nX=-0.125\nY=0.2345\nScaleX=1.2\nScaleY=0.01\n" +
            "[role_lib-line]\nScaleX=0\n[role_lib-sound]\nX=0.1\n[role_bad]\nScaleY=NaN\n" +
            "[role_lib-zero]\nScaleY=0.41\n[role_lib-legacy]\nX=0.05\nY=0.05\n");
        File.WriteAllText(Path.Combine(folder, "profiles.cfg"),
            "[domain_1]\nRoleKey=lib-line\nShowOpenDialog=true\nSuffix=私人台词\n" +
            "[domain_2]\nRoleKey=lib-sound\nPlayOpenSound=true\nSfxFile=private.wav\n" +
            "[domain_3]\nRoleKey=lib-real\nShowOpenDialog=true\nSuffix=隐藏后缀\nPlayOpenSound=true\nSfxFile=private.wav\n" +
            "MountType=1\nMountId=885302\nAllyTarget=1\nAllyEffectType=2\nAllyEffectValue=1\n" +
            "[domain_4]\nRoleKey=lib-blank\nEnemyTarget=true\nPlayOpenSound=true\nSfxFile=../private.wav\n" +
            "[domain_5]\nRoleKey=lib-video\nBgFile=private.mp4\n");
        var rules = Profiles.Create(root, true, true, _ => true);
        int[] Def(string key, int index) => rules.Parse(rules.Capture("lib-" + key))[index];
        var visual = Def("real", 0);
        Test(visual.Length == 25 && visual[0] == 27 && visual.Skip(21).SequenceEqual(new[] { -1250, 2345, 12000, 100 }),
            "心的挂点位置和缩放附在原数值之后");
        Test(Def("line", 0).Length == 21 && Profiles.HeartPlacement(root, "bad") == null &&
            Profiles.HeartPlacement(root, "real") == null, "非法外观不破坏数值，不按名字回退");
        Test(Def("zero", 0).Skip(21).SequenceEqual(new[] { 0, 0, 3000, 4100 }), "缺少心光坐标时默认居中");
        Test(Def("legacy", 0).Skip(21).SequenceEqual(new[] { 500, 500, 3000, 3000 }), "保留手填的旧版心光坐标");
        Test(Def("sound", 0).Length == 0 &&
            Profiles.HeartPlacement(root, "lib-sound").SequenceEqual(new[] { 1000, 0, 3000, 3000 }),
            "没有自定义数值的心保留本地外观，不创建伪数值");
        visual[23] = 99;
        Reject(() => rules.Rules[0].CheckAndCount(visual), "拒绝超出缩放下限的外来配置");
        var real = Def("real", 1);
        int flags = DomainSchedule.OpeningFlags(real);
        var mine = Profiles.Opening(root, "lib-real", flags);
        var peer = Profiles.Opening(root, null, flags);
        Test(flags == 7 && DomainSchedule.Matches(real, 885302, 0) &&
            mine.line.Contains("隐藏后缀") && mine.sound == clip && peer.line == "领域展开" && peer.sound == null,
            "挂载领域仍能触发，名称及音效仅限本人");
        Test(Profiles.Opening(root, null, DomainSchedule.OpeningFlags(Def("sound", 1))).line == null &&
            Def("blank", 1).Length == 0 && LocalMedia.OpenSound(root, clip) == null,
            "声音不发送给访客，空领域与越界路径无效");
        Test(Def("video", 1).Length == 10 && Def("video", 1).All(x => x == 0), "无开场标记的旧格式纯媒体保持不变");
        var packed = BattlePlan.Pack(new[] { "real", "line", "sound", "video" }
            .ToDictionary(k => k, k => rules.Capture("lib-" + k)));
        var plan = new BattlePlan(rules, packed);
        Test(DomainSchedule.Slowest(new[] { ("sound", 1, true), ("real", 10, true), ("line", 0, true) }, plan) == "real" &&
            DomainSchedule.Slowest(new[] { ("line", 2, true), ("video", 20, true) }, plan) == "video" &&
            DomainSchedule.Slowest(new[] { ("line", 2, true), ("sound", 1, true) }, plan) == "sound",
            "纯台词和音效低于有效领域，同优先级仍按速度");
        var text = System.Text.Encoding.UTF8.GetString(packed);
        Test(!new[] { "lib-", "private.", "隐藏后缀", "私人台词" }.Any(text.Contains), "外观配置与台词不泄露调查员编号或路径");
        real[10] = 8;
        Reject(() => rules.Rules[1].CheckAndCount(real), "未知开场标记不可进入房间");
    }

    static void PresentationLoop(BattleFightContent f, Dictionary<ulong, Replica> peers, Action<int> wait)
    {
        var fixture = Application.persistentDataPath;
        int openings = Entry.OpeningEvents;
        var plan = Sync.Rooms["b1"].Host.Plan;
        Test(DomainSchedule.Slowest(new[] { ("ben", 0, true), ("coco", 1, false), ("alice", 2, true) }, plan) == "alice",
             "忽略没配置或未苏醒者");
        Test(DomainSchedule.Slowest(new[] { ("coco", 1, true), ("alice", 1, true) }, plan) == "coco", "同速保留队列顺序");
        f.EnterRoomFinish = true;
        f.CurWaveEnemies.Add(new BattleRole { ConfigId = 886301 });
        wait(2);
        Test(!Sync.Rooms.ContainsKey("b1") && Arrows.Frames == 0, "跳过接待和入场前画面");
        f.CurWaveEnemies.Clear();
        f.EnterRoomFinish = false;
        wait(5);
        var room = Sync.Rooms["b1"];
        Test(room.Host.Ready && !room.Schedule.Started, "未入场仅核对配置");
        InitCombat(f);
        Application.persistentDataPath = sender;
        f.EnterRoomFinish = true;
        f.Allies[0].GetTraitData(881001).CurrentState = ETraitState.Wake;
        f.Allies[2].GetTraitData(881001).CurrentState = ETraitState.Wake;
        f.Allies[2].Speed = 5;
        void UntilPlaying()
        {
            for (int i = 0; i < 120 && Playback.Files == null; i++) { wait(1); Thread.Sleep(5); }
            Test(Playback.Files != null, "完成摘要请求和播放调度");
        }
        UntilPlaying();
        var ch = DomainSchedule.Channel;
        Test(room.Schedule.Owner == "alice" && Playback.Files.Background.EndsWith("private.mp4") &&
            Playback.Files.Music == null, "低速房主开场，仅匹配图片或视频");
        var shared = Sync.Local("b1").Shared(ch);
        Test(shared.Length == 4 + LocalMedia.Fields && peers.Values.All(x => x.Current.Shared(ch).SequenceEqual(shared)) &&
            Playback.Stamp == DomainSchedule.StartTime(shared), "三人收到同一开始时间和内容摘要");
        Test(Arrows.Local == "alice" && Arrows.Frames > 0, "本机可视化入口");
        wait(9);
        Test(Playback.Started == 1 && Entry.OpeningEvents == openings + 1, "摘要和心跳不重启媒体或开场表现");
        OpenCombat(f, wait);
        var action = new BattleActiveBehaviorData { Self = f.Allies[2], BattleSkillData = new Trait { Id = 885302 } };
        object result = System.Threading.Tasks.Task.FromCanceled(new CancellationToken(true));
        ModHooks.Bound(action, new object[] { EBattleSkillTrigger.ActionStart, null, null }, ref result);
        Test(((System.Threading.Tasks.Task)result).IsCanceled && room.Schedule.Owner == "alice", "已取消行动不展开");
        void Trigger(EBattleSkillTrigger when) => ModHooks.Fire("TriggeOptionEffect", action,
            new object[] { when, null, null }).GetAwaiter().GetResult();
        Trigger(EBattleSkillTrigger.Other);
        Test(room.Schedule.Owner == "alice", "非起手事件不触发");
        Trigger(EBattleSkillTrigger.ActionStart);
        Test(room.Schedule.Owner == "coco", "玩家挂载技能结算后触发");
        wait(2);
        var pending = peers[7].Current.Shared(ch);
        Test(Playback.Files == null && pending.Length == 2 && plan.Roles[pending[1]] == "coco", "旧领域释放，等展开者");
        var reply = new[] { pending[0] }.Concat(sampleMedia).ToArray();
        Test(peers[3].Submit(ch, reply), "模拟队友误发");
        wait(2);
        Test(Sync.Local("b1").Shared(ch).Length == 2 && !room.Schedule.Accept(room.Host, "coco",
            new[] { pending[0] - 1 }.Concat(sampleMedia).ToArray(), 0), "错人和过期回复拦截");
        Test(peers[7].Submit(ch, reply), "展开者回送摘要");
        UntilPlaying();
        Test(Playback.Files.Music.EndsWith("song.ogg") && Playback.Files.Background.EndsWith("private.mp4") &&
            !room.Schedule.Accept(room.Host, "coco", reply, 0), "仅应用一次");
        Trigger(EBattleSkillTrigger.ActionStart);
        Test(room.Schedule.Serial == 2, "同一展开者重复挂载不重启音乐");
        Switched(f);
        wait(2);
        double stamp = Playback.Stamp;
        f.Blocked = "ben";
        wait(1);
        Test(Playback.Files == null && Arrows.Local == null, "失去控制权回退");
        f.Blocked = null;
        UntilPlaying();
        Test(Playback.Stamp == stamp && room.Schedule.Serial == 2 && Entry.OpeningEvents == openings + 2,
            "重连沿用起点，不重开领域和台词音效");
        FinishCombat(f);
        f.EnterRoomFinish = false;
        wait(1);
        Test(Playback.Files == null && Arrows.Local == null, "离开画面清理");
        Application.persistentDataPath = fixture;
    }
}
