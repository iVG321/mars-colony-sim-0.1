using MarsColony.Snapshot;
using MarsColony.View.Models;

namespace MarsColony.View;

/// <summary>
/// Which clip each colonist is in, how far into it, and what they are coming from. Everybody has two clips and a number from 0 to 1 between
/// them, so a change of mind is always a change of posture over a fraction of a second. Which clip comes next is data/motions.json's. View only,
/// by Index; it stands still with the game.
/// </summary>
public sealed class Acting
{
    struct Player
    {
        public Clip? From, To;
        public float FromS, ToS, Over, FadeS, LeftS, Look, AwhileS;   // times into the clips (s, at the clip's own pace), how far over they are, how long this act still lasts
        public ActRule? Rule;
        public int Act;
        public uint Dice;
        public Key Key;
    }
    readonly record struct Key(CrewDoing Doing, IndoorSpot? Spot, bool Outside, bool Carrying, bool Loading, string? At);

    Player[] _players = Array.Empty<Player>();
    /// <summary>Seconds of the game going, for whoever is not on foot (a driver).</summary>
    public static float Clock { get; private set; }
    public static void Tick(float dt) => Clock = (Clock + dt) % 3600;

    static Motions Book => Motions.Book;

    static readonly Dictionary<string, string> s_kinds = new(StringComparer.Ordinal);
    /// <summary>On a layout change: which building is of which kind, for acts that belong to a kind of room.</summary>
    public static void Kinds(ColonySnapshot s) { s_kinds.Clear(); foreach (var b in s.Buildings) s_kinds[b.Id] = b.Kind; }

    public void Hold(int crew)
    {
        int had = _players.Length;
        if (had == crew) return;
        Array.Resize(ref _players, crew);
        for (int i = had; i < crew; i++) _players[i] = new Player { Dice = (uint)i * 2654435761u + 77, Act = -1, Over = 1 };
    }

    static float Roll(ref uint dice) { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; return (dice & 0xFFFFFF) / 16777216f; }

    /// <summary>How somebody walks who is outside or not, with something in their hands or not.</summary>
    public static WalkStyle Style(bool outside, bool carrying)
    {
        var own = Book.Walks[^1];
        foreach (var w in Book.Walks) if ((w.Outside ?? outside) == outside && (w.Carrying ?? carrying) == carrying) { own = w; break; }
        return Fast ? own.Fast ?? own : own;
    }

    /// <summary>What they carry is in their arms at sim time t. The sim hands it over when they start loading; until the last moments of that
    /// they are at the straps with empty hands.</summary>
    public static bool Holds(CrewMemberSnap c, double t) => c.CarryKg > 0 && !(t < c.LoadedS - Book.LiftS);

    /// <summary>The game runs fast: they take the walks' long steps.</summary>
    public static bool Fast;

    static bool Seated(IndoorSpot? s) => s is IndoorSpot.Chair or IndoorSpot.Desk;

    static ActRule RuleOf(in Key k)
    {
        string? kind = k.At != null && s_kinds.TryGetValue(k.At, out var v) ? v : k.At;
        foreach (var r in Book.Acts)
            if ((r.Doing == null || r.Doing.Contains(k.Doing)) && (r.Seated ?? Seated(k.Spot)) == Seated(k.Spot) && (r.Spot ?? k.Spot) == k.Spot && (r.Outside ?? k.Outside) == k.Outside && (r.Carrying ?? k.Carrying) == k.Carrying && (r.Loading ?? k.Loading) == k.Loading
                && (r.At == null || kind != null && r.At.Contains(kind))) return r;
        return Book.Acts[^1];
    }

    static int Draw(ActRule rule, int not, ref uint dice)
    {
        if (rule.Do.Length == 1) return 0;
        float all = 0;
        for (int k = 0; k < rule.Do.Length; k++) if (k != not) all += rule.Do[k].Weight;
        float at = Roll(ref dice) * all;
        int pick = -1;
        for (int k = 0; k < rule.Do.Length; k++) { if (k == not) continue; pick = k; if ((at -= rule.Do[k].Weight) < 0) break; }
        return pick;
    }

    /// <summary>A frame for colonist c. walk: the way they are walking (null: they stand or sit), and turn how far through its two steps (0 to 1). holds: they have a load in their arms (Holds). spot: the place they have in the room. must: this clip and no other. dt: the game's time (s), 0 on pause.</summary>
    public void Step(CrewMemberSnap c, bool holds, WalkStyle? walk, float turn, IndoorSpot? spot, float dt, Clip? must = null)
    {
        if ((uint)c.Index >= (uint)_players.Length) return;
        ref var p = ref _players[c.Index];
        dt *= 1 + Book.PaceSpread * (2 * (c.Index * 0.618034f % 1) - 1);   // no two people work at quite the same pace (a walk goes by the ground covered)
        bool fresh = p.To == null;
        Clip want; float fade = Book.FadeS;
        if (walk != null || must != null) { want = walk?.Clip ?? must!; p.Rule = null; }
        else
        {
            var key = new Key(c.Doing, spot, c.Outside, holds, c.CarryKg > 0 && !holds, c.Scoops ? "scoop" : c.Outside && c.SurveyShare >= 0 ? "ice" : c.AtId);
            if (p.Rule == null || key != p.Key)
            {
                p.Key = key;
                var rule = RuleOf(key);
                if (rule != p.Rule) { p.Rule = rule; p.Act = -1; p.LeftS = 0; }
            }
            p.LeftS -= dt;
            if (p.Act < 0 || p.LeftS <= 0)
            {
                int was = p.Act;
                if (was < 0 || p.Rule!.Do.Length > 1) p.Act = Draw(p.Rule!, was, ref p.Dice);
                var next = p.Rule!.Do[p.Act];
                p.LeftS = next.Clip.Once ? Mathf.Max(0.05f, next.Clip.LongS - next.FadeS) : Mathf.Lerp(next.FromS, next.ToS, Roll(ref p.Dice));
                if (fresh) p.LeftS *= Roll(ref p.Dice);
            }
            var act = p.Rule!.Do[p.Act];
            want = act.Clip; fade = act.FadeS;
        }
        if (fresh)
        {
            // somebody we have not seen before is in the middle of it, not at its start
            p.From = p.To = want; p.Over = 1; p.ToS = want.Name == "dead" ? want.LongS : want.Once ? Mathf.Max(0, want.LongS - fade - p.LeftS) : want.LongS * Roll(ref p.Dice);
        }
        else if (want != p.To && p.Over >= 1)
        {
            p.From = p.To; p.FromS = p.ToS; p.To = want; p.Over = 0; p.FadeS = fade;
            p.ToS = want.Once ? 0 : want.LongS * Roll(ref p.Dice);
        }
        else if (want == p.From && want != p.To)
        {
            // back to what they came from before they had left it
            (p.From, p.To) = (p.To, p.From); (p.FromS, p.ToS) = (p.ToS, p.FromS); p.Over = 1 - p.Over;
        }
        if (p.Over < 1) p.Over = dt <= 0 ? p.Over : Mathf.Min(1, p.Over + dt / Mathf.Max(0.01f, p.FadeS) * (want == p.To ? 1 : HurryFade));   // wanted elsewhere already (waking into a walk): get this fade over with
        p.FromS += dt; p.ToS += dt;
        if (walk != null && p.To == walk.Clip) p.ToS = turn * p.To.LongS;
        else if (walk != null && p.From == walk.Clip) p.FromS = turn * p.From.LongS;

        float look = 0;
        if (p.To!.Look && walk == null)
        {
            float mine = (c.Index % 61) * 5.1f, t = p.AwhileS += dt;
            look = Mathf.SmoothStep(-0.4f, 0.4f, Mathf.Sin(t * 0.43f + mine)) - Mathf.SmoothStep(-0.3f, 0.3f, Mathf.Sin(t * 0.27f + mine + 2));
        }
        p.Look = Mathf.MoveToward(p.Look, look * MostLookTurns, dt * LookTurnsS);
    }
    const float HurryFade = 4;
    const float MostLookTurns = 0.11f, LookTurnsS = 0.45f;   // shares of a whole turn

    /// <summary>How colonist i lies, for the blanket over them: 0 on their back, 1 or -1 on one side or the other, and between them while they turn over.</summary>
    public float Side(int i)
    {
        if ((uint)i >= (uint)_players.Length || _players[i].To is not { } to) return 0;
        ref var p = ref _players[i];
        return Mathf.Lerp(-Mathf.Sign(p.From!.Turn), -Mathf.Sign(to.Turn), Mathf.SmoothStep(0, 1, p.Over));
    }

    /// <summary>What the shader wants for colonist i: the two rows, how far over, and the tool and the look in one number.</summary>
    public void Write(int i, float[] buf, int o)
    {
        ref var p = ref _players[i];
        if (p.To == null) { p.From = p.To = Book.Stand; p.Over = 1; }
        buf[o + 15] = Held(p.Over < 0.5f ? p.From! : p.To!, p.Look);
        buf[o + 16] = Row(p.From!, p.FromS); buf[o + 17] = Row(p.To!, p.ToS); buf[o + 18] = Mathf.SmoothStep(0, 1, p.Over);
    }
    static float Held(Clip clip, float look) => 1 + (int)clip.Tool + Mathf.PosMod(look, 1f) * 0.9999f;

    /// <summary>The row of the picture a clip is at after s seconds.</summary>
    public static float Row(Clip c, float s)
    {
        float f = s / c.LongS * (c.Frames - 1);
        return c.Row + (c.Once ? Mathf.Clamp(f, 0, c.Frames - 1) : Mathf.PosMod(f, c.Frames - 1));
    }

    /// <summary>The clip colonist i is in for the most part, and between their hands in the figure's space (the tool's hand, if they hold one).</summary>
    public (Clip Clip, Vector3 Grip) Hands(int i, bool suit)
    {
        if ((uint)i >= (uint)_players.Length || _players[i].To == null) return (Book.Stand, Book.Stand.Grip[suit ? 0 : 1][0]);
        ref var p = ref _players[i];
        Vector3 At(Clip c, float s) => c.Grip[suit ? 0 : 1][Mathf.Clamp((int)(Row(c, s) - c.Row + 0.5f), 0, c.Frames - 1)];
        return (p.Over < 0.5f ? p.From! : p.To!, At(p.From!, p.FromS).Lerp(At(p.To!, p.ToS), Mathf.SmoothStep(0, 1, p.Over)));
    }
}
