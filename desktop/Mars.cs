// Catnap Roundup: mars rocks, the Mars bonus round, and golden cats.
// Mars rocks pop up during levels just like moon shards. Collect 25 and the next cleared level
// sends everyone to Mars. There every cat has its own long timer and nobody can lose, but the
// payout climbs as a timer runs down: wait as long as you dare, because a cat that reaches
// zero runs off and pays nothing.
//
// Points: a mars rock is worth 15. A Mars cat is worth 50, plus 25 for every second its timer
// is under 10 (so 275 with one second left). A golden cat, on any map, pays four times over.

using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace CatnapRoundup;

static partial class Game
{
    const int RockGoal = 25, RockPts = 15;
    const int MarsCatPts = 50, MarsSecondPts = 25, MarsWindow = 10;
    const int GoldMult = 4;
    const double GoldChance = 0.02;                         // per cat, so most levels have none
    static int rocks;                                       // kept across levels and retries in a run
    static bool mars;                                       // true while the Mars round is being played (bonus is true too)
    static bool forceGold;                                  // --gold testing switch
    static int marsTotal;                                   // cats the round started with (some may run off)
    static float rockSpawnT;
    static readonly Obstacle Rover = new(590, 262, 42), MarsBoulder = new(770, 440, 32), MarsFlag = new(300, 250, 9);

    static bool MarsReady => rocks >= RockGoal && level < MaxLevel;
    static int CatTotal => mars ? marsTotal : cats.Count;

    // What catching this cat pays right now.
    static int CatValue(Cat c)
    {
        int secs = (int)MathF.Ceiling(c.T);
        int pts = mars ? MarsCatPts + MarsSecondPts * Math.Max(0, MarsWindow - secs)     // patience pays on Mars
                : bonus ? MoonCatPts
                : CatPts + secs;                                                         // quick catches pay more
        return c.Gold ? pts * GoldMult : pts;
    }

    // =====================================================================
    // Mars (bonus round): rusty dunes, mesas on the horizon, a cat-eared rover
    // =====================================================================
    static void DrawMars()
    {
        Color ground = C("#cf7a55");
        NightSky(WallH + 8, C("#4b2f52"), C("#f0a878"), 30);

        // a small pale sun and the two little moons
        Glow(706, 64, 54, C("#fff1d6"), 0.55f);
        Ell(706, 64, 10, 10, C("#fff8ea"));
        Ell(182, 40, 7.5f, 5.5f, C("#cdbcb4"), -20);
        Ell(180, 39, 2, 1.5f, C("#a8958e"));
        Ell(304, 26, 3.5f, 3, C("#d9cbc3"));

        // mesas, then rolling dunes in front of them
        (float x, float w, float h)[] mesas = { (70, 150, 58), (392, 96, 40), (800, 190, 66) };
        foreach (var m in mesas)
        {
            RRectO(m.x, WallH + 8 - m.h, m.w, m.h + 20, 9, C("#a9563f"));
            RRect(m.x + 6, WallH + 12 - m.h, m.w - 12, 7, 3, C("#c06a4e"));
        }
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < 6; i++)
            {
                float hx = 60 + i * 180 + Hash(i, 71) * 60, rx = 130 + Hash(i, 72) * 60, ry = 12 + Hash(i, 73) * 12;
                if (pass == 0) Ell(hx, WallH + 10, rx + LW, ry + LW, LineCol);
                else Ell(hx, WallH + 10, rx, ry, ground);
            }
        DrawRectangleGradientV(0, (int)WallH + 6, (int)W, (int)(H - WallH), ground, C("#ad5a3e"));

        // wind ripples in the sand
        for (int i = 0; i < 9; i++)
        {
            float rx0 = Hash(i, 81) * (W - 220), ry0 = WallH + 40 + Hash(i, 82) * (H - WallH - 70);
            Quad(V(rx0, ry0), V(rx0 + 90, ry0 - 10), V(rx0 + 190, ry0 + 2), 2.2f, Fade(C("#e39a74"), 0.55f));
        }
        // craters, stones and pebbles
        (float x, float y, float r)[] craters = { (430, 392, 54), (822, 250, 38), (196, 300, 28), (668, 520, 30), (470, 196, 20) };
        foreach (var c in craters)
        {
            float ry = c.r * 0.42f;
            Ell(c.x, c.y - 2.5f, c.r + 4, ry + 2.5f, C("#e39a74"));
            Ell(c.x, c.y, c.r, ry, C("#a04e36"));
            Ell(c.x, c.y + ry * 0.22f, c.r * 0.84f, ry * 0.72f, C("#8f4430"));
        }
        for (int i = 0; i < 54; i++)
        {
            float px = Hash(i, 91) * W, py = WallH + 24 + Hash(i, 92) * (H - WallH - 34);
            float pr = 2 + Hash(i, 93) * 3.2f;
            Ell(px, py, pr, pr * 0.6f, i % 3 == 0 ? C("#e39a74") : C("#96462f"));
        }
        // rover tracks leading up to the rover, and paw prints across the dust
        foreach (float off in new[] { -9f, 9f })
            for (int i = 0; i < 16; i++)
                Ell(Rover.X + 60 + i * 21, Rover.Y + 34 + off + i * 5.5f, 5.5f, 1.7f, Fade(C("#96462f"), 0.6f), 14);
        for (int i = 0; i < 7; i++)
            Paw(200 + i * 46, 536 - Sin(i * 0.9f) * 10 - (i % 2) * 12, 0.75f, Fade(C("#96462f"), 0.55f));
    }

    static void DrawRover()
    {
        float x = Rover.X, y = Rover.Y;
        Color hull = C("#f3efe6"), trim = C("#e8c36a"), dark = C("#5a4a52");
        Ell(x, y + 30, 60, 13, Shadow(0.2f));
        // rocker arms and three chunky wheels
        Line(x - 34, y + 22, x, y + 4, 4.4f, LineCol); Line(x + 34, y + 22, x, y + 4, 4.4f, LineCol);
        foreach (float wx in new[] { -36f, 0f, 36f })
        {
            EllO(x + wx, y + 24, 11.5f, 11.5f, dark);
            Ell(x + wx, y + 24, 5, 5, C("#c9ccd6"));
            for (int i = 0; i < 6; i++)
            {
                float a = clock * 0.6f + i * MathF.PI / 3;
                Ell(x + wx + Cos(a) * 8.6f, y + 24 + Sin(a) * 8.6f, 1.5f, 1.5f, C("#8d7f86"));
            }
        }
        // body with a solar panel deck
        RRectO(x - 40, y - 16, 80, 26, 7, hull);
        RRect(x - 34, y - 12, 68, 6, 3, trim);
        RRectO(x - 46, y - 24, 60, 9, 3, C("#5a61a8"));
        for (int i = 1; i < 5; i++) DrawLineEx(V(x - 46 + i * 12, y - 23), V(x - 46 + i * 12, y - 16), 1.2f, C("#8f96d6"));
        // camera mast: a little head with cat ears
        Line(x + 24, y - 16, x + 24, y - 44, 5.4f, LineCol);
        Line(x + 24, y - 16, x + 24, y - 44, 2.6f, C("#c9ccd6"));
        Vector2 la = V(x + 12, y - 54), lb = V(x + 14, y - 68), lc = V(x + 22, y - 59);
        Vector2 ra = V(x + 36, y - 54), rb = V(x + 34, y - 68), rc = V(x + 26, y - 59);
        Tri(la, lb, lc, LineCol, LW); Tri(ra, rb, rc, LineCol, LW);
        RRectO(x + 10, y - 60, 28, 19, 6, hull);
        Tri(la, lb, lc, hull); Tri(ra, rb, rc, hull);
        Ell(x + 18, y - 50, 4.2f, 4.2f, dark); Ell(x + 30, y - 50, 4.2f, 4.2f, dark);
        Ell(x + 17, y - 51.5f, 1.4f, 1.4f, Fade(Color.White, 0.85f)); Ell(x + 29, y - 51.5f, 1.4f, 1.4f, Fade(Color.White, 0.85f));
        // antenna with a blinking light
        Line(x - 30, y - 24, x - 36, y - 50, 2.2f, LineCol);
        float blink = 0.5f + 0.5f * Sin(clock * 4);
        Glow(x - 36, y - 51, 9, C("#ff8f8f"), 0.6f * blink);
        Ell(x - 36, y - 51, 2.6f, 2.6f, C("#ee6a6a"));
    }

    static void DrawMarsBoulder() => DrawBoulderAt(MarsBoulder, C("#b25a40"), C("#a65038"), C("#cc7656"), C("#84402c"));
}
