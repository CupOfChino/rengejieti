using System;

namespace BusCoop
{
    // 瞬时表现不放进持久快照。每一个命中段（含协攻、重放）有自己的序号。
    internal sealed class AttackCue
    {
        internal const string Channel = "strike";
        internal const int Limit = 672;
        internal Guid Session;
        internal string Battle, Actor, Target;
        internal int Serial, Round, Skill, Segment, Count, Weapon;
        internal bool Hit, Unmasked;
        internal double Time;
        internal bool Index => Skill >= 886121;
        internal int Lead => (Index ? Count >= 9 ? 210 : 285 : Skill == 885129 ? 290 : 220) +
            (Segment == 0 ? 105 : 0);

        internal bool Accepts(Guid session, int round, int lastSerial, double clock) =>
            Session == session && Round == round && Serial > lastSerial &&
            clock - Time >= -.5 && clock - Time < Lead / 1000d + .60;

        // 仅修正本机画面起点，给延迟到达的段落留一段可见前摇。过期、换场和重连仍不补播。
        internal void CatchUp(double clock) => Time = Math.Max(Time, clock - Lead / 1000d + .095);

        void Validate()
        {
            Wire.Check(Session != Guid.Empty && Round >= 0 && Serial > 0 && Actor != Target &&
                Time >= 0 && !double.IsInfinity(Time) && Segment >= 0 && Segment < Count);
            int expected = Skill switch
            {
                >= 886121 and <= 886129 => 2 + RienPartner.Rules.Tier(Skill),
                >= 886130 and <= 886132 => 9,
                885121 or 885124 or 885125 or 885301 => 2,
                885126 or 885127 or 885302 or 885303 => 3,
                885128 or 885304 => 4, 885129 => 5, _ => 0
            };
            Wire.Check(expected > 0 && Count == (Hit ? expected : 1) &&
                (Index && Hit ? Weapon is >= 0 and < 9 : Weapon == -1) && (Index || !Unmasked));
        }
        internal byte[] Encode()
        {
            Validate();
            return Wire.Write(w =>
            {
                w.Write(Wire.Version);
                w.Write(Session.ToByteArray());
                Wire.Key(w, Battle);
                Wire.Key(w, Actor);
                Wire.Key(w, Target);
                w.Write(Serial);
                w.Write(Round);
                w.Write(Skill);
                w.Write((byte)Segment);
                w.Write((byte)Count);
                w.Write((sbyte)Weapon);
                w.Write((byte)((Hit ? 1 : 0) | (Unmasked ? 2 : 0)));
                w.Write(Time);
            });
        }
        internal static AttackCue Decode(byte[] bytes) => Wire.Read(bytes, r =>
        {
            Wire.Check(bytes.Length <= Limit && r.ReadByte() == Wire.Version);
            var cue = new AttackCue
            {
                Session = new Guid(Wire.Take(r, 16)),
                Battle = Wire.Key(r), Actor = Wire.Key(r), Target = Wire.Key(r),
                Serial = r.ReadInt32(), Round = r.ReadInt32(), Skill = r.ReadInt32(),
                Segment = r.ReadByte(), Count = r.ReadByte(), Weapon = r.ReadSByte()
            };
            byte flags = r.ReadByte();
            Wire.Check(flags <= 3);
            cue.Hit = (flags & 1) != 0;
            cue.Unmasked = (flags & 2) != 0;
            cue.Time = r.ReadDouble();
            cue.Validate();
            return cue;
        });
    }
}
