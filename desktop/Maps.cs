// Catnap Roundup: the three maps.
// Levels 1-10 play in the Cozy Room (drawn in Program.cs), 11-20 in the Moon Garden,
// 21-30 at the Lantern Shrine. Each map has its own furniture to run around and its own bed corner.

using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace CatnapRoundup;

static partial class Game
{
    static readonly string[] MapNames = { "Cozy Room", "Moon Garden", "Lantern Shrine", "The Moon", "Mars" };

    // Every bed sits tight in a corner so its blocked area covers the corner itself.
    static readonly Obstacle[] Beds = { new(838, 218, 92), new(122, 486, 92), new(838, 486, 92), new(122, 218, 92), new(122, 486, 92) };

    static readonly Obstacle Pond = new(400, 350, 66), StoneLantern = new(720, 236, 24), Boulder = new(760, 462, 34);
    static readonly Obstacle FoxL = new(330, 250, 26), FoxR = new(630, 250, 26), Drum = new(170, 430, 34), LampPost = new(790, 322, 24);

    static string bannerText = "", bannerSub = "";
    static float bannerT;

    static void SetMap(int lvl)
    {
        // 3 = the moon bonus round (Moon.cs), 4 = the Mars bonus round (Mars.cs)
        mapIndex = mars ? 4 : bonus ? 3 : Math.Clamp((lvl - 1) / 10, 0, 2);
        Bed = Beds[mapIndex];
        Obstacles = mapIndex switch
        {
            0 => new[] { Bed, Plant, Table },
            1 => new[] { Bed, Pond, StoneLantern, Boulder },
            3 => new[] { Bed, Lander, MoonBoulder, Flag },
            4 => new[] { Bed, Rover, MarsBoulder, MarsFlag },
            _ => new[] { Bed, FoxL, FoxR, Drum, LampPost }
        };
    }

    static string NextLabel() =>
        level % 10 == 0 && level < MaxLevel ? $"Next: {MapNames[Math.Min(2, level / 10)]}" : $"Next: level {level + 1}";

    // Stable pseudo-random 0..1 for scattering decoration.
    static float Hash(int i, int salt)
    {
        float v = MathF.Sin(i * 127.1f + salt * 311.7f) * 43758.5453f;
        return v - MathF.Floor(v);
    }

    static void EllLine(float x, float y, float rx, float ry, float thick, Color c)
    {
        Vector2 prev = V(x + rx, y);
        for (int i = 1; i <= 56; i++)
        {
            float a = i * MathF.PI * 2 / 56;
            Vector2 p = V(x + Cos(a) * rx, y + Sin(a) * ry);
            DrawLineEx(prev, p, thick, c);
            prev = p;
        }
    }

    static void NightSky(float height, Color top, Color bottom, int stars)
    {
        DrawRectangleGradientV(0, 0, (int)W, (int)height, top, bottom);
        for (int i = 0; i < stars; i++)
        {
            float tw = 0.6f + 0.4f * Sin(clock * 2 + i * 1.7f);
            DrawCircleV(V(Hash(i, 1) * W, 4 + Hash(i, 2) * (height - 22)), 1.3f * tw, Fade(Cream, 0.9f));
        }
    }

    static void DrawMapBack()
    {
        if (mapIndex == 0) DrawRoom();
        else if (mapIndex == 1) DrawGarden();
        else if (mapIndex == 2) DrawShrine();
        else if (mapIndex == 3) DrawMoon();
        else DrawMars();
    }

    static List<(float y, Action draw)> MapProps() => mapIndex switch
    {
        0 => new List<(float y, Action draw)> { (Plant.Y + 10, DrawPlant), (Table.Y + 6, DrawTable) },
        1 => new List<(float y, Action draw)> { (StoneLantern.Y + 8, DrawStoneLantern), (Boulder.Y + 6, DrawBoulder) },
        3 => new List<(float y, Action draw)> { (Lander.Y + 10, DrawLander), (MoonBoulder.Y + 6, DrawMoonBoulder), (Flag.Y, () => DrawFlag(Flag)) },
        4 => new List<(float y, Action draw)> { (Rover.Y + 10, DrawRover), (MarsBoulder.Y + 6, DrawMarsBoulder), (MarsFlag.Y, () => DrawFlag(MarsFlag)) },
        _ => new List<(float y, Action draw)>
        {
            (FoxL.Y + 10, () => DrawFox(FoxL.X, FoxL.Y, 1)), (FoxR.Y + 10, () => DrawFox(FoxR.X, FoxR.Y, -1)),
            (Drum.Y + 10, DrawDrum), (LampPost.Y + 6, DrawLampPost)
        }
    };

    // cat bed: wicker basket with a plush cushion (same basket on every map)
    static void DrawBed()
    {
        Ell(Bed.X, Bed.Y + 12, Bed.R + 6, Bed.R * 0.94f, Shadow(0.16f));
        EllO(Bed.X, Bed.Y, Bed.R, Bed.R * 0.92f, C("#dcab7c"), 2.5f);
        Dashed(Bed.X, Bed.Y, Bed.R - 6, Bed.R * 0.92f - 6, 40, 2.5f, C("#c38f5f"));
        Dashed(Bed.X, Bed.Y, Bed.R - 13, Bed.R * 0.92f - 13, 36, 2.5f, C("#c38f5f"), 0.5f);
        EllO(Bed.X, Bed.Y + 2, Bed.R - 20, Bed.R * 0.92f - 20, C("#f1dcc6"));
        Ell(Bed.X, Bed.Y - 1, Bed.R - 22, Bed.R * 0.92f - 24, C("#fdf5e8"));
        Dots(Bed.X, Bed.Y, Bed.R - 28, Bed.R * 0.92f - 29, 26, 2.2f, Rose);
    }

    // =====================================================================
    // Moon Garden (levels 11-20): moss lawn, koi pond, stone lantern, raked gravel
    // =====================================================================
    static void DrawGarden()
    {
        NightSky(74, C("#2c3162"), C("#5a5f9c"), 26);
        Glow(770, 32, 48, C("#fff3c4"), 0.45f);
        Ell(770, 32, 15, 15, C("#fff1c2"));
        Ell(765, 28, 3, 3, C("#f3dea0")); Ell(775, 37, 2.2f, 2.2f, C("#f3dea0"));

        // bamboo grove behind the fence
        for (int i = 0; i < 16; i++)
        {
            float x = 300 + i * 40 + Hash(i, 3) * 18, lean = (Hash(i, 4) - 0.5f) * 14 + Sin(clock * 0.8f + i) * 2;
            Color bc = i % 2 == 0 ? C("#3f6660") : C("#4d7a6c");
            DrawLineEx(V(x, 74), V(x + lean, 4), 5, bc);
            for (int j = 0; j < 3; j++)
                Ell(x + lean * (0.4f + j * 0.25f) + (j % 2 == 0 ? 9 : -9), 46 - j * 14, 10, 3.2f, bc, j % 2 == 0 ? -25 : 25);
        }
        // maple tree leaning over from the left
        Color bark = C("#5e4034");
        Line(120, 76, 112, 40, 9, bark); Line(112, 42, 90, 24, 5, bark); Line(114, 44, 142, 22, 5, bark);
        Color[] maple = { C("#c9503f"), C("#dd6f4c"), C("#e88f5e") };
        (float x, float y, float rx, float ry)[] blobs =
        {
            (70, 26, 30, 18), (112, 14, 36, 16), (150, 28, 30, 17), (96, 38, 26, 13), (134, 42, 24, 12), (52, 44, 20, 11), (178, 44, 18, 10)
        };
        for (int i = 0; i < blobs.Length; i++) Ell(blobs[i].x, blobs[i].y, blobs[i].rx, blobs[i].ry, maple[i % 3]);

        // bamboo fence
        DrawRectangleRec(new Rectangle(0, 60, W, 58), C("#d8c08c"));
        for (int i = 0; i <= 40; i++)
        {
            float x = i * 24;
            DrawLineEx(V(x, 60), V(x, 118), 1.6f, C("#b89c63"));
            float ny = 82 + (i % 3) * 7;
            DrawLineEx(V(x + 3, ny), V(x + 21, ny), 1.2f, C("#c4a970"));
        }
        DrawRectangleRec(new Rectangle(0, 58, W, 3), LineCol);
        foreach (float ry in new[] { 68f, 100f })
        {
            DrawRectangleRec(new Rectangle(0, ry - 1.5f, W, 10), Fade(LineCol, 0.7f));
            DrawRectangleRec(new Rectangle(0, ry, W, 7), C("#b9975c"));
        }
        for (int i = 0; i < 20; i++)
        {
            Ell(i * 48 + 12, 71.5f, 3, 5, bark); Ell(i * 48 + 36, 103.5f, 3, 5, bark);
        }
        DrawRectangleRec(new Rectangle(0, 115, W, 3), LineCol);

        // moss lawn
        DrawRectangleRec(new Rectangle(0, 118, W, H - 118), C("#a9c596"));
        for (int i = 0; i < 34; i++)
            Ell(Hash(i, 5) * W, 140 + Hash(i, 6) * 450, 40 + Hash(i, 7) * 50, 16 + Hash(i, 8) * 18, i % 2 == 0 ? C("#b3cea1") : C("#9ebd8b"));
        for (int i = 0; i < 46; i++)
        {
            float x = Hash(i, 9) * W, y = 140 + Hash(i, 10) * 450;
            Color g = C("#86a877");
            Line(x, y, x - 3, y - 7, 1.6f, g); Line(x, y, x, y - 9, 1.6f, g); Line(x, y, x + 3, y - 7, 1.6f, g);
        }

        // raked gravel garden around the boulder
        Ell(770, 470, 176, 104, C("#cfc6ae")); Ell(770, 470, 172, 100, C("#ebe4d2"));
        for (float r = 50; r <= 155; r += 15) EllLine(766, 466, r, r * 0.6f, 1.6f, C("#d5ccb5"));

        // stepping stones
        foreach (var (sx, sy) in new[] { (500f, 560f), (520f, 505f), (555f, 452f), (585f, 398f), (600f, 340f), (590f, 283f), (560f, 232f), (520f, 188f), (478f, 152f) })
        {
            Ell(sx, sy + 3, 25, 13, Shadow(0.12f));
            EllO(sx, sy, 23, 12, C("#c9c8c2"), 1.5f);
            Ell(sx - 4, sy - 2, 13, 6, C("#d9d8d2"));
        }

        // koi pond
        float px = Pond.X, py = Pond.Y;
        Ell(px, py + 5, 84, 66, Shadow(0.14f));
        EllO(px, py, 78, 61, C("#9aa3a6"));
        for (int i = 0; i < 14; i++)
        {
            float a = i * MathF.PI * 2 / 14;
            EllO(px + Cos(a) * 74, py + Sin(a) * 57, 9, 7, i % 2 == 0 ? C("#b1b8ba") : C("#a4acaf"), 1.5f);
        }
        Ell(px, py, 66, 50, LineCol);
        Ell(px, py, 64, 48, C("#5f97ad")); Ell(px - 6, py - 5, 48, 33, C("#77adc0"));
        Ell(px + 22, py - 14, 9 + Sin(clock * 2), 3.5f, Fade(C("#fff1c2"), 0.7f));
        for (int i = 0; i < 2; i++)
        {
            float k = (clock * 0.3f + i * 0.5f) % 1f;
            EllLine(px - 20, py + 14, 6 + k * 22, (6 + k * 22) * 0.6f, 1.4f, Fade(Color.White, 0.5f * (1 - k)));
        }
        (Color body, Color patch)[] koi = { (C("#fff3e6"), C("#f08a4b")), (C("#f6a25a"), C("#fff3e6")), (C("#fff3e6"), C("#4a3a40")) };
        for (int i = 0; i < 3; i++)
        {
            float dir = i == 1 ? -1 : 1, a = clock * (0.5f + i * 0.12f) * dir + i * 2.1f;
            float rx = 36 - i * 6, ry = 25 - i * 4;
            float fx = px + Cos(a) * rx, fy = py + Sin(a) * ry;
            float heading = MathF.Atan2(Cos(a) * ry * dir, -Sin(a) * rx * dir) * 180 / MathF.PI;
            Rlgl.PushMatrix();
            Rlgl.Translatef(fx, fy, 0);
            Rlgl.Rotatef(heading, 0, 0, 1);
            float wag = Sin(clock * 7 + i) * 2.5f;
            Tri(V(-8, 0), V(-15, -4 + wag), V(-15, 4 + wag), koi[i].body);
            Ell(0, 0, 9, 4.2f, koi[i].body); Ell(-1, 0, 4, 3, koi[i].patch);
            Rlgl.PopMatrix();
        }
        Ell(px - 38, py - 22, 11, 7.5f, C("#8fbf7f")); Tri(V(px - 38, py - 22), V(px - 27, py - 26), V(px - 27, py - 19), C("#5f97ad"));
        DrawCircleV(V(px - 41, py - 23), 3, C("#f6b9c8")); DrawCircleV(V(px - 41, py - 23), 1.2f, C("#ffe9a3"));
        Ell(px + 38, py + 26, 9, 6, C("#9cc98b")); Ell(px + 20, py + 34, 7, 4.5f, C("#8fbf7f"));
    }

    static void DrawStoneLantern()
    {
        float x = StoneLantern.X, y = StoneLantern.Y;
        float flick = 0.9f + 0.1f * Sin(clock * 3.3f) * Sin(clock * 1.1f);
        Glow(x, y - 34, 120, C("#ffd98a"), 0.30f * flick);
        Ell(x, y + 17, 26, 8, Shadow(0.18f));
        RRectO(x - 15, y + 6, 30, 10, 4, C("#aeb0aa"));
        RRectO(x - 7, y - 18, 14, 26, 3, C("#bdbfb8"));
        RRectO(x - 17, y - 26, 34, 8, 3, C("#aeb0aa"));
        RRectO(x - 12, y - 48, 24, 22, 3, C("#c8cac3"));
        RRect(x - 7, y - 44, 14, 14, 2, C("#ffe7a8"));
        Glow(x, y - 37, 14, C("#fffbe6"), 0.9f * flick);
        DrawLineEx(V(x, y - 44), V(x, y - 30), 1.2f, Fade(LineCol, 0.6f));
        Tri(V(x - 24, y - 48), V(x + 24, y - 48), V(x, y - 66), LineCol, LW);
        Tri(V(x - 24, y - 48), V(x + 24, y - 48), V(x, y - 66), C("#9ea19b"));
        EllO(x, y - 68, 4, 4, C("#aeb0aa"));
        Ell(x - 9, y - 53, 7, 2.5f, C("#8fb37c"));
    }

    static void DrawBoulder()
    {
        float x = Boulder.X, y = Boulder.Y;
        Ell(x + 4, y + 18, 44, 12, Shadow(0.16f));
        EllO(x + 30, y + 8, 14, 10, C("#a9afb1"));
        EllO(x, y - 8, 36, 28, C("#9da3a6"));
        Ell(x - 9, y - 16, 20, 12, C("#b4babc"));
        Ell(x + 12, y - 22, 14, 7, C("#8fb37c")); Ell(x + 20, y - 15, 8, 4, C("#9cc98b"));
    }

    // =====================================================================
    // Lantern Shrine (levels 21-30): torii gate, sakura, paper lanterns, fox statues
    // =====================================================================
    static void DrawShrine()
    {
        NightSky(WallH, C("#272a58"), C("#514f8c"), 30);
        Glow(232, 26, 36, C("#fff3c4"), 0.4f);
        Ell(232, 26, 11, 11, C("#fff1c2"));

        Color verm = C("#d9523f"), vermD = C("#b8402f"), darkWood = C("#4a3a40"), bark = C("#5e4034");

        // sakura trees on both sides
        (float x, float y, float rx, float ry)[] bloom =
        {
            (-60, 30, 34, 20), (-20, 14, 40, 20), (30, 22, 36, 19), (70, 38, 30, 16), (0, 42, 34, 16),
            (-44, 54, 26, 13), (48, 58, 26, 12), (100, 22, 26, 14), (-90, 50, 22, 12)
        };
        Color[] pinks = { C("#f6c1d0"), C("#f9d5df"), C("#efa9c2") };
        foreach (int side in new[] { 1, -1 })
        {
            float x0 = side == 1 ? 78 : 882;
            Line(x0, 116, x0 + side * 6, 58, 11, bark);
            Line(x0 + side * 5, 70, x0 + side * 46, 40, 5, bark); Line(x0 + side * 4, 66, x0 - side * 34, 36, 5, bark);
            for (int i = 0; i < bloom.Length; i++)
            {
                float sway = Sin(clock * 0.9f + i) * 1.2f;
                Ell(x0 + side * bloom[i].x + sway, bloom[i].y, bloom[i].rx, bloom[i].ry, pinks[i % 3]);
            }
        }

        // vermilion fence
        DrawRectangleRec(new Rectangle(0, 115, W, 3), LineCol);
        foreach (var (fx, len) in new[] { (0f, 392f), (568f, 392f) })
        {
            RRectO(fx, 102, len, 5, 2, verm);
            for (float p = fx + 12; p < fx + len - 6; p += 34)
            {
                RRectO(p, 95, 7, 22, 2, verm);
                RRect(p - 1.5f, 92, 10, 4, 2, darkWood);
            }
        }

        // steps and torii gate
        RRectO(414, 92, 132, 25, 3, C("#c9c4b8"));
        DrawLineEx(V(414, 100), V(546, 100), 1.4f, C("#aaa598")); DrawLineEx(V(414, 108), V(546, 108), 1.4f, C("#aaa598"));
        RRectO(398, 30, 15, 86, 3, verm); RRectO(547, 30, 15, 86, 3, verm);
        RRect(408, 32, 4, 82, 2, vermD); RRect(557, 32, 4, 82, 2, vermD);
        RRectO(394, 107, 23, 10, 3, darkWood); RRectO(543, 107, 23, 10, 3, darkWood);
        RRectO(384, 46, 192, 9, 3, verm);
        RRectO(366, 20, 228, 12, 5, verm);
        RRectO(356, 11, 248, 9, 4, darkWood);
        RRectO(470, 31, 20, 15, 2, Dusk); RRect(473, 34, 14, 9, 1, C("#e9c46a"));

        // strings of paper lanterns
        foreach (var (a, c, b) in new[] { (V(150, 12), V(270, 58), V(398, 34)), (V(562, 34), V(690, 58), V(810, 12)) })
        {
            Quad(a, c, b, 1.5f, LineCol);
            for (int i = 0; i < 5; i++)
            {
                Vector2 p = QuadPoint(a, c, b, (i + 0.5f) / 5);
                float flick = 0.8f + 0.2f * Sin(clock * 2.1f + i * 1.7f + a.X);
                Glow(p.X, p.Y + 11, 20, C("#ffb07a"), 0.5f * flick);
                EllO(p.X, p.Y + 11, 6.5f, 8.5f, i % 2 == 0 ? C("#e8584a") : C("#fff1dc"), 1.5f);
                RRect(p.X - 3.5f, p.Y + 1, 7, 2.5f, 1, Dusk); RRect(p.X - 3.5f, p.Y + 19, 7, 2.5f, 1, Dusk);
            }
        }

        // packed earth
        DrawRectangleRec(new Rectangle(0, 118, W, H - 118), C("#dccdb4"));
        for (int i = 0; i < 30; i++)
            Ell(Hash(i, 15) * W, 140 + Hash(i, 16) * 450, 40 + Hash(i, 17) * 50, 14 + Hash(i, 18) * 16, i % 2 == 0 ? C("#e3d6bf") : C("#d2c2a7"));

        // stone approach path
        const float p0 = 404, pw = 152;
        DrawRectangleRec(new Rectangle(p0 - 7, 118, pw + 14, H - 118), C("#a9a394"));
        Color[] tones = { C("#cbc6ba"), C("#c2bdb0"), C("#d3cec3") };
        int row = 0;
        for (float y = 118; y < H; y += 40, row++)
        {
            int col = 0;
            for (float x = p0 - (row % 2) * 38; x < p0 + pw; x += 76, col++)
            {
                float x1 = MathF.Max(x, p0), x2 = MathF.Min(x + 76, p0 + pw);
                DrawRectangleRec(new Rectangle(x1, y, x2 - x1, 40), tones[(row * 2 + col) % 3]);
                DrawLineEx(V(x1, y), V(x1, y + 40), 1.5f, C("#aaa598"));
            }
            DrawLineEx(V(p0, y), V(p0 + pw, y), 1.5f, C("#aaa598"));
        }

        // fallen petals
        for (int i = 0; i < 70; i++)
            Ell(Hash(i, 21) * W, 126 + Hash(i, 22) * 468, 3.2f, 2, Fade(C("#f6c1d0"), 0.85f), Hash(i, 23) * 180);
    }

    static void DrawFox(float x, float y, int flip)
    {
        Color stone = C("#f7f1e6");
        Ell(x, y + 20, 27, 8, Shadow(0.18f));
        RRectO(x - 20, y + 2, 40, 17, 4, C("#b9b6ae"));
        RRectO(x - 23, y - 3, 46, 7, 3, C("#c8c5bd"));
        Rlgl.PushMatrix();
        Rlgl.Translatef(x, y - 3, 0);
        Rlgl.Scalef(flip, 1, 1);
        Vector2 t0 = V(-7, -6), t1 = V(-22, -8), t2 = V(-16, -30);
        Quad(t0, t1, t2, 7 + LW * 2, LineCol);
        EllO(0, -13, 10, 13, stone);
        Quad(t0, t1, t2, 7, stone);
        Vector2 e1a = V(1, -33), e1b = V(3, -47), e1c = V(9, -37), e2a = V(9, -36), e2b = V(14, -46), e2c = V(16, -33);
        Tri(e1a, e1b, e1c, LineCol, LW); Tri(e2a, e2b, e2c, LineCol, LW);
        Ell(8, -30, 9 + LW, 8 + LW, LineCol); Ell(15.5f, -27.5f, 6 + LW, 3.6f + LW, LineCol);
        Tri(e1a, e1b, e1c, stone); Tri(e2a, e2b, e2c, stone);
        Ell(8, -30, 9, 8, stone); Ell(15.5f, -27.5f, 6, 3.6f, stone);
        Arc(8.5f, -30, 2.4f, 200, 340, 1.4f, FaceCol);
        DrawCircleV(V(20.5f, -28), 1.3f, FaceCol);
        Tri(V(-3, -23), V(11, -23), V(4, -11), LineCol, 1.2f);
        Tri(V(-3, -23), V(11, -23), V(4, -11), C("#d9523f"));
        Rlgl.PopMatrix();
    }

    static void DrawDrum()
    {
        float x = Drum.X, y = Drum.Y;
        Ell(x, y + 24, 42, 12, Shadow(0.18f));
        Line(x - 24, y + 24, x - 15, y + 2, 6, LineCol); Line(x + 24, y + 24, x + 15, y + 2, 6, LineCol);
        Line(x - 24, y + 24, x - 15, y + 2, 3, C("#8a5a3c")); Line(x + 24, y + 24, x + 15, y + 2, 3, C("#8a5a3c"));
        EllO(x, y - 6, 35, 28, C("#b5653d"));
        Ell(x, y - 6, 31, 24, C("#c47648"));
        EllO(x, y - 6, 24, 19, C("#f6ead2"));
        Dots(x, y - 6, 28.5f, 22.5f, 14, 1.7f, Dusk);
        Arc(x, y - 6, 9, 0, 220, 3, C("#d9523f")); Arc(x, y - 6, 4, 180, 400, 2.5f, C("#d9523f"));
        Line(x + 30, y - 36, x + 45, y - 22, 5.5f, LineCol); Line(x + 30, y - 36, x + 45, y - 22, 2.5f, C("#e9d3a8"));
    }

    static void DrawLampPost()
    {
        float x = LampPost.X, y = LampPost.Y;
        float flick = 0.9f + 0.1f * Sin(clock * 2.9f) * Sin(clock * 1.4f);
        Glow(x, y - 46, 130, C("#ffcf8a"), 0.30f * flick);
        Ell(x, y + 14, 19, 6, Shadow(0.18f));
        RRectO(x - 9, y + 3, 18, 10, 3, C("#5a4a4a"));
        RRectO(x - 4.5f, y - 33, 9, 37, 3, C("#d9523f"));
        RRectO(x - 16, y - 36, 32, 4, 2, C("#4a3a40"));
        RRectO(x - 14, y - 59, 28, 23, 4, C("#ffe7a8"));
        Glow(x, y - 47, 16, C("#fffbe6"), 0.9f * flick);
        DrawLineEx(V(x, y - 59), V(x, y - 36), 1.3f, Fade(LineCol, 0.55f));
        DrawLineEx(V(x - 14, y - 48), V(x + 14, y - 48), 1.3f, Fade(LineCol, 0.55f));
        Tri(V(x - 22, y - 59), V(x + 22, y - 59), V(x, y - 75), LineCol, LW);
        Tri(V(x - 22, y - 59), V(x + 22, y - 59), V(x, y - 75), C("#4a3a40"));
    }

    // Vignette plus whatever drifts through the air on this map.
    static void DrawAmbience()
    {
        Color dark = mapIndex == 0 ? new Color(70, 40, 50, 255) : mapIndex == 4 ? new Color(84, 36, 40, 255) : new Color(34, 34, 78, 255);
        float k = mapIndex == 0 ? 1f : 1.35f;
        DrawRectangleGradientV(0, 0, (int)W, 110, Fade(dark, 0.14f * k), Fade(dark, 0));
        DrawRectangleGradientV(0, (int)H - 130, (int)W, 130, Fade(dark, 0), Fade(dark, 0.20f * k));
        DrawRectangleGradientH(0, 0, 150, (int)H, Fade(dark, 0.16f * k), Fade(dark, 0));
        DrawRectangleGradientH((int)W - 150, 0, 150, (int)H, Fade(dark, 0), Fade(dark, 0.16f * k));

        if (mapIndex == 0)
        {
            // dust in the lamplight
            for (int i = 0; i < 18; i++)
            {
                float sp = 6 + (i * 7) % 9, bx = (i * 173) % 960, by = (i * 97) % 600;
                float y = ((by - clock * sp) % H + H) % H, x = bx + Sin(clock * 0.5f + i) * 14;
                float a = 0.25f + 0.25f * Sin(clock * 1.3f + i * 2.1f);
                DrawCircleV(V(x, y), 1.4f + (i % 3) * 0.5f, Fade(C("#fff6dc"), a));
            }
        }
        else if (mapIndex == 1)
        {
            // fireflies and drifting maple leaves
            for (int i = 0; i < 14; i++)
            {
                float t = clock * 0.35f + i * 3.1f;
                float x = Hash(i, 11) * W + Sin(t * 1.3f + i) * 60, y = 160 + Hash(i, 12) * 390 + Cos(t * 1.7f) * 40;
                float a = 0.5f + 0.5f * Sin(clock * 2.4f + i * 1.9f);
                Glow(x, y, 12, C("#eaf7a0"), 0.55f * a);
                DrawCircleV(V(x, y), 1.6f, Fade(C("#f6ffc8"), 0.4f + 0.6f * a));
            }
            for (int i = 0; i < 9; i++)
            {
                float sp = 22 + Hash(i, 13) * 18;
                float y = (Hash(i, 14) * H + clock * sp) % H;
                float x = ((Hash(i, 19) * W + clock * 12 + Sin(clock + i) * 24) % W + W) % W;
                Ell(x, y, 4.5f, 2.6f, i % 2 == 0 ? C("#dd6f4c") : C("#c9503f"), clock * 60 + i * 40);
            }
        }
        else if (mapIndex == 3)
        {
            // slow-drifting stardust
            for (int i = 0; i < 20; i++)
            {
                float y = ((Hash(i, 51) * H - clock * (4 + Hash(i, 52) * 6)) % H + H) % H;
                float x = Hash(i, 53) * W + Sin(clock * 0.4f + i) * 18;
                float a = 0.3f + 0.3f * Sin(clock * 1.6f + i * 2.3f);
                DrawStar(x, y, 0.5f + Hash(i, 54) * 0.4f, Fade(C("#fffbe6"), a));
            }
        }
        else if (mapIndex == 4)
        {
            // dust blowing across the plain
            for (int i = 0; i < 22; i++)
            {
                float sp = 40 + Hash(i, 61) * 50;
                float x = (Hash(i, 62) * W + clock * sp) % W;
                float y = WallH + 20 + Hash(i, 63) * (H - WallH - 30) + Sin(clock * 0.8f + i) * 8;
                float a = 0.22f + 0.18f * Sin(clock * 1.4f + i * 2.3f);
                Ell(x, y, 7 + Hash(i, 64) * 9, 1.3f, Fade(C("#ffd9b8"), a));
            }
        }
        else
        {
            // falling sakura petals
            for (int i = 0; i < 28; i++)
            {
                float sp = 26 + Hash(i, 24) * 22;
                float y = (Hash(i, 25) * H + clock * sp) % H;
                float x = ((Hash(i, 26) * W - clock * 14 + Sin(clock * 1.2f + i) * 20) % W + W) % W;
                Ell(x, y, 3.8f, 2.3f, i % 3 == 0 ? C("#f9d5df") : C("#f6c1d0"), clock * 90 + i * 50);
            }
        }
    }

    static void DrawBanner()
    {
        if (bannerT <= 0 || phase != Phase.Play) return;
        float a = Math.Clamp(bannerT, 0, 1) * Math.Clamp((2.6f - bannerT) * 5, 0, 1);
        TextO(bannerText, W / 2, 196, 42, Fade(Cream, a), Fade(LineCol, a), 3);
        TextO(bannerSub, W / 2, 236, 20, Fade(C("#ffe9a3"), a), Fade(LineCol, a), 2);
    }
}
