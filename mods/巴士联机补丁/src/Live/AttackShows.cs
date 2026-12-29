using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Newtonsoft.Json.Linq;
using ProjectX.Modding;
using RienPartner;
using UnityEngine;
using UnityEngine.Networking;
using ValennaBattle;
using Object = UnityEngine.Object;

// 与单机仅共用纯分镜表、时间函数和 Film 解码器。原 Actor、判定及受击回调均不传给解码器。
namespace RienPartner
{
    using BusCoop;

    internal static partial class Rien
    {
        internal static IFilm CreateFilm(LocalStrike show, int clip, bool open, SpriteRenderer original,
            float height, float direction) => new Aura.CoopFilm(show, clip, open, original, height, direction);

        static partial class Aura
        {
            static Stream Open(string file) => new MemoryStream(
                (StrikePack.Index ?? throw new FileNotFoundException()).Read("Rien.Show." + file), false);
            static void Drop(Object item) { if (item != null) Object.Destroy(item); }

            internal sealed class CoopFilm : IFilm
            {
                readonly SpriteRenderer front, back, person, impact;
                readonly Texture2D art, body;
                readonly int id, count, peak, duration;
                readonly bool unmasked, flip;
                readonly float x, unit, pixels;
                readonly JToken sheet;
                readonly int[][] path;
                readonly Film reader;
                string pose;
                int fx = -1;
                static Texture2D Texture() => new Texture2D(2, 2, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                internal CoopFilm(LocalStrike show, int clip, bool open, SpriteRenderer original,
                    float height, float direction)
                {
                    id = clip;
                    unmasked = open;
                    sheet = StrikePack.Index.Shots[RienMoves.Source(clip)];
                    count = (int)sheet["count"];
                    x = (float)sheet["x"];
                    path = sheet["track"].Select(row => row.Values<int>().ToArray()).ToArray();
                    duration = RienTiming.Frames(id, count);
                    peak = RienTiming.Beats(id)[0];
                    unit = height / 184f;
                    pixels = .6f / unit;
                    flip = (path[0][0] < x) != (direction > 0);
                    var pivot = new Vector2(x / 800f, 1 - (float)sheet["y"] / 480f);
                    float zoom = (float?)sheet["zoom"] ?? 1;
                    var fxPivot = pivot + Vector2.up * (93f / 480 * (1 - 1 / zoom));
                    front = show.Layer(5);
                    back = show.Layer(1);
                    person = show.Layer(3);
                    person.sharedMaterial = original.sharedMaterial;
                    person.color = original.color;
                    front.flipX = back.flipX = person.flipX = flip;
                    if (RienTiming.Sweep(id))
                    {
                        impact = show.Layer(6);
                        impact.flipX = flip;
                    }
                    try
                    {
                        reader = new Film((string)sheet["filename"], count + ((int?)sheet["inkFrames"] ?? 0),
                            fxPivot, pixels / zoom, front, back, impact);
                        art = Texture();
                        body = Texture();
                        if (reader.Packed) art.Reinitialize(480, 576);
                    }
                    catch { Dispose(); throw; }
                }
                public Vector3 Draw(float progress, float tail, float retreat, Vector3 home, Vector3 from,
                    Vector3 target, Vector3 right, Vector3 up)
                {
                    float sample = tail < 0 ? progress * peak :
                        Mathf.Lerp(peak, duration - 1, Mathf.Clamp01(tail / .23f));
                    int frame = Mathf.Min(duration - 1, (int)sample);
                    int next = Mathf.Clamp((int)RienTiming.SourceTime(id, sample), 0, count - 1);
                    if (next > fx) { reader.Draw(art, next); fx = next; }
                    int key = RienTiming.PoseClip(id, frame), n = RienTiming.Pose(id, frame);
                    var poses = key == id ? sheet : StrikePack.Index.Shots[RienMoves.Source(key)];
                    string name = (string)poses[unmasked ? "open" : "mask"][n];
                    if (pose != name)
                    {
                        if (!ImageConversion.LoadImage(body, StrikePack.Index.Read("Rien.Show.poses." + name), false))
                            throw new InvalidDataException(name);
                        Drop(person.sprite);
                        person.sprite = Sprite.Create(body, new Rect(0, 0, body.width, body.height),
                            new Vector2(.5f, .5f), pixels * 4, 0, SpriteMeshType.FullRect);
                        pose = name;
                    }
                    var trim = poses[unmasked ? "openOffset" : "maskOffset"][n];
                    bool wide = (bool?)sheet["wide"] == true;
                    float y = (float)sheet["y"], sign = flip ? -1 : 1;
                    float dx = ((float)trim[0] + body.width * .5f) / 4 - (wide ? 336 : x * .6f);
                    float dy = (wide ? 160 : y * .6f) - ((float)trim[1] + body.height * .5f) / 4;
                    float source = (float)poses["track"][n][0] - x;
                    float draw = RienTiming.Travel(id) || wide ? RienTiming.Position(id, path, x, sample) : source;
                    var feet = target + right * (draw * sign * unit);
                    feet = Vector3.Lerp(from, feet, Mathf.SmoothStep(0, 1, progress * 2.25f));
                    feet = Vector3.Lerp(feet, home, retreat);
                    var anchor = wide ? feet + up * ((y - (float)poses["track"][n][1]) * unit)
                        : feet - right * (source * sign * unit);
                    person.transform.position = anchor + (right * (sign * dx) + up * dy) / pixels;
                    var arc = target + right * (RienTiming.ArcOffset(id, sample, draw, path, x) * sign * unit);
                    front.transform.position = back.transform.position = arc;
                    if (impact != null) impact.transform.position = target;
                    return feet;
                }
                public void Dispose()
                {
                    reader?.Dispose();
                    if (front != null) Drop(front.sprite);
                    if (back != null) Drop(back.sprite);
                    if (impact != null) Drop(impact.sprite);
                    if (person != null) Drop(person.sprite);
                    Drop(art);
                    Drop(body);
                }
            }
        }
    }
}

namespace BusCoop
{
    internal static class AttackShows
    {
        internal static Entry Owner;
        internal static Task Beat(Room room, BattleFightContent fight, BattleRole actor, BattleRole target,
            int skill, int segment, int count, int weapon, bool hit) =>
            Owner?.ShowAttack(room, fight, actor, target, skill, segment, count, weapon, hit) ?? Task.CompletedTask;
    }

    public sealed partial class Entry
    {
        readonly Queue<byte[]> attackInbox = new();
        readonly List<LocalStrike> playing = new();
        readonly List<StrikeSound> sounds = new();
        readonly Dictionary<BattleRole, RienMoves> repertoire = new();
        Room showingRoom;
        Guid showingSession;
        int attackSerial, lastAttack;
        Task<StrikePack> indexPack, thumbPack;

        void BindAttackShows()
        {
            context.Network.RegisterHandler(AttackCue.Channel, ReceiveAttack);
            context.Host.AddLateUpdateListener(AttackFrame);
            AttackShows.Owner = this;
        }
        void RemoveAttackShows()
        {
            if (AttackShows.Owner == this) AttackShows.Owner = null;
            context.Host.RemoveLateUpdateListener(AttackFrame);
            context.Network.UnregisterHandler(AttackCue.Channel);
            ClearAttackShows();
            indexPack = thumbPack = null;
            StrikePack.Index = null;
        }
        void ClearAttackShows()
        {
            lock (attackInbox) attackInbox.Clear();
            ClearClips();
        }
        void ClearClips()
        {
            foreach (var clip in playing) clip.Dispose();
            foreach (var sound in sounds) sound.Dispose();
            sounds.Clear();
            playing.Clear();
            repertoire.Clear();
            showingRoom = null;
            showingSession = Guid.Empty;
            lastAttack = 0;
        }

        // 收包线程不访问 Unity。按房主端点、已确认的会话、轮次、序号及房间时钟过滤。
        void ReceiveAttack(ulong from, byte[] packet)
        {
            if (!running || server || from != 0 || packet == null || packet.Length == 0 ||
                packet.Length > AttackCue.Limit) return;
            lock (attackInbox) if (attackInbox.Count < 32) attackInbox.Enqueue(packet);
        }
        internal Task ShowAttack(Room room, BattleFightContent fight, BattleRole actor, BattleRole target,
            int skill, int segment, int count, int weapon, bool hit)
        {
            if (!running || !server || !room.Online || room.Host?.Ready != true || !Ordinary(fight) ||
                room.Fight != fight || room.Round != fight.Round || !Sync.Rooms.TryGetValue(fight.Key, out var current) ||
                current != room || !CoreHelper.IsInNetworkWorld) return Task.CompletedTask;
            var cue = new AttackCue
            {
                Session = room.Host.AttackSession, Battle = fight.Key, Round = fight.Round, Time = Clock(),
                Serial = ++attackSerial, Actor = actor.Key, Target = target.Key, Skill = skill,
                Segment = segment, Count = count, Weapon = weapon, Hit = hit,
                Unmasked = skill >= 886121 && actor.GetBuff(886152)?.CurLayer > 0
            };
            var bytes = cue.Encode();
            if (room.LocalRole != null)
                lock (attackInbox) if (attackInbox.Count < 32) attackInbox.Enqueue(bytes);
            var manager = MultiplayerNetworkManager.Instance;
            foreach (var role in room.Host.Plan.Roles)
            {
                if (role == room.LocalRole) continue;
                try
                {
                    long id = manager.GetClientIdByPlayerId(role);
                    if (id >= 0 && (ulong)id != endpoint && manager.GetPlayerIdByClientId((ulong)id) == role)
                        context.Network.SendToClient((ulong)id, AttackCue.Channel, bytes, true);
                }
                catch (Exception e) { Warn("出招表现发送失败 " + e.GetType().Name); }
            }
            // 只等本段固定前摇，不等待对端、资源、动画事件或游戏中的战斗回调。
            return Task.Delay(cue.Lead);
        }

        static Guid ShowSession(Room room) => !room.Online ? Guid.Empty : room.Host != null ?
            (room.Host.Ready ? room.Host.AttackSession : Guid.Empty) :
            (room.Active ? room.Peer.Current.Session : Guid.Empty);
        static bool Visible(Room room, BattleFightContent f) => room.LocalRole != null && room.Fight == f &&
            f.EnterRoomFinish && f.Room?.RoomEntity?.Cam != null && f.Room.RoomEntity.Cam.isActiveAndEnabled &&
            Ordinary(f) && Sync.Rooms.TryGetValue(f.Key, out var current) && current == room;
        void AttackFrame()
        {
            if (!running || cast == Cast.None) return;
            try
            {
                if (!CoreHelper.IsInNetworkWorld || !context.Network.IsConnected)
                {
                    ClearAttackShows();
                    return;
                }
                // 在选招前用后台线程建只读索引。索引不可用时仍走游戏本身的攻击动作。
                if ((cast & Cast.Index) != 0) indexPack ??= StrikePack.Prepare("RienPartner");
                if ((cast & Cast.Thumb) != 0) thumbPack ??= StrikePack.Prepare("ValennaBattle");
                if (showingRoom != null && (showingRoom.Fight is not BattleFightContent f ||
                    !Visible(showingRoom, f) || showingSession != ShowSession(showingRoom))) ClearClips();
                for (int i = 0; i < 32; i++)
                {
                    byte[] input;
                    lock (attackInbox)
                    {
                        if (attackInbox.Count == 0) break;
                        input = attackInbox.Dequeue();
                    }
                    try { PlayCue(AttackCue.Decode(input)); }
                    catch (Exception e) { Warn("略过无效出招 " + e.GetType().Name); }
                }
                if (playing.Count == 0 && sounds.Count == 0) return;
                double now = Clock();
                for (int i = playing.Count - 1; i >= 0; i--)
                {
                    var clip = playing[i];
                    try { if (clip.Draw(now)) continue; }
                    catch (Exception e) { Warn("本段动作结束 " + e.GetType().Name); }
                    playing.RemoveAt(i);
                    clip.Dispose();
                }
                for (int i = sounds.Count - 1; i >= 0; i--)
                {
                    try { if (sounds[i].Tick(now)) continue; }
                    catch (Exception e) { Warn("出招声音略过 " + e.GetType().Name); }
                    sounds[i].Dispose();
                    sounds.RemoveAt(i);
                }
            }
            catch (Exception e) { ClearAttackShows(); Warn("出招表现已回收 " + e.GetType().Name); }
        }
        void PlayCue(AttackCue cue)
        {
            if (!Sync.Rooms.TryGetValue(cue.Battle, out var room) || room.Fight is not BattleFightContent fight ||
                !Visible(room, fight) || !cue.Accepts(ShowSession(room), fight.Round,
                    room == showingRoom && cue.Session == showingSession ? lastAttack : 0, Clock())) return;
            var actor = Find(fight, cue.Actor);
            var target = fight.CurWaveEnemies?.FirstOrDefault(t => t?.Key == cue.Target);
            if (actor == null || target == null || actor.IsDeath || actor.IsRemoved || actor.IsEscape ||
                actor.Model == null || actor.IsAlly == target.IsAlly || target.BattleRecordKey != fight.Key ||
                !PartyCards.Managed(Combat.Identify(actor, cast), cue.Skill)) return;
            if (showingRoom != room || showingSession != cue.Session)
            {
                ClearClips();
                showingRoom = room;
                showingSession = cue.Session;
            }
            lastAttack = cue.Serial;
            cue.CatchUp(Clock());
            Vector3? from = null;
            var previous = playing.Find(s => s.Actor == actor);
            if (previous != null)
            {
                if (cue.Segment > 0) from = previous.End;
                previous.Dispose();
                playing.Remove(previous);
            }
            int film = -1;
            if (cue.Index)
            {
                if (!repertoire.TryGetValue(actor, out var moves)) repertoire[actor] = moves = new RienMoves();
                film = moves.Pick(cue.Weapon < 0 ? (cue.Skill - 886121) % 9 : cue.Weapon, cue.Segment, cue.Count);
            }
            var load = cue.Index ? indexPack : thumbPack;
            var pack = load?.Status == TaskStatus.RanToCompletion ? load.Result : null;
            if (pack == null) Warn("尚无本机分镜，先播放模型动作");
            if (cue.Index) StrikePack.Index = pack;
            var clip = new LocalStrike(cue, actor, target, fight, film, pack, from);
            playing.Add(clip);
            try { clip.Begin(); }
            catch (Exception e)
            {
                Warn("分镜回退攻击动作 " + e.GetType().Name);
                clip.Fallback();
            }
            if (pack == null || sounds.Count >= 6) return;
            try
            {
                string file = pack.Sound(cue.Index ? RienMoves.AudioId(film) : cue.Skill, cue.Index ? 0 : cue.Segment);
                if (file != null) sounds.Add(new StrikeSound(file, cue.Time + cue.Lead * .001));
            }
            catch (Exception e) { Warn("未读到招式音轨 " + e.GetType().Name); }
        }
    }

    // 素材包沿用 GameplayResources 的「名称、长度、内容」格式。按名称查找，绝不执行单机程序集。
    internal sealed class StrikePack
    {
        internal static volatile StrikePack Index;
        readonly string path, root;
        readonly Dictionary<string, (long start, int size)> files = new(StringComparer.Ordinal);
        readonly Dictionary<int, string[]> audio = new();
        internal readonly Dictionary<string, (string file, int x, int y)[]> Poses = new(StringComparer.Ordinal);
        internal readonly JArray Shots;
        internal static Task<StrikePack> Prepare(string name)
        {
            string source = RuntimeModLoader.LoadedMods.FirstOrDefault(m =>
                string.Equals(m.Id, "cupofchino." + name, StringComparison.OrdinalIgnoreCase)).SourcePath;
            if (string.IsNullOrEmpty(source)) return Task.FromResult<StrikePack>(null);
            return Task.Run(() =>
            {
                try { return new StrikePack(Directory.Exists(source) ? source : Path.GetDirectoryName(source), name); }
                catch { return null; }
            });
        }
        StrikePack(string folder, string name)
        {
            if (!File.Exists(Path.Combine(folder, name + ".assets"))) folder = Path.Combine(folder, "Bus");
            path = Path.Combine(folder, name + ".assets");
            root = Path.GetFullPath(Path.Combine(folder, "..", "resource"));
            using var reader = new BinaryReader(File.OpenRead(path));
            var stream = reader.BaseStream;
            while (stream.Position < stream.Length)
            {
                string key = reader.ReadString();
                int size = reader.ReadInt32();
                Wire.Check(files.Count < 20000 && key.Length <= 512 && size >= 0 && size <= stream.Length - stream.Position);
                files.Add(key, (stream.Position, size));
                stream.Seek(size, SeekOrigin.Current);
            }
            if (name == "RienPartner")
                Shots = JArray.Parse(System.Text.Encoding.UTF8.GetString(Read("Rien.Show.sequence.json")).TrimStart('\uFEFF'));
            else
            {
                var lucio = JObject.Parse(File.ReadAllText(Path.Combine(root, "lucio-shows.json")));
                Shots = (JArray)lucio["shows"];
                ReadPoses("valenna_test_model", null);
                ReadPoses("lucio_partner_model", lucio["poses"]);
            }
        }
        // 独立调查员可能尚未通过 AddPartnerClips 得到伙伴的出招表。
        // 只查其接待战包的角色配置和脚点，不往模型、配置表或角色档案中加动作。
        void ReadPoses(string model, JToken lucio)
        {
            try
            {
                string resources = Path.Combine(root, "..", "Project_Depersonal", "Assets", "Resources");
                string folder = Path.Combine(resources, "Texture", "Charator", model);
                string path = Path.Combine(resources, "Config", "Game", "RoleModel", model + ".txt");
                var clips = JObject.Parse(File.ReadAllText(path))["Data"]["value"]["AnimationList"];
                var pivots = lucio ?? JObject.Parse(File.ReadAllText(Path.Combine(folder, "pose-pivots.json")));
                foreach (var clip in clips)
                {
                    string key = (string)clip["Key"];
                    if (!key.StartsWith(lucio == null ? "valenna_" : "lucio_pose_", StringComparison.Ordinal)) continue;
                    var entries = new List<(string, int, int)>();
                    foreach (var frame in clip["SpriteDatas"])
                    {
                        string file = (string)frame["AnimSprite"]["Key"];
                        if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file) continue;
                        var point = pivots[lucio == null ? file + ".png" : file.Substring("lucio_pose_".Length)];
                        if (point == null) continue;
                        entries.Add((Path.Combine(folder, file + ".png"), lucio == null ? (int)point["x"] : (int)point[0],
                            lucio == null ? (int)point["y"] : (int)point[1]));
                    }
                    if (entries.Count != 0) Poses[key] = entries.ToArray();
                }
            }
            catch { /* 老角色包仍可播放模型自带动作。 */ }
        }
        internal byte[] Read(string key)
        {
            if (!files.TryGetValue(key, out var item) || item.size <= 0 || item.size > 8 * 1024 * 1024)
                throw new InvalidDataException(key);
            using var reader = new BinaryReader(File.OpenRead(path));
            reader.BaseStream.Position = item.start;
            var data = reader.ReadBytes(item.size);
            Wire.Check(data.Length == item.size);
            return data;
        }
        internal string Sound(int id, int segment)
        {
            if (!audio.TryGetValue(id, out var choices))
            {
                string json = Path.Combine(root, "skill-audio", id + ".json");
                if (!File.Exists(json) || new FileInfo(json).Length > 131072) return null;
                var cues = JObject.Parse(File.ReadAllText(json))["cues"];
                string folder = Path.GetFullPath(Path.Combine(root, "sound")) + Path.DirectorySeparatorChar;
                // 单选打击音效，跳过需整句播放的语音，路径只能来自本地角色包。
                choices = cues.Select(c => (string)c["file"]).Where(file => file != null &&
                    (file.StartsWith("04 战斗音效/") || file.StartsWith("05 战斗短音/") ||
                     file.StartsWith("Wiki音效/") || file.StartsWith("卢西奥/音效/")) &&
                    file.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase))
                    .Select(file => Path.GetFullPath(Path.Combine(folder, file)))
                    .Where(file => file.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && File.Exists(file))
                    .ToArray();
                audio.Add(id, choices);
            }
            return choices.Length == 0 ? null : choices[segment % choices.Length];
        }
    }

    // 仅在镜头中移动表现层。原角色的世界坐标、目标、碰撞及伤害均由游戏和房主保留。
    internal sealed class LocalStrike : IDisposable
    {
        readonly AttackCue cue;
        readonly BattleFightContent fight;
        readonly BattleRole target;
        readonly StrikePack pack;
        readonly int film;
        internal readonly BattleRole Actor;
        internal Vector3? End { get; private set; }
        readonly Vector3? previous;
        RoleModel model;
        SpriteRenderer original, image, slash, burst;
        Vector3 origin, aim, from, right, up;
        Quaternion rotation;
        bool hidden, tookBody, returning, fallback, switched;
        float height, direction, size = 1, angle, reach = .72f;
        string opening, pose, recover, effect, current;
        int slashFrame = -1, burstFrame = -1;
        Texture2D slashTex, burstTex, poseTex;
        Sprite localPose;
        (string file, int x, int y)[] localFrames;
        string frameFile;
        IFilm frames;
        readonly List<GameObject> nodes = new();
        internal LocalStrike(AttackCue packet, BattleRole actor, BattleRole victim,
            BattleFightContent combat, int clip, StrikePack assets, Vector3? start)
        {
            cue = packet;
            Actor = actor;
            target = victim;
            fight = combat;
            film = clip;
            pack = assets;
            previous = start;
        }
        internal SpriteRenderer Layer(int order)
        {
            var node = new GameObject("BusCoop.Strike");
            nodes.Add(node);
            node.layer = original.gameObject.layer;
            node.transform.rotation = rotation;
            var r = node.AddComponent<SpriteRenderer>();
            r.sortingLayerID = original.sortingLayerID;
            r.sortingOrder = Math.Min(32767, original.sortingOrder + order);
            return r;
        }
        static Vector3 Foot(SpriteRenderer r) => new Vector3(r.bounds.center.x, r.bounds.min.y, r.bounds.center.z);
        internal void Begin()
        {
            model = Actor.Model;
            original = model.SpriteRender;
            var victim = target.Model?.SpriteRender;
            if (original == null || original.sprite == null || original.forceRenderingOff || victim == null)
            {
                Fallback();
                return;
            }
            rotation = fight.Room.RoomEntity.Cam.transform.rotation;
            right = rotation * Vector3.right;
            up = rotation * Vector3.up;
            origin = Foot(original);
            from = previous ?? origin;
            aim = Foot(victim);
            direction = Vector3.Dot(aim - from, right) < 0 ? -1 : 1;
            height = Mathf.Max(.01f, original.bounds.size.y);
            hidden = original.forceRenderingOff;
            if (cue.Index && pack != null)
            {
                frames = Rien.CreateFilm(this, film, cue.Unmasked, original, height, direction);
                return;
            }
            if (cue.Index) { Fallback(); return; }
            if (cue.Skill < 885300)
            {
                var show = StrikeProfiles.Shows.First(s => s.Id == cue.Skill);
                int index = 0;
                var contact = show.Cues.Where(c => c.Damage).ElementAt(cue.Segment);
                while (show.Cues[index] != contact) index++;
                opening = index > 0 && !show.Cues[index - 1].Damage ?
                    StrikeProfiles.ActionPose(show.Cues[index - 1]) : StrikeProfiles.ApproachPose(show);
                pose = StrikeProfiles.ActionPose(contact);
                recover = StrikeProfiles.ReturnPose(show);
                size = contact.Scale;
                angle = (contact.SweepStyle ?? StrikeProfiles.Shape(contact.Beat)).Angle;
                effect = contact.Beat switch
                {
                    StrikeBeat.Muzzle or StrikeBeat.Volley => "shot_frame",
                    StrikeBeat.Thrust => contact.TwinThrust ? "twin_thrust_frame" : "pierce_frame",
                    _ => show.Charged ? "execution_slash" : "attack_slash"
                };
                if (contact.PassDistance > 0) reach = -.72f;
            }
            else
            {
                var show = pack?.Shots.FirstOrDefault(s => (int)s["id"] == cue.Skill);
                if (show != null)
                {
                    var contact = show["contacts"][cue.Segment];
                    var poses = show["poses"].Where(p => (int)p[0] <= (int)contact[0]).ToArray();
                    string PoseAt(int i) => i < 0 || (string)poses[i][1] == "move" ?
                        "move" : "lucio_pose_" + (string)poses[i][1];
                    opening = PoseAt(poses.Length - 2);
                    pose = PoseAt(poses.Length - 1);
                    size = (float)contact[1];
                    angle = (float)contact[2];
                    if (poses.Last().Count() > 2 && (int)poses.Last()[2] < 0) reach = -.66f;
                }
                effect = "lucio_blade";
                recover = "move";
            }
            image = Layer(2);
            image.sharedMaterial = original.sharedMaterial;
            image.color = original.color;
            image.transform.localScale = original.transform.lossyScale;
            image.flipX = Vector3.Dot(original.transform.TransformVector(Vector3.right), right * direction) > 0;
            image.flipY = original.flipY;
            Pose(opening, "move");
            if (pack != null)
            {
                slash = Layer(4);
                if (cue.Hit) burst = Layer(6);
            }
        }
        void Pose(string key, string backup)
        {
            localFrames = null;
            if (!fallback && image != null && !string.IsNullOrEmpty(key) && pack != null &&
                model.SpriteAnim?.CheckExitAnim(key) != true && pack.Poses.TryGetValue(key, out localFrames))
                return;
            string use = !string.IsNullOrEmpty(key) && model.SpriteAnim?.CheckExitAnim(key) == true ? key : backup;
            if (model.SpriteAnim?.CheckExitAnim(use) != true)
            {
                if (backup == "attack") model.PlayModelAnimLocal("Attack", 0);
                return;
            }
            model.PlaySpriteAnimLocal(use, 1.25f);
            current = use;
        }
        Sprite LocalPose(float t)
        {
            if (localFrames == null) return original.sprite;
            var frame = localFrames[Mathf.Clamp((int)(localFrames.Length * t), 0, localFrames.Length - 1)];
            if (localPose != null && frameFile == frame.file) return localPose;
            if (poseTex == null) poseTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(poseTex, File.ReadAllBytes(frame.file), false)) return original.sprite;
            if (localPose != null) Object.Destroy(localPose);
            var pivot = new Vector2((float)frame.x / poseTex.width, 1 - (float)frame.y / poseTex.height);
            localPose = Sprite.Create(poseTex, new Rect(0, 0, poseTex.width, poseTex.height),
                pivot, 550f, 0, SpriteMeshType.FullRect);
            frameFile = frame.file;
            return localPose;
        }
        internal void Fallback()
        {
            ReleaseVisuals();
            fallback = true;
            if (model != null) Pose(cue.Unmasked ? "open_attack" : "attack", "attack");
        }
        void Paint(SpriteRenderer layer, ref Texture2D texture, ref int frame, string name, int next,
            Vector3 center, float span, float tilt)
        {
            if (layer == null || next < 0 || next == frame) return;
            frame = next;
            if (next >= 6) { layer.enabled = false; return; }
            try
            {
                var data = pack.Read("ValennaBattle.Art.valenna_" + name + "_" + next.ToString("D2") + ".png");
                if (texture == null) texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(texture, data, false)) return;
                if (layer.sprite != null) Object.Destroy(layer.sprite);
                layer.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), texture.width / span, 0, SpriteMeshType.FullRect);
                layer.flipX = direction < 0;
                layer.transform.rotation = rotation * Quaternion.Euler(0, 0, direction * tilt);
                layer.transform.position = center;
                layer.color = new Color(1, 1, 1, next < 4 ? 1 : (6 - next) / 3f);
            }
            catch { layer.enabled = false; }
        }
        internal bool Draw(double now)
        {
            float elapsed = Mathf.Max(0, (float)(now - cue.Time));
            float lead = cue.Lead * .001f, tail = elapsed - lead;
            if (model == null || Actor.Model != model || Actor.IsDeath || Actor.IsEscape || Actor.IsRemoved ||
                fight.Round != cue.Round || tail >= .24f) return false;
            if (fallback || original == null) return true;
            float t = Mathf.Clamp01(elapsed / lead);
            float returnHome = Mathf.SmoothStep(0, 1, (tail - .075f) / .165f);
            if (frames != null)
            {
                try { End = frames.Draw(t, tail, returnHome, origin, from, aim, right, up); }
                catch { Fallback(); return true; }
            }
            else
            {
                if (t >= .58f && !switched) { Pose(pose, "attack"); switched = true; }
                if (tail >= .11f && !returning) { Pose(recover, "move"); returning = true; }
                var strike = aim - right * (height * direction * reach);
                var start = from - right * (height * direction * .11f * Mathf.Sin(t * Mathf.PI));
                var foot = Vector3.Lerp(start, strike, Mathf.SmoothStep(0, 1, (t - .1f) / .9f));
                End = Vector3.Lerp(foot, origin, returnHome);
                try
                {
                    image.sprite = LocalPose(returning ? (tail - .11f) / .13f :
                        switched ? (t - .58f) / .42f : t / .58f);
                }
                catch { Fallback(); return true; }
                image.transform.position = End.Value + original.transform.position - origin;
                var center = aim + up * (height * .52f);
                Paint(slash, ref slashTex, ref slashFrame, effect, Mathf.FloorToInt((tail + .095f) * 30),
                    center - right * (direction * height * .25f), height * size * 2.2f, angle);
                Paint(burst, ref burstTex, ref burstFrame, "impact_frame", Mathf.FloorToInt(tail * 30),
                    center, height * size, -angle * .3f);
            }
            original.forceRenderingOff = true;
            tookBody = true;
            return true;
        }
        void ReleaseVisuals()
        {
            if (tookBody && original != null) original.forceRenderingOff = hidden;
            tookBody = false;
            frames?.Dispose();
            frames = null;
            if (slash != null && slash.sprite != null) Object.Destroy(slash.sprite);
            if (burst != null && burst.sprite != null) Object.Destroy(burst.sprite);
            if (slashTex != null) Object.Destroy(slashTex);
            if (burstTex != null) Object.Destroy(burstTex);
            if (localPose != null) Object.Destroy(localPose);
            if (poseTex != null) Object.Destroy(poseTex);
            foreach (var node in nodes)
                if (node != null) { node.SetActive(false); Object.Destroy(node); }
            nodes.Clear();
        }
        public void Dispose()
        {
            try
            {
                ReleaseVisuals();
                if (current != null && model != null && Actor.Model == model && !Actor.IsDeath && !Actor.IsEscape &&
                    !Actor.IsRemoved && model.SpriteAnim?.CurrentPlayAnimKey == current)
                    Pose(cue.Unmasked ? "open_battle_idle" : "battle_idle", "idle");
            }
            catch { /* 退场销毁中的模型不再切姿。 */ }
        }
    }
    internal interface IFilm : IDisposable
    {
        Vector3 Draw(float progress, float tail, float retreat, Vector3 home, Vector3 from, Vector3 target,
            Vector3 right, Vector3 up);
    }

    internal sealed class StrikeSound : IDisposable
    {
        readonly double at;
        UnityWebRequest request;
        AudioSource source;
        AudioClip clip;
        internal StrikeSound(string file, double time)
        {
            at = time;
            request = UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri, AudioType.OGGVORBIS);
            try { request.SendWebRequest(); }
            catch { Dispose(); throw; }
        }
        internal bool Tick(double now)
        {
            if (now > at + 3) return false;
            if (request == null) return source != null && source.isPlaying;
            if (now > at + .15) return false;
            if (now < at - .065 || !request.isDone) return true;
            if (request.result != UnityWebRequest.Result.Success) return false;
            clip = DownloadHandlerAudioClip.GetContent(request);
            request.Dispose();
            request = null;
            if (clip == null) return false;
            source = new GameObject("BusCoop.StrikeSound").AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            if (PrefabSingleton<AudioManager>.HasInstance &&
                PrefabSingleton<AudioManager>.Instance.MixerGroups?.Length > 1)
                source.outputAudioMixerGroup = PrefabSingleton<AudioManager>.Instance.MixerGroups[1];
            source.clip = clip;
            source.volume = .72f;
            source.Play();
            return true;
        }
        public void Dispose()
        {
            request?.Dispose();
            request = null;
            if (source != null) Object.Destroy(source.gameObject);
            if (clip != null) Object.Destroy(clip);
        }
    }
}
