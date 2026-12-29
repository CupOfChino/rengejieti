using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;
using UnityEngine;

namespace BusCoop
{
    public sealed partial class Entry
    {
        const string HooksOwner = "cupofchino.BusCoop.media";
        Arrows lines;
        Playback playback;
        Camera sceneCamera;
        Room scene;
        bool showLines, hook, brokenLines;
        int currentSerial, submittedRound = -1;
        double currentStart;
        int[] request;
        CancellationTokenSource cancel;
        Task<int[]> identifying;
        Task<MediaChoice> resolving;
        bool pending;
        sealed class OpeningHistory { internal int Serial; }
        readonly ConditionalWeakTable<Room, OpeningHistory> openings = new();
        partial void ShowDomainOpening(BattleRole actor, string line, string sound);
        partial void FrameVisuals(BattleFightContent fight);
        partial void ClearVisuals();
        static double Clock() => MultiplayerNetworkManager.Instance.NetworkManager.ServerTime.Time;

        void BindPresentation()
        {
            context.Host.AddLateUpdateListener(Frame);
            Sync.OnRequest += Decide;
        }
        void RemovePresentation()
        {
            Sync.OnRequest -= Decide;
            context.Host.RemoveLateUpdateListener(Frame);
        }
        void ActivatePresentation()
        {
            showLines = Loaded("AttackTargetVisualizer");
            if (showLines) lines = new Arrows();
            if (domain) playback = new Playback(Warn);
            if (cast != Cast.None) RegisterMenu();
            if ((cast & Cast.Thumb) != 0) RegisterSupplies();
            if (multi) RegisterSlots();
            if (server && (heart || domain || multi || cast != Cast.None)) RegisterCombat();
        }
        void StopPresentation()
        {
            if (hook || combatHooks || multi || cast != Cast.None)
            {
                hook = combatHooks = menuHooks = false;
                StopSlots();
                cast = Cast.None;
                waitingPanel = null;
                waitingRole = null;
                queued = null;
                try { ModHooks.UnregisterOwner(HooksOwner); }
                catch (Exception e) { Warn("取消行动监听失败 " + e.GetType().Name); }
            }
            ResetScene();
            playback = null;
            lines = null;
            showLines = false;
        }

        static bool Ordinary(BattleFightContent fight) =>
            fight != null && !fight.IsFightOver && !fight.IsSpecialBattleActive && !fight.IsRestartBattleBreak &&
            !fight.IsGiveUpBattleBreak &&
            fight.CurWaveEnemies?.Exists(x => x?.Data?.ConfigId is 885201 or 885220 or 885227 or 886301) != true;

        static IEnumerable<(string, int, bool)> Eligible(BattleFightContent fight, Room room)
        {
            foreach (var a in fight.Allies)
            {
                if (a?.Data == null || a.IsEscape || a.IsRemoved || a.IsDeath || !room.HasPlayer(a.Key)) continue;
                var trait = a.Data.GetTraitData(881001);
                if (trait == null || trait.CurrentState != ETraitState.Wake) continue;
                yield return (a.Key, a.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.Speed), true);
            }
        }
        void UpdatePresentation(Room room, BattleFightContent fight)
        {
            if (!domain || !server || room.Host?.Ready != true || room.Schedule.Started || !Ordinary(fight)) return;
            // EnterRoomFinish 只在客户端入场流程写入，房主没有参战画面时用服务端阶段判断。
            if (!fight.EnterRoomFinish && fight.CurrentPhase == EFightPhase.None) return;
            try
            {
                string owner = DomainSchedule.Slowest(Eligible(fight, room), room.Host.Plan);
                if (owner != null) room.Schedule.Begin(room.Host, owner);
                if (owner != null) Log("已确定开场领域");
            }
            catch (Exception e) { Warn("等待开场领域数据 " + e.GetType().Name); }
        }

        void Decide(string battle, string role, byte feature, int[] data)
        {
            if (feature == SlotView.Channel && multi && slotHooks && server && running && combatHooks &&
                Sync.Rooms.TryGetValue(battle, out var active) && matches.TryGetValue(active, out var host))
            {
                host.ChangeSlot(role, data);
                return;
            }
            if (feature == PartyCards.Hand && server && running && combatHooks &&
                Sync.Rooms.TryGetValue(battle, out var game) && matches.TryGetValue(game, out var match))
            {
                match.Prefer(role, data);
                return;
            }
            if (feature != DomainSchedule.Channel || !server || !running || !domain ||
                !Sync.Rooms.TryGetValue(battle, out var room) || !room.Online || room.Host?.Ready != true ||
                !Ordinary(room.Fight as BattleFightContent)) return;
            if (room.Schedule.Accept(room.Host, role, data, Clock())) Log("已同步本次领域素材摘要");
        }

        void CancelLoad()
        {
            cancel?.Cancel();
            cancel?.Dispose();
            cancel = null;
            identifying = null;
            resolving = null;
            request = null;
            submittedRound = -1;
            currentSerial = 0;
            pending = false;
            try { playback?.Stop(); }
            catch (Exception e) { Warn("释放播放资源失败 " + e.GetType().Name); }
        }
        void ResetScene()
        {
            CancelLoad();
            try { ClearVisuals(); }
            catch (Exception e) { Warn("回收本地心和开场效果失败 " + e.GetType().Name); }
            try { lines?.Clear(); }
            catch (Exception e) { Warn("回收箭头失败 " + e.GetType().Name); }
            lastRevision = -1;
            lastSession = Guid.Empty;
            command = null;
            scene = null;
            sceneCamera = null;
            brokenLines = false;
        }
        void Frame()
        {
            if (running && slotHooks)
                try { SlotFrame(); }
                catch (Exception ex)
                {
                    failedPanel = panel;
                    overlay?.Hide();
                    Warn("额外槽界面回退原生确认 " + ex.GetType().Name);
                }
            if (!running || (!showLines && !domain && !heart)) return;
            try
            {
                if (CoreHelper.IsInNetworkWorld && context.Network.IsConnected)
                {
                    foreach (var pair in Sync.Rooms)
                    {
                        var room = pair.Value;
                        if (!room.Online || room.LocalRole == null || room.Fight is not BattleFightContent fight ||
                            !Ordinary(fight) || !fight.EnterRoomFinish) continue;
                        var cam = fight.Room?.RoomEntity?.Cam;
                        if (cam == null || !cam.isActiveAndEnabled) continue;
                        if (room != scene || cam != sceneCamera)
                        {
                            ResetScene();
                            scene = room;
                            sceneCamera = cam;
                        }
                        if (showLines && !brokenLines)
                        {
                            try { lines.Frame(fight, room.LocalRole, cam); }
                            catch (Exception e)
                            {
                                brokenLines = true;
                                lines.Clear();
                                Warn("本场箭头暂停 " + e.GetType().Name);
                            }
                        }
                        if (domain)
                        {
                            if (room.Active) MediaFrame(pair.Key, fight, room.Peer.Current);
                            else if (currentSerial != 0 && (room.Host != null && !room.Host.Ready ||
                                     Time.realtimeSinceStartup - lastActive > 1f)) CancelLoad();
                        }
                        if (heart || domain)
                            try { FrameVisuals(fight); }
                            catch (Exception e) { Warn("本地心或开场表现未显示 " + e.GetType().Name); }
                        return;
                    }
                }
                if (scene != null) ResetScene();
            }
            catch (Exception e)
            {
                Warn("表现已回退 " + e.GetType().Name);
                ResetScene();
            }
        }
        float lastActive;
        int lastRevision = -1;
        Guid lastSession;
        int[] command;
        void MediaFrame(string battle, BattleFightContent f, View view)
        {
            lastActive = Time.realtimeSinceStartup;
            if (lastRevision != view.Revision || lastSession != view.Session || command == null)
            {
                if (lastSession != view.Session) submittedRound = -1;
                command = view.Shared(DomainSchedule.Channel);
                lastRevision = view.Revision;
                lastSession = view.Session;
            }
            if (command.Length == 0) { if (currentSerial != 0) CancelLoad(); return; }
            if ((command.Length != 2 && command.Length != LocalMedia.Fields + 4) || command[0] < 1 ||
                command[1] < 0 || command[1] >= view.Plan.Participants) { CancelLoad(); return; }
            bool waiting = command.Length == 2;
            if (currentSerial != command[0] || pending != waiting)
            {
                CancelLoad();
                currentSerial = command[0];
                pending = waiting;
                var cts = cancel = new CancellationTokenSource();
                var token = cts.Token;
                string path = Application.persistentDataPath;
                string owner = view.Plan.Roles[command[1]];
                bool mine = owner == scene.LocalRole;
                string key = mine ? Find(f, scene.LocalRole)?.Data?.RoleLibraryKey : null;
                // 同一领域从请求切到正式播放、断线重连或摄像机重建时，均不补播一次性表现。
                var history = openings.GetValue(scene, _ => new OpeningHistory());
                if (currentSerial > history.Serial)
                {
                    history.Serial = currentSerial;
                    try
                    {
                        int flags = DomainSchedule.OpeningFlags(view.Plan.Definition(owner, Profiles.Domain));
                        var cue = Profiles.Opening(path, key, flags);
                        ShowDomainOpening(Find(f, owner), cue.line, cue.sound);
                    }
                    catch (Exception e) { Warn("领域开场表现未播放 " + e.GetType().Name); }
                }
                if (pending && mine)
                {
                    identifying = Task.Run(() =>
                    {
                        try { return LocalMedia.Describe(path, Profiles.SelectedMedia(path, key), token); }
                        catch (OperationCanceledException) { throw; }
                        catch { return new int[LocalMedia.Fields]; }
                    }, token);
                }
                else if (!pending)
                {
                    currentStart = DomainSchedule.StartTime(command);
                    var files = command.Skip(4).ToArray();
                    if (!LocalMedia.Valid(files) || double.IsNaN(currentStart) || double.IsInfinity(currentStart)) return;
                    resolving = Task.Run(() =>
                    {
                        MediaChoice preferred = null;
                        if (mine) try { preferred = Profiles.SelectedMedia(path, key); } catch { }
                        return LocalMedia.Resolve(path, files, preferred, token);
                    }, token);
                }
            }
            if (identifying?.IsCompleted == true)
            {
                var task = identifying;
                identifying = null;
                request = new[] { currentSerial }.Concat(task.GetAwaiter().GetResult()).ToArray();
            }
            if (request != null && submittedRound != view.Round && Sync.Submit(battle, DomainSchedule.Channel, request))
                submittedRound = view.Round;
            if (resolving?.IsCompleted == true)
            {
                var task = resolving;
                resolving = null;
                var match = task.GetAwaiter().GetResult();
                var data = command.Skip(4).ToArray();
                if (match.Background == null && LocalMedia.Requested(data, false)) Warn("本机未匹配背景，使用原背景");
                if (match.Music == null && LocalMedia.Requested(data, true)) Warn("本机未匹配音乐，使用原曲");
                playback.Begin(sceneCamera, match, currentStart, LocalMedia.VideoOnlyAudio(data));
            }
            if (!pending) playback.Tick(sceneCamera, Clock());
        }
    }
}
