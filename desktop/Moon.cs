// Catnap Roundup: moon shards and the moon bonus round.
// Shards (little moon rocks) pop up at random spots during a level and fade if nobody
// walks over them. Collect ten and the next cleared level blasts everyone off to the moon:
// one shared clock, no way to lose, floaty low-gravity cats, and astronaut suits all round.
//
// Points: a cat is worth 10 plus the seconds left on its timer, a shard 25, and a moon cat 100.
// Tucking in every moon cat early also pays 20 a second for the time left. Points earned in a
// level only count once it is cleared. Mars rocks, the Mars round and golden cats are in Mars.cs.

using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace CatnapRoundup;

class Shard { public float X, Y, Life, Age, Phase; public bool Mars; }     // Mars: a mars rock (Mars.cs)

static partial class Game
{
    const int ShardGoal = 10;
    const float ShardLife = 7f, BonusTime = 30f;
    static int shards;                                      // kept across levels and retries in a run
    static bool bonus;                                      // true while the moon round is being played
    static float bonusT, shardSpawnT;
    static readonly List<Shard> shardList = new();
    static Sound sShard;
    static readonly Obstacle Lander = new(610, 300, 44), MoonBoulder = new(300, 440, 32), Flag = new(800, 420, 9);

    const int CatPts = 10, ShardPts = 25, MoonCatPts = 100, MoonSecondPts = 20;
    // score: banked over the run. roundPts: earned so far this level. earned: what the last level paid.
    static readonly int[] score = new int[3], roundPts = new int[3], earned = new int[3];
    static int bestScore;                                   // best single-player score, kept in best.txt

    static void AddPoints(Player p, int pts, float x, float y)
    {
        roundPts[p.Id] += pts;
        floats.Add(new FloatText { X = x, Y = y, Text = $"+{pts}", Life = 1.3f });
    }

    // Called when a level (or the moon round) is cleared.
    static void BankPoints()
    {
        int extra = bonus && !mars && cats.All(c => c.State != CatState.Free) ? (int)MathF.Ceiling(bonusT) * MoonSecondPts : 0;
        for (int i = 0; i < players.Count; i++)
        {
            earned[i] = roundPts[i] + extra;
            score[i] += earned[i];
            roundPts[i] = 0;
        }
        if (!multiplayer && score[0] > bestScore) { bestScore = score[0]; SaveBest(); }
    }

    static void SaveBest()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BestPath)!);
            File.WriteAllText(BestPath, $"{bests[0]} {bests[1]} {bestScore}");
        }
        catch { /* bests just won't persist */ }
    }

    static bool MoonReady => shards >= ShardGoal && level < MaxLevel;

    // The moon goes first if both trips are ready; the other one follows straight after.
    static (string label, Action act, bool enabled) NextButton()
    {
        if (MoonReady) return ("Moon bonus!", () => StartBonus(false), true);
        if (MarsReady) return ("Mars bonus!", () => StartBonus(true), true);
        return (NextLabel(), () => StartLevel(level + 1), true);
    }

    static void StartBonus(bool toMars)
    {
        bonus = true; mars = toMars;
        if (mars) rocks = 0; else shards = 0;
        SetupLevel(level);
        phase = Phase.Play;
        overlayVisible = false;
        bannerText = mars ? "Mars Bonus" : "Moon Bonus";
        bannerSub = mars ? "The lower a cat's timer, the more it pays. Don't let it hit zero!" : $"Every space cat is worth {MoonCatPts} points!";
        bannerT = mars ? 3.6f : 2.6f;
    }

    static void ShowBonusResult()
    {
        int n = players.Count, caught = cats.Count(c => c.State != CatState.Free), total = CatTotal;
        string world = mars ? "Mars" : "moon", World = mars ? "Mars" : "Moon";
        string title = caught == total ? $"Every {world} cat tucked in!" : $"{World} bonus over";
        string text;
        if (multiplayer)
        {
            string Tally(int[] v) => string.Join(", ", Enumerable.Range(0, n).Select(i => $"{names[i]} {v[i]}"));
            for (int i = 0; i < n; i++) totalCats[i] += roundCats[i];
            int top = roundCats.Take(n).Max();
            var leaders = Enumerable.Range(0, n).Where(i => roundCats[i] == top).ToList();
            if (leaders.Count == 1 && top > 0)
            {
                roundsWon[leaders[0]]++;
                title = $"{names[leaders[0]]} wins the {world} bonus";
            }
            text = $"{World} points: {Tally(earned)}. Rounds won so far: {Tally(roundsWon)}. Points: {Tally(score)}.";
        }
        else text = $"You tucked in {caught} of {total} {world} cats for {earned[0]} points"
            + (!mars && caught == total ? ", time bonus included" : "") + $". Score: {score[0]}. "
            + (mars ? $"Find {RockGoal} more mars rocks to come back." : $"Find {ShardGoal} more moon shards to come back.");
        ShowOverlay(title, text, NextButton(), ("Menu", ShowMenu, true));
    }

    // ---------- shards ----------
    static void UpdateShards(float dt)
    {
        if (bonus) return;
        foreach (var s in shardList) { s.Life -= dt; s.Age += dt; }
        shardList.RemoveAll(s => s.Life <= 0);

        for (int i = shardList.Count - 1; i >= 0; i--)
        {
            var s = shardList[i];
            var by = players.FirstOrDefault(p => Dist(p.X, p.Y, s.X, s.Y) < 30);
            if (by == null) continue;
            int pts = s.Mars ? RockPts : ShardPts;
            roundPts[by.Id] += pts;
            shardList.RemoveAt(i);
            string msg;
            if (s.Mars)
            {
                rocks = Math.Min(RockGoal, rocks + 1);
                msg = rocks < RockGoal ? $"mars rock {rocks}/{RockGoal}" : level < MaxLevel ? "mars bonus ready!" : $"all {RockGoal} rocks!";
            }
            else
            {
                shards = Math.Min(ShardGoal, shards + 1);
                msg = shards < ShardGoal ? $"moon shard {shards}/{ShardGoal}" : level < MaxLevel ? "moon bonus ready!" : $"all {ShardGoal} shards!";
            }
            for (int k = 0; k < 7; k++)
                particles.Add(new Particle { X = s.X + Rand(-12, 12), Y = s.Y - Rand(0, 20), Vx = Rand(-80, 80), Vy = Rand(-100, -20), Life = 0.9f, Star = true });
            floats.Add(new FloatText { X = s.X, Y = s.Y - 40, Text = msg + $"  +{pts}", Life = 1.5f });
            Play(sShard);
        }
        if (shards >= ShardGoal) shardList.RemoveAll(s => !s.Mars);
        if (rocks >= RockGoal) shardList.RemoveAll(s => s.Mars);
        SpawnPickup(dt, false);
        SpawnPickup(dt, true);
    }

    // Shards and mars rocks each keep their own spawn clock, with at most two of a kind on the floor.
    static void SpawnPickup(float dt, bool isMars)
    {
        if (isMars ? rocks >= RockGoal : shards >= ShardGoal) return;
        ref float t = ref (isMars ? ref rockSpawnT : ref shardSpawnT);
        t -= dt;
        if (t > 0 || shardList.Count(s => s.Mars == isMars) >= 2) return;
        t = isMars ? Rand(3f, 6f) : Rand(4f, 7f);
        for (int tries = 0; tries < 40; tries++)
        {
            float x = Rand(BL + 30, BR - 30), y = Rand(BT + 30, BB - 30);
            if (Obstacles.Any(o => Dist(x, y, o.X, o.Y) < o.R + 22)) continue;
            if (players.Any(p => Dist(x, y, p.X, p.Y) < 130)) continue;
            if (shardList.Any(s => Dist(x, y, s.X, s.Y) < 50)) continue;
            shardList.Add(new Shard { X = x, Y = y, Life = ShardLife, Phase = Rand(0, 6), Mars = isMars });
            break;
        }
    }

    // A lumpy little moon rock centred on (x, y); rusty red when it is a mars rock.
    static void MoonRock(float x, float y, float s, float a, bool red = false)
    {
        Color line = Fade(LineCol, a), body = Fade(C(red ? "#d9765a" : "#dcd9d2"), a), lite = Fade(C(red ? "#f0a184" : "#f4f1e8"), a), dark = Fade(C(red ? "#ab4f3a" : "#b5b0aa"), a);
        (float dx, float dy, float rx, float ry, float rot)[] lumps = { (0, 0, 11, 8.5f, -12), (-6, 2.5f, 7, 6, 20), (6.5f, -2, 7, 6.5f, 10) };
        foreach (var l in lumps) Ell(x + l.dx * s, y + l.dy * s, l.rx * s + LW, l.ry * s + LW, line, l.rot);
        foreach (var l in lumps) Ell(x + l.dx * s, y + l.dy * s, l.rx * s, l.ry * s, body, l.rot);
        Ell(x - 3 * s, y - 3.5f * s, 6.5f * s, 3.2f * s, lite, -12);
        Ell(x + 4.5f * s, y + 1 * s, 2.7f * s, 2.1f * s, dark);
        Ell(x - 6 * s, y + 3.5f * s, 1.8f * s, 1.4f * s, dark);
        Ell(x + 0.5f * s, y - 4.5f * s, 1.4f * s, 1.1f * s, dark);
    }

    static void DrawShard(Shard s)
    {
        float pop = MathF.Min(1, s.Age * 5);
        float a = s.Life < 2 ? 0.35f + 0.65f * MathF.Abs(Sin(s.Life * 9)) : 1;      // blinks before it fades
        float y = s.Y - 6 + Sin(clock * 3 + s.Phase) * 3;
        Ell(s.X, s.Y + 12, 13 * pop, 4 * pop, Shadow(0.16f * a));
        Glow(s.X, y, 34, C(s.Mars ? "#ffc9a0" : "#fff3c4"), a * (0.5f + 0.12f * Sin(clock * 4 + s.Phase)));
        MoonRock(s.X, y, pop, a, s.Mars);
        float tw = 0.5f + 0.5f * Sin(clock * 5 + s.Phase);
        DrawStar(s.X + 13, y - 11, 0.9f * tw * pop, Fade(C("#fff6cf"), a));
        DrawStar(s.X - 14, y + 4, 0.6f * (1 - tw) * pop, Fade(C("#fff6cf"), a));
    }

    // Glass bubble helmet, centred on the head.
    static void Helmet(float x, float y, float r)
    {
        Ell(x, y, r, r, Fade(C("#cfeaff"), 0.16f));
        DrawRing(V(x, y), r + 1.2f, r + 2.8f, 0, 360, 48, Fade(LineCol, 0.6f));
        DrawRing(V(x, y), r - 1.2f, r + 1.2f, 0, 360, 48, Fade(C("#f2f8ff"), 0.92f));
        Arc(x, y, r - 5.5f, 195, 250, 2.6f, Fade(Color.White, 0.75f));
    }

    // =====================================================================
    // The Moon (bonus round): regolith, craters, a cat-eared lander, the Earth overhead
    // =====================================================================
    static void DrawMoon()
    {
        Color ground = C("#c6c3d0");
        NightSky(WallH + 8, C("#0c0e24"), C("#1d2048"), 64);

        // the Earth and a ringed planet
        Glow(210, 50, 62, C("#8fc4ff"), 0.35f);
        Ell(210, 50, 27, 27, C("#4f8fd6"));
        Ell(201, 42, 11, 7, C("#7fc48a"), -24); Ell(218, 58, 9, 5.5f, C("#7fc48a"), 18); Ell(222, 40, 5, 3.5f, C("#7fc48a"), 40);
        Ell(206, 56, 12, 2.6f, Fade(Color.White, 0.6f), -8); Ell(216, 34, 9, 2.2f, Fade(Color.White, 0.6f), 10);
        Ell(772, 40, 9, 9, C("#f2c98a"));
        EllLine(772, 40, 17, 4.5f, 2, C("#f7e3a1"));

        // rolling horizon
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 6; i++)
            {
                float hx = 40 + i * 190 + Hash(i, 31) * 60, rx = 130 + Hash(i, 32) * 60, ry = 14 + Hash(i, 33) * 14;
                if (pass == 0) Ell(hx, WallH + 8, rx + LW, ry + LW, LineCol);
                else Ell(hx, WallH + 8, rx, ry, ground);
            }
        DrawRectangleGradientV(0, (int)WallH + 6, (int)W, (int)(H - WallH), ground, C("#a3a0b4"));

        // craters and pebbles
        (float x, float y, float r)[] craters =
        {
            (460, 368, 62), (790, 500, 44), (212, 318, 30), (826, 226, 36), (430, 548, 26), (706, 176, 22),
            (110, 520, 34), (560, 200, 18), (330, 190, 24), (640, 470, 20)
        };
        foreach (var c in craters)
        {
            float ry = c.r * 0.42f;
            Ell(c.x, c.y - 2.5f, c.r + 4, ry + 2.5f, C("#d6d3de"));
            Ell(c.x, c.y, c.r, ry, C("#9895a9"));
            Ell(c.x, c.y + ry * 0.22f, c.r * 0.84f, ry * 0.72f, C("#8a879c"));
        }
        for (int i = 0; i < 46; i++)
        {
            float px = Hash(i, 41) * W, py = WallH + 24 + Hash(i, 42) * (H - WallH - 34);
            Ell(px, py, 2 + Hash(i, 43) * 2.5f, 1.2f + Hash(i, 43) * 1.3f, i % 3 == 0 ? C("#d6d3de") : C("#9a97ab"));
        }
        // paw prints across the dust
        for (int i = 0; i < 7; i++)
            Paw(250 + i * 46, 268 + Sin(i * 0.9f) * 10 + (i % 2) * 12, 0.75f, Fade(C("#8a879c"), 0.55f));
    }

    static void DrawLander()
    {
        float x = Lander.X, y = Lander.Y;
        Color gold = C("#e8c36a"), goldD = C("#cfa650"), hull = C("#eef0f5");
        Ell(x, y + 28, 58, 14, Shadow(0.18f));
        foreach (int side in new[] { -1, 1 })
        {
            Line(x + side * 22, y + 6, x + side * 42, y + 26, 4.5f, LineCol);
            Line(x + side * 22, y + 6, x + side * 42, y + 26, 1.8f, C("#c9ccd6"));
            EllO(x + side * 43, y + 28, 9, 3.8f, gold);
        }
        Tri(V(x - 9, y + 12), V(x + 9, y + 12), V(x, y + 24), LineCol, LW);
        Tri(V(x - 9, y + 12), V(x + 9, y + 12), V(x, y + 24), C("#8d909c"));
        RRectO(x - 30, y - 20, 60, 34, 8, gold);
        for (int i = 0; i < 4; i++) DrawLineEx(V(x - 20 + i * 13, y - 18), V(x - 24 + i * 13, y + 12), 1.4f, goldD);
        // cabin with cat ears
        Vector2 la = V(x - 21, y - 44), lb = V(x - 17, y - 63), lc = V(x - 5, y - 53);
        Vector2 ra = V(x + 21, y - 44), rb = V(x + 17, y - 63), rc = V(x + 5, y - 53);
        Tri(la, lb, lc, LineCol, LW); Tri(ra, rb, rc, LineCol, LW);
        Ell(x, y - 36, 25 + LW, 20 + LW, LineCol);
        Tri(la, lb, lc, hull); Tri(ra, rb, rc, hull);
        Ell(x, y - 36, 25, 20, hull);
        EllO(x, y - 36, 10.5f, 10.5f, C("#5a61a8"));
        Ell(x - 3.5f, y - 39.5f, 3, 3, Fade(Color.White, 0.7f));
        float blink = 0.5f + 0.5f * Sin(clock * 4);
        Glow(x + 19, y - 26, 9, C("#ff8f8f"), 0.6f * blink);
        Ell(x + 19, y - 26, 2.4f, 2.4f, C("#ee6a6a"));
        Ell(x - 19, y - 26, 2.4f, 2.4f, C("#7fba8c"));
    }

    static void DrawMoonBoulder() => DrawBoulderAt(MoonBoulder, C("#b5b2c2"), C("#a9a6b8"), C("#c3c0cf"), C("#8f8ca1"));

    static void DrawBoulderAt(Obstacle o, Color small, Color big, Color lite, Color dark)
    {
        float x = o.X, y = o.Y;
        Ell(x + 4, y + 18, 42, 11, Shadow(0.16f));
        EllO(x + 28, y + 8, 13, 9, small);
        EllO(x, y - 8, 34, 27, big);
        Ell(x - 9, y - 17, 19, 11, lite);
        Ell(x + 11, y - 4, 7, 4.5f, dark); Ell(x - 12, y + 4, 4.5f, 3, dark); Ell(x + 3, y + 9, 3, 2, dark);
    }

    static void DrawFlag(Obstacle at)
    {
        float x = at.X, y = at.Y;
        Ell(x + 2, y + 6, 10, 3.2f, Shadow(0.18f));
        Line(x, y + 5, x, y - 60, 4.4f, LineCol);
        Line(x, y + 5, x, y - 60, 1.8f, Cream);
        float wave = Sin(clock * 1.2f) * 1.2f;
        RRectO(x + 3, y - 60 + wave, 36, 24, 3, Rose);
        Paw(x + 21, y - 47 + wave, 0.95f, Cream);
    }

    // Big countdown for the last seconds of the bonus round.
    static void DrawBonusClock()
    {
        if (!bonus || mars || phase != Phase.Play || bonusT > 5) return;
        float k = bonusT % 1f;
        TextO(((int)MathF.Ceiling(bonusT)).ToString(), W / 2, 176, 54 + k * 14, Fade(Cream, 0.5f + 0.5f * k), Fade(LineCol, 0.5f + 0.5f * k), 3);
    }
}
