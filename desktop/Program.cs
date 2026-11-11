// Catnap Roundup, desktop edition.
// Click the floor to walk there. Click a cat inside your circle to send it to bed.
// Every cat has its own timer; get them all into the bed before any timer hits zero.
//
// Art direction: a cozy Japanese room at night. Warm wood and cream, soft brown ink
// outlines on everything, lamp light, chibi proportions, and natural cat coats.

using System.Numerics;
using Raylib_cs;
using static Raylib_cs.Raylib;

namespace CatnapRoundup;

enum Phase { Menu, Play, Won, Lost }
enum CatState { Free, Hop, Bed }
enum Pattern { Solid, Tabby, Tuxedo, Calico, Siamese }
enum Eyes { Open, Happy, Sleep, Late }

// Mark = stripes / patches / points. Light = belly, muzzle, or the second calico patch.
// Iris = coloured eyes (used where plain dark eyes would vanish into the fur).
record Coat(Pattern P, Color Base, Color Mark, Color Light, Color? Iris = null, bool DarkFace = false)
{
    public Color Tail => P == Pattern.Siamese || P == Pattern.Calico ? Mark : Base;
    public Color Paw => P == Pattern.Tuxedo ? Light : P == Pattern.Siamese ? Mark : Base;
    public Color Ear => P == Pattern.Siamese ? Mark : Base;
}

class Ent { public float X, Y; }

class Player : Ent
{
    public int Id;                      // 0 = pink cat onesie, 1 = blue bunny onesie
    public int Flip = 1;
    public float Walk, InX, InY;        // InX / InY: controller stick this frame
    public bool Moving, Dragging;
    public Vector2? Target;             // click-to-move destination
}

class Cat : Ent
{
    public string Name = "";
    public Coat Coat = null!;
    public float Vx, Vy, T, TMax, Hop, WanderA, WanderT, Phase, DashT;
    public int Flip = 1;
    public CatState State = CatState.Free;
    public Vector2 From, Slot;
    public bool Sitting, Near, Late;
    public bool Gold, Gone;             // Gold: rare cat worth 4x. Gone: ran off on Mars before being caught
}

class Particle { public float X, Y, Vx, Vy, Life; public bool Star; }
class FloatText { public float X, Y, Life; public string Text = ""; }
record Obstacle(float X, float Y, float R);

static partial class Game
{
    // ---------- constants ----------
    const float W = 960, H = 600, HUD = 64, VH = H + HUD;
    const float WallH = 118;
    const float BL = 36, BR = 924, BT = 134, BB = 572;      // walkable floor
    const float Reach = 90, Flee = 170, PlayerSpeed = 255, EntR = 16;
    const float LW = 2f;                                    // ink outline width
    const int MaxLevel = 30;
    // The bed and obstacles change with the map (see Maps.cs); these are the Cozy Room's.
    static Obstacle Bed = new(838, 218, 92);
    static readonly Obstacle Plant = new(108, 196, 32);
    static readonly Obstacle Table = new(300, 474, 36);
    static Obstacle[] Obstacles = { Bed, Plant, Table };
    static int mapIndex;

    static readonly string[] Names =
    {
        "Mochi", "Pudding", "Miso", "Tofu", "Boba", "Peach", "Dango", "Yuzu",
        "Kiki", "Nori", "Momo", "Azuki", "Soba", "Taro", "Pumpkin", "Bean"
    };

    static readonly Coat[] Coats =
    {
        new(Pattern.Tabby,   C("#f6b46e"), C("#dc8a3f"), C("#fff1dc")),                              // ginger tabby
        new(Pattern.Solid,   C("#fbf0dc"), C("#ead7b8"), C("#ffffff")),                              // cream
        new(Pattern.Tuxedo,  C("#6f5f66"), C("#54464c"), C("#fbf5ec"), C("#f4dc7a"), true),          // tuxedo
        new(Pattern.Calico,  C("#fbf5ec"), C("#f0a85a"), C("#7d5d52")),                              // calico
        new(Pattern.Tabby,   C("#bcbfc9"), C("#8f92a0"), C("#f4f4f6")),                              // grey tabby
        new(Pattern.Siamese, C("#f7ead6"), C("#8c6c5c"), C("#fffaf0"), C("#86bfee"), true),          // siamese
        new(Pattern.Tabby,   C("#c99c70"), C("#9b7049"), C("#f6e6d0")),                              // brown tabby
        new(Pattern.Solid,   C("#655860"), C("#4d424a"), C("#655860"), C("#f4dc7a"), true)           // black
    };

    // the rare golden cat (see GoldChance in Mars.cs)
    static readonly Coat GoldCoat = new(Pattern.Solid, C("#f9d24e"), C("#e3ab2c"), C("#fff4c2"));

    // palette
    static readonly Color LineCol = C("#6b4a3f"), Ink = C("#5c4037"), Cream = C("#fbf3e4"), Paper = C("#f6e9d4");
    static readonly Color Rose = C("#e89aa8"), RoseDeep = C("#c96f7f"), Sage = C("#bcd0a8"), Wood = C("#c99a6b");
    static readonly Color Dusk = C("#3f3138"), FaceCol = C("#4a302a"), Blush = new(240, 130, 140, 130);

    // ---------- state ----------
    static int level = 1, startLevel = 1;
    static readonly int[] bests = new int[2];               // [single player, multiplayer]
    static bool multiplayer;
    static int Best => bests[multiplayer ? 1 : 0];
    static Phase phase = Phase.Menu;
    static List<Cat> cats = new();
    static List<Particle> particles = new();
    static List<FloatText> floats = new();
    static List<Player> players = new() { new Player { X = 480, Y = 500 } };
    static bool soundOn = true;
    static float overlayAt, clock;

    static bool overlayVisible;
    static string ovTitle = "", ovText = "";
    static List<(string label, Action act, bool enabled)> ovButtons = new();
    static readonly List<Rectangle> ovRects = new();        // in virtual window coordinates
    static int ovSelected, lastNav;
    static Rectangle soundRect;
    // one entry per real controller this frame, in slot order
    static readonly List<(Vector2 move, bool x)> pads = new();
    static bool padConnected => pads.Count > 0;
    static int playerCount = 1;                             // players in the current run (1 to 3)
    static int NameFields => Math.Max(2, 1 + Math.Min(2, pads.Count));
    static readonly Color[] SuitCols = { C("#f6cfd6"), C("#cfe0f4"), C("#f7e3a1") };
    static int padMask = -1;

    // multiplayer scoring: cats this round, rounds won and cats caught over the whole run
    static readonly int[] roundCats = new int[3], roundsWon = new int[3], totalCats = new int[3];
    static readonly string[] names = { "Hana", "Sora", "Yuki" };
    static readonly string[] defaultNames = { "Hana", "Sora", "Yuki" };
    static readonly Rectangle[] nameRects = new Rectangle[3];   // menu text fields, virtual window coordinates
    static int nameFocus = -1;
    const int MaxName = 10;
    static string NamesPath => Path.Combine(Path.GetDirectoryName(BestPath)!, "names.txt");

    static Font font;
    static bool hasKana;
    static Sound sMew, sWin, sLose;
    static bool audioReady;
    static readonly Random Rng = Random.Shared;

    // ---------- small helpers ----------
    static Color C(string hex, float a = 1f) => new(
        Convert.ToInt32(hex.Substring(1, 2), 16),
        Convert.ToInt32(hex.Substring(3, 2), 16),
        Convert.ToInt32(hex.Substring(5, 2), 16),
        (int)(Math.Clamp(a, 0f, 1f) * 255));
    static Color Fade(Color c, float a) => new((int)c.R, (int)c.G, (int)c.B, (int)(Math.Clamp(a, 0f, 1f) * 255));
    static Color Shadow(float a) => new(70, 40, 40, (int)(a * 255));
    static Vector2 V(float x, float y) => new(x, y);
    static float Rand(float a, float b) => a + (float)Rng.NextDouble() * (b - a);
    static float Dist(float ax, float ay, float bx, float by) => MathF.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
    static float Sin(float v) => MathF.Sin(v);
    static float Cos(float v) => MathF.Cos(v);
    static bool Hit(Rectangle r, Vector2 p) => p.X >= r.X && p.X <= r.X + r.Width && p.Y >= r.Y && p.Y <= r.Y + r.Height;

    static string BestPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "catnap-roundup", "best.txt");

    static void PushOut(Ent e)
    {
        foreach (var o in Obstacles)
        {
            float dx = e.X - o.X, dy = e.Y - o.Y, d = MathF.Max(0.001f, MathF.Sqrt(dx * dx + dy * dy)), min = o.R + EntR;
            if (d < min) { e.X = o.X + dx / d * min; e.Y = o.Y + dy / d * min; }
        }
        e.X = Math.Clamp(e.X, BL + EntR, BR - EntR);
        e.Y = Math.Clamp(e.Y, BT + EntR, BB - EntR);
    }

    static Vector2 BedSlot(int i, int n)
    {
        if (n == 1) return V(Bed.X, Bed.Y + 4);
        float r = 52 * MathF.Sqrt((i + 0.5f) / n), a = i * 2.4f + 0.6f;
        return V(Bed.X + Cos(a) * r, Bed.Y + 4 + Sin(a) * r * 0.85f);
    }

    // ---------- sound ----------
    static unsafe Sound Tone(params (float f0, float f1, float dur, float delay, bool tri)[] parts)
    {
        const int sr = 44100;
        float total = parts.Max(p => p.delay + p.dur) + 0.05f;
        int n = (int)(total * sr);
        var mix = new float[n];
        foreach (var p in parts)
        {
            int start = (int)(p.delay * sr), len = (int)(p.dur * sr);
            double ph = 0;
            for (int i = 0; i < len && start + i < n; i++)
            {
                float t = i / (float)len;
                float f = p.f0 * MathF.Pow(p.f1 / p.f0, t);
                ph += 2 * Math.PI * f / sr;
                float s = p.tri ? (float)(2 / Math.PI * Math.Asin(Math.Sin(ph))) : (float)Math.Sin(ph);
                float env = MathF.Min(1, i / (0.012f * sr)) * MathF.Pow(1 - t, 1.6f);
                mix[start + i] += s * env * 0.28f;
            }
        }
        var buf = new short[n];
        for (int i = 0; i < n; i++) buf[i] = (short)(Math.Clamp(mix[i], -1f, 1f) * 32000);
        fixed (short* ptr = buf)
        {
            var wave = new Wave { SampleCount = (uint)n, SampleRate = sr, SampleSize = 16, Channels = 1, Data = ptr };
            return LoadSoundFromWave(wave);
        }
    }

    static void Play(Sound s) { if (soundOn && audioReady) PlaySound(s); }

    // ---------- level setup ----------
    static void SetupLevel(int n)
    {
        level = Math.Clamp(n, 1, MaxLevel);
        SetMap(level);
        Array.Clear(roundCats); Array.Clear(roundPts);
        int pc = multiplayer ? playerCount : 1;
        // 2 cats on level 1 rising to 14 on level 30, plus one per extra player.
        // Each level also shortens the timers a little (and speeds the cats up, see Update).
        int count = mars ? 6 + (pc - 1) * 2 : bonus ? 8 + (pc - 1) * 3 : 2 + (level - 1) * 12 / 29 + (pc - 1);
        float first = MathF.Max(6.5f, 9.5f - level * 0.1f);
        float step = MathF.Max(2.3f, 4 - level * 0.06f);
        // the moon bonus has one shared clock instead of a timer per cat; Mars cats get long staggered timers
        var times = Enumerable.Range(0, count).Select(i => mars ? 9 + 2.5f * i : bonus ? BonusTime : first + step * i).ToArray();
        marsTotal = count;
        for (int i = times.Length - 1; i > 0; i--)
        {
            int j = Rng.Next(i + 1);
            (times[i], times[j]) = (times[j], times[i]);
        }
        players = new List<Player>();
        for (int i = 0; i < pc; i++)
            players.Add(new Player { Id = i, X = 480 + (i - (pc - 1) / 2f) * 110, Y = 500, Flip = i == 0 && pc > 1 ? -1 : 1 });
        foreach (var p in players) PushOut(p);
        int offset = Rng.Next(Names.Length);
        cats = new List<Cat>();
        for (int i = 0; i < count; i++)
        {
            var c = new Cat
            {
                Name = Names[(offset + i) % Names.Length],
                Coat = Coats[(offset + i * 3) % Coats.Length],
                Flip = Rng.Next(2) == 0 ? 1 : -1,
                T = times[i], TMax = times[i],
                WanderA = Rand(0, MathF.PI * 2), WanderT = Rand(0.3f, 2), Phase = Rand(0, 10),
                Gold = Rng.NextDouble() < GoldChance || (forceGold && i == 0)
            };
            if (c.Gold) c.Coat = GoldCoat;
            bool placed = false;
            for (int tries = 0; tries < 80 && !placed; tries++)
            {
                c.X = Rand(BL + 30, BR - 30); c.Y = Rand(BT + 30, BB - 30);
                PushOut(c);
                // never start a cat wedged inside furniture or the bed's corner
                bool clear = Obstacles.All(o => Dist(c.X, c.Y, o.X, o.Y) >= o.R + EntR - 0.5f);
                placed = clear && players.All(p => Dist(c.X, c.Y, p.X, p.Y) > 220);
            }
            if (!placed) { c.X = 500 + Rand(-150, 150); c.Y = 340 + Rand(-60, 60); }
            cats.Add(c);
        }
        particles.Clear(); floats.Clear();
        shardList.Clear(); shardSpawnT = Rand(1.5f, 3.5f); rockSpawnT = Rand(2.5f, 5f); bonusT = BonusTime;
    }

    static void ShowOverlay(string title, string text, params (string label, Action act, bool enabled)[] buttons)
    {
        ovTitle = title; ovText = text; ovButtons = buttons.ToList(); ovSelected = 0; overlayVisible = true;
    }

    static void StartLevel(int n)
    {
        bonus = false; mars = false;
        SetupLevel(n);
        phase = Phase.Play;
        overlayVisible = false;
        bannerText = $"Level {level}"; bannerSub = MapNames[mapIndex]; bannerT = 2.6f;
    }

    // count: 1, 2 or 3 players. Player 1 has the mouse; players 2 and 3 each need a controller.
    static void StartGame(int count)
    {
        playerCount = Math.Clamp(count, 1, 3);
        multiplayer = playerCount > 1;
        nameFocus = -1;
        shards = 0; rocks = 0; Array.Clear(score);
        for (int i = 0; i < 3; i++)
        {
            names[i] = names[i].Trim();
            if (names[i].Length == 0) names[i] = defaultNames[i];
            roundsWon[i] = 0; totalCats[i] = 0;
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(NamesPath)!);
            File.WriteAllLines(NamesPath, names);
        }
        catch { /* names just won't be remembered */ }
        StartLevel(startLevel);
    }

    // End-of-round card. Multiplayer: who caught more this round, and on a miss, who won the whole run on points.
    static void ShowRoundResult(Cat? late)
    {
        if (bonus) { ShowBonusResult(); return; }
        string moon = MoonReady ? $" You found {ShardGoal} moon shards: time for a trip to the moon!"
            : MarsReady ? $" You found {RockGoal} mars rocks: time for a trip to Mars!" : "";
        if (!multiplayer)
        {
            if (phase == Phase.Won && level >= MaxLevel)
                ShowOverlay("All 30 levels cleared!", $"Every cat in the room, the garden and the shrine is fast asleep. Good night. Final score: {score[0]} (best {bestScore}).",
                    ("Play again", () => StartGame(1), true), ("Menu", ShowMenu, true));
            else if (phase == Phase.Won)
                ShowOverlay($"Level {level} cleared", $"All {cats.Count} cats are asleep in the bed. +{earned[0]} points, score {score[0]}." + moon,
                    NextButton(), ("Menu", ShowMenu, true));
            else
                ShowOverlay($"{late?.Name ?? "A cat"} stayed up too late",
                    $"Every cat has to be in bed before its own timer hits zero. Go for the lowest ring first. Score so far: {score[0]}.",
                    ($"Retry level {level}", () => StartLevel(level), true), ("Menu", ShowMenu, true));
            return;
        }

        int n = players.Count;
        for (int i = 0; i < n; i++) totalCats[i] += roundCats[i];
        string Tally(int[] v) => string.Join(", ", Enumerable.Range(0, n).Select(i => $"{names[i]} {v[i]}"));
        if (phase == Phase.Won)
        {
            int top = roundCats.Take(n).Max();
            var leaders = Enumerable.Range(0, n).Where(i => roundCats[i] == top).ToList();
            if (leaders.Count == 1) roundsWon[leaders[0]]++;
            if (level < MaxLevel)
            {
                ShowOverlay(leaders.Count == 1 ? $"{names[leaders[0]]} wins the round" : "This round is a tie",
                    $"Level {level} catches: {Tally(roundCats)}. Rounds won so far: {Tally(roundsWon)}. Points: {Tally(score)}." + moon,
                    NextButton(), ("Menu", ShowMenu, true));
                return;
            }
        }

        // a cat missed bedtime (or level 30 is done): the run is over. Most points wins.
        var order = Enumerable.Range(0, n).OrderByDescending(i => score[i]).ToList();
        bool draw = score[order[0]] == score[order[1]];
        ShowOverlay(draw ? "Game over: it's a draw" : $"{names[order[0]]} wins the game",
            (phase == Phase.Won ? "All 30 levels cleared. " : $"{late?.Name ?? "A cat"} stayed up too late on level {level}. ")
                + $"Points: {Tally(score)}. Rounds won: {Tally(roundsWon)}. Cats caught: {Tally(totalCats)}.",
            ("Play again", () => StartGame(playerCount), true), ("Menu", ShowMenu, true));
    }

    static void ShowMenu()
    {
        multiplayer = false; bonus = false; mars = false;
        SetupLevel(1);                                       // cats to look at behind the menu
        phase = Phase.Menu;
        ShowOverlay("Who's playing?", "",
            ("1 player", () => StartGame(1), true),
            ("2 players", () => StartGame(2), false),
            ("3 players", () => StartGame(3), false));
        RefreshMenu();
    }

    // The menu follows controllers being plugged in or pulled out.
    static void RefreshMenu()
    {
        const string basics = "Get every cat into bed before its timer runs out. Grab 10 moon shards for a bonus round on the moon, or 25 mars rocks for one on Mars. ";
        ovText = pads.Count == 0
            ? basics + "Click the floor to walk, then click a cat inside your circle. Plug in a controller for 2 players, or two controllers for 3."
            : basics + "Mouse: click the floor to walk, click a cat in your circle. Controller: left stick to move, X to catch. "
                + (pads.Count == 1 ? "Player 2 takes the controller; plug in a second one to allow 3 players. "
                                   : "Players 2 and 3 take the controllers. ")
                + "Whoever has the most points at the end wins.";
        // 2 players needs one controller, 3 players needs two
        ovButtons[1] = (ovButtons[1].label, ovButtons[1].act, pads.Count >= 1);
        ovButtons[2] = (ovButtons[2].label, ovButtons[2].act, pads.Count >= 2);
        while (ovSelected > 0 && !ovButtons[ovSelected].enabled) ovSelected--;
        if (nameFocus >= NameFields) nameFocus = -1;
    }

    static void TryCatchNearest(Player p)
    {
        Cat? hit = null; float bestD = Reach + 6;
        foreach (var c in cats)
        {
            if (c.State != CatState.Free) continue;
            float d = Dist(p.X, p.Y, c.X, c.Y);
            if (d <= bestD) { bestD = d; hit = c; }
        }
        if (hit != null) CatchCat(hit, p);
    }

    // ---------- catching ----------
    static void CatchCat(Cat c, Player by)
    {
        roundCats[by.Id]++;
        AddPoints(by, CatValue(c), c.X, c.Y - 50);
        if (c.Gold)
        {
            floats.Add(new FloatText { X = c.X, Y = c.Y - 74, Text = $"golden cat! x{GoldMult}", Life = 1.6f });
            Play(sShard);
        }
        int inBed = cats.Count(k => k.State != CatState.Free);
        c.State = CatState.Hop; c.Hop = 0; c.From = V(c.X, c.Y);
        c.Slot = BedSlot(inBed, CatTotal);
        for (int i = 0; i < 4; i++)
            particles.Add(new Particle { X = c.X + Rand(-14, 14), Y = c.Y - 22, Vx = Rand(-30, 30), Vy = Rand(-90, -50), Life = 1 });
        for (int i = 0; i < 5; i++)
            particles.Add(new Particle { X = c.X + Rand(-20, 20), Y = c.Y - Rand(0, 30), Vx = Rand(-70, 70), Vy = Rand(-80, -10), Life = 0.8f, Star = true });
        Play(sMew);
    }

    static Cat? CatAt(Vector2 p, float radius)
    {
        Cat? hit = null; float bestD = radius;
        foreach (var c in cats)
        {
            if (c.State != CatState.Free) continue;
            float d = Dist(p.X, p.Y, c.X, c.Y - 6);
            if (d < bestD) { bestD = d; hit = c; }
        }
        return hit;
    }

    // ---------- update ----------
    static void Update(float dt)
    {
        clock += dt;
        bannerT -= dt;

        foreach (var h in particles) { h.X += h.Vx * dt; h.Y += h.Vy * dt; h.Life -= dt * 1.1f; }
        particles.RemoveAll(h => h.Life <= 0);
        foreach (var f in floats) { f.Y -= 26 * dt; f.Life -= dt * 1.1f; }
        floats.RemoveAll(f => f.Life <= 0);

        // hops always finish, even after the last click
        foreach (var c in cats)
        {
            if (c.State != CatState.Hop) continue;
            c.Hop += dt / 0.55f;
            float k = MathF.Min(1, c.Hop);
            c.X = c.From.X + (c.Slot.X - c.From.X) * k;
            c.Y = c.From.Y + (c.Slot.Y - c.From.Y) * k;
            if (k >= 1) { c.State = CatState.Bed; c.X = c.Slot.X; c.Y = c.Slot.Y; }
        }

        if (phase == Phase.Play && cats.All(c => c.State == CatState.Bed))
        {
            phase = Phase.Won; overlayAt = clock + 0.7f;
            if (level > Best) { bests[multiplayer ? 1 : 0] = level; SaveBest(); }
            BankPoints();
            Play(sWin);
        }
        if ((phase == Phase.Won || phase == Phase.Lost) && overlayAt > 0 && clock >= overlayAt)
        {
            overlayAt = 0;
            var late = cats.FirstOrDefault(c => c.Late);
            ShowRoundResult(late);
        }
        if (phase != Phase.Play) { foreach (var p in players) p.Moving = false; return; }

        UpdateShards(dt);
        if (bonus && !mars)
        {
            bonusT -= dt;
            if (bonusT <= 0)
            {
                bonusT = 0; phase = Phase.Won; overlayAt = clock + 0.9f;
                BankPoints();
                Play(sWin);
                foreach (var p in players) p.Moving = false;
                return;
            }
        }

        // players: the controller stick wins over a clicked destination
        foreach (var p in players)
        {
            float ix = p.InX, iy = p.InY, speed = PlayerSpeed;
            if (ix != 0 || iy != 0)
            {
                p.Target = null;
                speed *= MathF.Min(1, MathF.Sqrt(ix * ix + iy * iy));
            }
            else if (p.Target is Vector2 mt)
            {
                float tdx = mt.X - p.X, tdy = mt.Y - p.Y;
                if (MathF.Sqrt(tdx * tdx + tdy * tdy) > 8) { ix = tdx; iy = tdy; }
                else if (!p.Dragging) p.Target = null;
            }
            float il = MathF.Sqrt(ix * ix + iy * iy);
            p.Moving = il > 0;
            if (il <= 0) continue;
            float px0 = p.X, py0 = p.Y;
            p.X += ix / il * speed * dt;
            p.Y += iy / il * speed * dt;
            if (MathF.Abs(ix) > 0.2f * il) p.Flip = ix > 0 ? 1 : -1;
            p.Walk += dt * (bonus ? 7 : 14);                 // slow moon hops
            PushOut(p);
            // blocked by a wall or furniture: stop walking on the spot
            if (p.Target != null && !p.Dragging && dt > 0 &&
                Dist(p.X, p.Y, px0, py0) < speed * dt * 0.2f) p.Target = null;
        }

        // cats
        float fleeSpeed = MathF.Min(228, 138 + level * 3.1f), wanderSpeed = 38 + level * 1.6f;
        float flee = Flee + level * 1.5f;                    // how close you get before they bolt
        float dashChance = level > 5 ? MathF.Min(0.4f, (level - 5) * 0.016f) : 0;   // zoomies from level 6
        if (bonus) { fleeSpeed = 150; wanderSpeed = 55; flee = 150; dashChance = 0.25f; }
        foreach (var c in cats)
        {
            if (c.State != CatState.Free) { c.Near = false; continue; }
            if (!bonus || mars) c.T -= dt;
            if (c.T <= 0 && mars)
            {
                // Mars is a bonus round: a cat left too long just scampers off, nobody loses
                c.Gone = true;
                floats.Add(new FloatText { X = c.X, Y = c.Y - 66, Text = "ran off!", Life = 1.6f });
                for (int i = 0; i < 6; i++)
                    particles.Add(new Particle { X = c.X + Rand(-14, 14), Y = c.Y - Rand(0, 24), Vx = Rand(-90, 90), Vy = Rand(-90, -20), Life = 0.8f, Star = true });
                continue;
            }
            if (c.T <= 0)
            {
                c.T = 0; c.Late = true; phase = Phase.Lost; overlayAt = clock + 0.9f;
                Array.Clear(roundPts);                      // points only count once the level is cleared
                floats.Add(new FloatText { X = c.X, Y = c.Y - 66, Text = "not sleepy!", Life = 1.6f });
                Play(sLose);
                return;
            }
            // react to whichever player is closest
            Player np = players[0];
            foreach (var p in players)
                if (Dist(c.X, c.Y, p.X, p.Y) < Dist(c.X, c.Y, np.X, np.Y)) np = p;
            float dx = c.X - np.X, dy = c.Y - np.Y, d = MathF.Max(0.001f, MathF.Sqrt(dx * dx + dy * dy));
            c.Near = d <= Reach;
            float tx = 0, ty = 0;
            if (d < flee)
            {
                float ax = dx / d, ay = dy / d;
                const float m = 80;                         // steer off walls so cats slide out of corners
                if (c.X - BL < m) ax += 1 - (c.X - BL) / m;
                if (BR - c.X < m) ax -= 1 - (BR - c.X) / m;
                if (c.Y - BT < m) ay += 1 - (c.Y - BT) / m;
                if (BB - c.Y < m) ay -= 1 - (BB - c.Y) / m;
                float al = MathF.Sqrt(ax * ax + ay * ay);
                if (al < 0.001f) al = 1;
                float sp = fleeSpeed * (0.65f + 0.35f * (1 - d / flee));
                tx = ax / al * sp; ty = ay / al * sp;
                c.Sitting = false;
            }
            else
            {
                c.WanderT -= dt;
                c.DashT -= dt;
                if (c.WanderT <= 0)
                {
                    c.WanderT = Rand(0.8f, 2.6f);
                    c.Sitting = Rng.NextDouble() < 0.3;
                    c.WanderA = Rand(0, MathF.PI * 2);
                    if (Rng.NextDouble() < dashChance) { c.DashT = Rand(0.35f, 0.7f); c.Sitting = false; }
                }
                float ws = c.DashT > 0 ? fleeSpeed * 0.9f : wanderSpeed;
                if (!c.Sitting) { tx = Cos(c.WanderA) * ws; ty = Sin(c.WanderA) * ws; }
            }
            float s = MathF.Min(1, dt * (bonus ? 2.5f : 8));    // low gravity: cats glide
            c.Vx += (tx - c.Vx) * s; c.Vy += (ty - c.Vy) * s;
            float ox = c.X, oy = c.Y;
            c.X += c.Vx * dt; c.Y += c.Vy * dt;
            PushOut(c);
            if (d >= flee && !c.Sitting && MathF.Abs(c.X - ox) < 0.01f && MathF.Abs(c.Y - oy) < 0.01f) c.WanderT = 0;  // bumped a wall
            if (MathF.Abs(c.Vx) > 6) c.Flip = c.Vx > 0 ? 1 : -1;
        }
        cats.RemoveAll(c => c.Gone);
    }

    // ---------- drawing primitives ----------
    static void Ell(float x, float y, float rx, float ry, Color c, float rotDeg = 0)
    {
        if (rx <= 0 || ry <= 0) return;
        Rlgl.PushMatrix();
        Rlgl.Translatef(x, y, 0);
        if (rotDeg != 0) Rlgl.Rotatef(rotDeg, 0, 0, 1);
        Rlgl.Scalef(rx, ry, 1);
        DrawCircleSector(Vector2.Zero, 1, 0, 360, 48, c);
        Rlgl.PopMatrix();
    }

    // Filled ellipse with an ink outline drawn outside the fill.
    static void EllO(float x, float y, float rx, float ry, Color fill, float lw = LW, float rotDeg = 0)
    {
        Ell(x, y, rx + lw, ry + lw, LineCol, rotDeg);
        Ell(x, y, rx, ry, fill, rotDeg);
    }

    static void Dots(float x, float y, float rx, float ry, int count, float r, Color c, float phase = 0)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i + phase) * MathF.PI * 2 / count;
            DrawCircleV(V(x + Cos(a) * rx, y + Sin(a) * ry), r, c);
        }
    }

    static void Dashed(float x, float y, float rx, float ry, int dashes, float thick, Color c, float phase = 0)
    {
        float stepA = MathF.PI * 2 / dashes;
        for (int i = 0; i < dashes; i++)
        {
            float a0 = (i + phase) * stepA;
            Vector2 prev = V(x + Cos(a0) * rx, y + Sin(a0) * ry);
            for (int k = 1; k <= 3; k++)
            {
                float a = a0 + stepA * 0.5f * k / 3;
                Vector2 p = V(x + Cos(a) * rx, y + Sin(a) * ry);
                DrawLineEx(prev, p, thick, c);
                prev = p;
            }
        }
    }

    static void Line(float x0, float y0, float x1, float y1, float thick, Color c)
    {
        DrawLineEx(V(x0, y0), V(x1, y1), thick, c);
        DrawCircleV(V(x0, y0), thick / 2, c);
        DrawCircleV(V(x1, y1), thick / 2, c);
    }

    // Triangle; grow > 0 fattens it with rounded corners (used for the outline pass).
    static void Tri(Vector2 a, Vector2 b, Vector2 c, Color col, float grow = 0)
    {
        DrawTriangle(a, b, c, col);
        if (grow <= 0) return;
        Line(a.X, a.Y, b.X, b.Y, grow * 2, col);
        Line(b.X, b.Y, c.X, c.Y, grow * 2, col);
        Line(c.X, c.Y, a.X, a.Y, grow * 2, col);
    }

    static Vector2 QuadPoint(Vector2 p0, Vector2 ctrl, Vector2 p1, float t)
    {
        float u = 1 - t;
        return u * u * p0 + 2 * u * t * ctrl + t * t * p1;
    }

    static void Quad(Vector2 p0, Vector2 ctrl, Vector2 p1, float thick, Color c)
    {
        Vector2 prev = p0;
        DrawCircleV(p0, thick / 2, c);
        for (int i = 1; i <= 16; i++)
        {
            Vector2 p = QuadPoint(p0, ctrl, p1, i / 16f);
            DrawLineEx(prev, p, thick, c);
            DrawCircleV(p, thick / 2, c);
            prev = p;
        }
    }

    static void Arc(float x, float y, float r, float deg0, float deg1, float thick, Color c) =>
        DrawRing(V(x, y), r - thick / 2, r + thick / 2, deg0, deg1, 24, c);

    static void RRect(float x, float y, float w, float h, float r, Color c) =>
        DrawRectangleRounded(new Rectangle(x, y, w, h), MathF.Min(1, 2 * r / MathF.Min(w, h)), 12, c);

    static void RRectO(float x, float y, float w, float h, float r, Color fill, float lw = LW)
    {
        RRect(x - lw, y - lw, w + lw * 2, h + lw * 2, r + lw, LineCol);
        RRect(x, y, w, h, r, fill);
    }

    static void Glow(float x, float y, float r, Color c, float a) =>
        DrawCircleGradient((int)x, (int)y, r, Fade(c, a), Fade(c, 0));

    static Vector2 TextSize(string s, float size) => MeasureTextEx(font, s, size, 0);

    static void Text(string s, float x, float y, float size, Color c, bool center = true)
    {
        var m = TextSize(s, size);
        DrawTextEx(font, s, center ? V(x - m.X / 2, y - m.Y / 2) : V(x, y - m.Y / 2), size, 0, c);
    }

    static void TextO(string s, float x, float y, float size, Color fill, Color outline, float ow)
    {
        for (int i = 0; i < 8; i++)
            Text(s, x + Cos(i * MathF.PI / 4) * ow, y + Sin(i * MathF.PI / 4) * ow, size, outline);
        Text(s, x, y, size, fill);
    }

    static List<string> Wrap(string s, float size, float maxW)
    {
        var lines = new List<string>(); string line = "";
        foreach (var word in s.Split(' '))
        {
            string test = line.Length == 0 ? word : line + " " + word;
            if (TextSize(test, size).X > maxW && line.Length > 0) { lines.Add(line); line = word; }
            else line = test;
        }
        if (line.Length > 0) lines.Add(line);
        return lines;
    }

    static void Paw(float x, float y, float s, Color c)
    {
        Ell(x, y + 2.5f * s, 6 * s, 4.6f * s, c);
        DrawCircleV(V(x - 6.2f * s, y - 2.6f * s), 2.3f * s, c);
        DrawCircleV(V(x - 2.2f * s, y - 6.2f * s), 2.4f * s, c);
        DrawCircleV(V(x + 2.4f * s, y - 6.2f * s), 2.4f * s, c);
        DrawCircleV(V(x + 6.4f * s, y - 2.6f * s), 2.3f * s, c);
    }

    // ---------- the room ----------
    static void DrawRoom()
    {
        // wood floor: three close honey tones, staggered planks
        Color[] planks = { C("#e9caa2"), C("#e4c298"), C("#edd0aa") };
        Color seam = C("#d3ad82");
        DrawRectangleRec(new Rectangle(0, 0, W, H), planks[0]);
        int row = 0;
        for (float y = WallH; y < H; y += 38, row++)
        {
            float off = (row * 67) % 170;
            int i = 0;
            for (float x = -off; x < W; x += 170, i++)
            {
                DrawRectangleRec(new Rectangle(x, y, 170, 38), planks[(i * 2 + row * 3 + (i * row) % 2) % 3]);
                DrawLineEx(V(x, y), V(x, y + 38), 1.5f, seam);
            }
            DrawLineEx(V(0, y), V(W, y), 1.5f, seam);
        }

        // wall: cream plaster above a panelled wainscot
        DrawRectangleRec(new Rectangle(0, 0, W, WallH), C("#f5e7d2"));
        for (int i = 0; i < 24; i++)
            for (int j = 0; j < 2; j++)
                DrawCircleV(V(20 + i * 40 + (j % 2) * 20, 22 + j * 34), 1.6f, C("#ead8be"));
        DrawRectangleRec(new Rectangle(0, 84, W, 34), C("#ecd9bd"));
        for (float x = 0; x < W; x += 48) DrawLineEx(V(x, 88), V(x, 110), 1.5f, C("#dcc5a3"));
        DrawRectangleRec(new Rectangle(0, 82, W, 4), C("#d9bd97"));
        DrawRectangleRec(new Rectangle(0, 110, W, 8), Wood);
        DrawRectangleRec(new Rectangle(0, 116, W, 2), LineCol);

        // round moon-viewing window
        const float wx = 150, wy = 50, wr = 38;
        Ell(wx, wy, wr + 9, wr + 9, LineCol);
        Ell(wx, wy, wr + 7, wr + 7, Wood);
        Ell(wx, wy, wr + 1.5f, wr + 1.5f, LineCol);
        DrawCircleGradient((int)wx, (int)wy, wr, C("#6168b0"), C("#414684"));
        Glow(wx + 12, wy - 8, 26, C("#fff3c4"), 0.5f);
        Ell(wx + 12, wy - 8, 11, 11, C("#fff1c2"));
        Ell(wx + 8, wy - 11, 2.2f, 2.2f, C("#f3dea0")); Ell(wx + 15, wy - 4, 1.6f, 1.6f, C("#f3dea0"));
        foreach (var (sx, sy) in new[] { (-22f, -14f), (-10f, 10f), (-26f, 12f), (2f, -26f), (20f, 20f), (-6f, -22f) })
        {
            float tw = 0.6f + 0.4f * Sin(clock * 2.2f + sx);
            Ell(wx + sx, wy + sy, 1.5f * tw, 1.5f * tw, Cream);
        }
        DrawLineEx(V(wx - 8, wy - wr), V(wx - 8, wy + wr), 3, Wood);
        DrawLineEx(V(wx - wr, wy + 12), V(wx + wr, wy + 12), 3, Wood);
        // moonlight on the floor
        Ell(214, 214, 78, 30, Fade(C("#e6ecff"), 0.22f), -14);

        // fairy lights
        Vector2 f0 = V(236, 10), f1 = V(470, 62), f2 = V(704, 12);
        Quad(f0, f1, f2, 1.6f, LineCol);
        Color[] bulbs = { C("#ffe6a3"), C("#ffc9b0"), C("#f6b7c1"), C("#cfe3b8") };
        for (int i = 0; i < 11; i++)
        {
            Vector2 p = QuadPoint(f0, f1, f2, (i + 0.5f) / 11);
            float flick = 0.75f + 0.25f * Sin(clock * 1.7f + i * 1.9f);
            Glow(p.X, p.Y + 6, 15, bulbs[i % 4], 0.55f * flick);
            Ell(p.X, p.Y + 6, 3.2f, 4.2f, bulbs[i % 4]);
            Ell(p.X - 0.8f, p.Y + 4.6f, 1, 1.3f, Fade(Color.White, 0.8f));
        }

        // shelf with books, a succulent and a daruma
        RRectO(396, 78, 128, 6, 3, Wood);
        RRectO(404, 50, 9, 26, 2, C("#e89aa8"));
        RRectO(416, 45, 8, 31, 2, C("#a9c0cf"));
        RRectO(427, 53, 10, 23, 2, C("#f2d08a"));
        Ell(461, 60, 5, 8, C("#9fbf8f"), -24); Ell(469, 60, 5, 8, C("#9fbf8f"), 24); Ell(465, 57, 5, 9, C("#b4d0a2"));
        RRectO(456, 63, 18, 13, 4, Cream);
        EllO(498, 63, 11, 12, C("#e2625e"));
        Ell(498, 61, 7, 6, Cream);
        Ell(495.5f, 60.5f, 1.2f, 1.4f, FaceCol); Ell(500.5f, 60.5f, 1.2f, 1.4f, FaceCol);
        Arc(498, 63, 1.6f, 20, 160, 1, FaceCol);

        // paper floor lantern and its light
        float lf = 0.9f + 0.1f * Sin(clock * 3.1f) * Sin(clock * 1.3f);
        Glow(600, 118, 250, C("#ffd28a"), 0.34f * lf);
        Line(590, 118, 588, 126, 3, LineCol); Line(610, 118, 612, 126, 3, LineCol);
        RRectO(586, 74, 28, 44, 6, C("#ffe9b4"));
        Glow(600, 96, 24, C("#fffbe6"), 0.9f * lf);
        DrawLineEx(V(586, 89), V(614, 89), 1.4f, Fade(LineCol, 0.55f));
        DrawLineEx(V(586, 104), V(614, 104), 1.4f, Fade(LineCol, 0.55f));
        DrawLineEx(V(600, 74), V(600, 118), 1.4f, Fade(LineCol, 0.55f));
        RRectO(582, 69, 36, 6, 3, Wood);
        RRectO(582, 116, 36, 5, 2.5f, Wood);

        // sign above the bed
        Line(838, 30, 810, 46, 1.5f, LineCol); Line(838, 30, 866, 46, 1.5f, LineCol);
        DrawCircleV(V(838, 30), 2.5f, LineCol);
        RRectO(784, 44, 108, 32, 8, C("#ecd0a6"));
        Text(hasKana ? "おやすみ" : "nap spot", 838, 60, 18, Ink);

        // rug
        EllO(500, 372, 204, 114, Cream);
        Ell(500, 372, 190, 102, C("#c9d7b6"));
        Dashed(500, 372, 176, 90, 44, 2.5f, Cream);
        Paw(500, 372, 4.2f, Fade(Cream, 0.45f));

    }

    static void DrawTable()
    {
        float x = Table.X, y = Table.Y;
        Ell(x, y + 22, 42, 13, Shadow(0.16f));
        RRectO(x - 26, y + 6, 8, 20, 3, C("#b88758")); RRectO(x + 18, y + 6, 8, 20, 3, C("#b88758"));
        EllO(x, y + 2, 38, 24, C("#b88758"));
        EllO(x, y - 3, 38, 24, C("#d8ac7c"));
        Ell(x - 4, y - 6, 28, 15, C("#e2bb8e"));
        // teapot, cup, steam
        EllO(x - 9, y - 7, 9, 7.5f, Cream);
        EllO(x - 9, y - 15, 3, 2, Rose, 1.5f);
        Quad(V(x - 1, y - 7), V(x + 5, y - 8), V(x + 5, y - 13), 3, LineCol);
        Quad(V(x - 1, y - 7), V(x + 5, y - 8), V(x + 5, y - 13), 1.2f, Cream);
        Ell(x - 12, y - 6, 2.4f, 1.6f, Blush);
        EllO(x + 15, y - 1, 5.5f, 4.2f, Cream, 1.6f);
        Ell(x + 15, y - 2, 4, 2.6f, C("#b7cb92"));
        for (int i = 0; i < 2; i++)
        {
            float k = (clock * 0.35f + i * 0.5f) % 1f, sx = x + 15 + Sin(k * 7 + i) * 3;
            Quad(V(sx, y - 6 - k * 22), V(sx + 4, y - 11 - k * 22), V(sx - 1, y - 17 - k * 22), 2, Fade(Color.White, 0.55f * Sin(k * MathF.PI)));
        }
    }

    static void DrawPlant()
    {
        float x = Plant.X, y = Plant.Y;
        Ell(x, y + 28, 30, 9, Shadow(0.16f));
        Color l1 = C("#9cc18d"), l2 = C("#b6d3a4");
        for (int i = 0; i < 5; i++)
        {
            float a = -MathF.PI / 2 + (i - 2) * 0.55f + Sin(clock * 1.1f + i) * 0.03f;
            EllO(x + Cos(a) * 26, y - 10 + Sin(a) * 26, 19, 9.5f, i % 2 == 0 ? l1 : l2, LW, a * 180 / MathF.PI);
        }
        for (int i = 0; i < 5; i++)
        {
            float a = -MathF.PI / 2 + (i - 2) * 0.55f + Sin(clock * 1.1f + i) * 0.03f;
            Line(x + Cos(a) * 12, y - 10 + Sin(a) * 12, x + Cos(a) * 38, y - 10 + Sin(a) * 38, 1.4f, Fade(LineCol, 0.35f));
        }
        RRectO(x - 20, y - 2, 40, 30, 11, Cream);
        RRectO(x - 24, y - 7, 48, 10, 5, C("#f1dcc6"));
        // the pot has a face
        Ell(x - 7, y + 12, 1.6f, 2, FaceCol); Ell(x + 7, y + 12, 1.6f, 2, FaceCol);
        Arc(x, y + 14, 2.2f, 20, 160, 1.3f, FaceCol);
        Ell(x - 12, y + 16, 3, 1.8f, Blush); Ell(x + 12, y + 16, 3, 1.8f, Blush);
    }

    // ---------- cats ----------
    // Head centred on the current origin. Ears and skull share one outline.
    static void DrawCatHead(Coat k, Eyes eyes, float t)
    {
        Vector2 la = V(-16.5f, -4), lb = V(-13.5f, -23), lc = V(-2, -13);
        Vector2 ra = V(16.5f, -4), rb = V(13.5f, -23), rc = V(2, -13);
        Tri(la, lb, lc, LineCol, LW); Tri(ra, rb, rc, LineCol, LW);
        Ell(0, 0, 19 + LW, 16 + LW, LineCol);
        Tri(la, lb, lc, k.Ear); Tri(ra, rb, rc, k.P == Pattern.Calico ? k.Light : k.Ear);
        Ell(0, 0, 19, 16, k.Base);
        Tri(V(-13.5f, -8), V(-12.6f, -18.5f), V(-6.5f, -12.5f), C("#f6b9bf"));
        Tri(V(13.5f, -8), V(12.6f, -18.5f), V(6.5f, -12.5f), C("#f6b9bf"));

        switch (k.P)
        {
            case Pattern.Tabby:
                Line(-4.5f, -14, -4.5f, -9.5f, 2.2f, k.Mark);
                Line(0, -15, 0, -9, 2.2f, k.Mark);
                Line(4.5f, -14, 4.5f, -9.5f, 2.2f, k.Mark);
                Ell(0, 7.5f, 7.5f, 5.5f, k.Light);
                break;
            case Pattern.Solid:
                if (!k.DarkFace) Ell(0, 7.5f, 7.5f, 5.5f, k.Light);
                break;
            case Pattern.Tuxedo:
                Ell(0, 7.5f, 10, 7.5f, k.Light);
                Ell(0, 1, 3.2f, 6, k.Light);
                break;
            case Pattern.Calico:
                Ell(-9.5f, -7, 7.5f, 6.5f, k.Mark);
                Ell(10, -7.5f, 6.5f, 6, k.Light);
                break;
            case Pattern.Siamese:
                Ell(0, 4.5f, 12.5f, 9, k.Mark);
                break;
        }

        bool darkAtEyes = k.DarkFace;
        bool darkAtMouth = k.DarkFace && k.P != Pattern.Tuxedo;
        Color eyeLine = darkAtEyes ? Cream : FaceCol, mouthLine = darkAtMouth ? Cream : FaceCol;
        const float ex = 8.5f, ey = 1.5f;
        bool blink = eyes == Eyes.Open && (t % 3.7f) < 0.12f;

        if (eyes == Eyes.Sleep || blink)
        {
            Arc(-ex, ey - 1.5f, 3, 20, 160, 1.7f, eyeLine); Arc(ex, ey - 1.5f, 3, 20, 160, 1.7f, eyeLine);
        }
        else if (eyes == Eyes.Happy)
        {
            Arc(-ex, ey + 1.5f, 3.2f, 200, 340, 1.8f, eyeLine); Arc(ex, ey + 1.5f, 3.2f, 200, 340, 1.8f, eyeLine);
        }
        else if (eyes == Eyes.Late)
        {
            foreach (float sx in new[] { -ex, ex })
            {
                Ell(sx, ey, 5, 5, FaceCol); Ell(sx, ey, 3.9f, 3.9f, Color.White); Ell(sx, ey, 1.5f, 1.5f, FaceCol);
            }
        }
        else
        {
            foreach (float sx in new[] { -ex, ex })
            {
                if (k.Iris is Color iris)
                {
                    Ell(sx, ey, 3.9f, 4.5f, FaceCol); Ell(sx, ey, 3, 3.6f, iris); Ell(sx, ey + 0.3f, 1.5f, 2.6f, FaceCol);
                }
                else Ell(sx, ey, 3, 3.9f, FaceCol);
                Ell(sx - 1.1f, ey - 1.5f, 1.2f, 1.2f, Color.White);
                Ell(sx + 1.1f, ey + 1.7f, 0.6f, 0.6f, Color.White);
            }
        }
        // nose, mouth, blush, whiskers
        Tri(V(-1.7f, 4.6f), V(1.7f, 4.6f), V(0, 6.4f), C("#ee8f9c"), 0.5f);
        Arc(-2.1f, 6.8f, 2.1f, 0, 180, 1.3f, mouthLine);
        Arc(2.1f, 6.8f, 2.1f, 0, 180, 1.3f, mouthLine);
        Ell(-13.5f, 6.5f, 3.4f, 2.1f, Blush); Ell(13.5f, 6.5f, 3.4f, 2.1f, Blush);
        Color wh = Fade(LineCol, 0.55f);
        Line(-18, 4, -24, 2.5f, 1.1f, wh); Line(-18, 7.5f, -24, 8.5f, 1.1f, wh);
        Line(18, 4, 24, 2.5f, 1.1f, wh); Line(18, 7.5f, 24, 8.5f, 1.1f, wh);
        if (bonus) Helmet(0, -3, 27);
    }

    static void DrawCat(Cat c, float x, float y, float s, Eyes eyes)
    {
        var k = c.Coat; float t = clock + c.Phase;
        float speed = MathF.Sqrt(c.Vx * c.Vx + c.Vy * c.Vy);
        bool moving = eyes == Eyes.Open && speed > 20, fleeing = moving && speed > 95;
        float bob = moving ? -MathF.Abs(Sin(t * 13)) * 3 : Sin(t * 3) * 0.7f;
        if (bonus) bob = moving ? -MathF.Abs(Sin(t * 6)) * 11 : -3 + Sin(t * 2) * 3;     // moon hops
        if (c.Gold) Glow(x, y + 4 * s, 46 * s, C("#ffe27a"), 0.55f + 0.15f * Sin(t * 4));

        Rlgl.PushMatrix();
        Rlgl.Translatef(x, y, 0);
        Rlgl.Scalef(s * c.Flip, s, 1);
        Ell(0, 22, 21, 5.5f, Shadow(0.18f));
        Rlgl.Translatef(0, bob, 0);

        // tail
        float wag = Sin(t * 5) * 6;
        Vector2 t0 = V(-11, 12), t1 = V(-31, 9), t2 = V(-24 + wag, -12);
        Quad(t0, t1, t2, 5.6f + LW * 2, LineCol); Quad(t0, t1, t2, 5.6f, k.Tail);
        // feet
        float st = moving ? Sin(t * 13) * 3.5f : 0;
        EllO(-7 + st, 19.5f, 5, 3.4f, k.Paw); EllO(8 - st, 19.5f, 5, 3.4f, k.Paw);
        // body
        EllO(0, 9.5f, 15, 11, k.Base);
        if (k.P == Pattern.Tabby) { Line(-12.5f, 6, -9.5f, 7.5f, 2.2f, k.Mark); Line(-13, 10.5f, -10, 11.5f, 2.2f, k.Mark); }
        if (k.P == Pattern.Calico) Ell(-7, 9, 6, 5, k.Mark);
        if (k.P != Pattern.Calico && k.P != Pattern.Siamese) Ell(3.5f, 14, 7, 5, k.Light);

        Rlgl.PushMatrix();
        Rlgl.Translatef(4, -8, 0);
        DrawCatHead(k, eyes, t);
        Rlgl.PopMatrix();

        if (fleeing)
        {
            for (int i = 0; i < 2; i++)
            {
                float kk = (t * 2.2f + i * 0.5f) % 1f;
                Ell(-18 - kk * 12, -22 - i * 9 - kk * 5, 2.2f * (1 - kk), 3.2f * (1 - kk), C("#a9d8ee"), 30);
            }
        }
        Rlgl.PopMatrix();
        if (c.Gold) GoldSparkle(x, y - 6 * s, s, t);
    }

    static void DrawSleepingCat(Cat c, float x, float y, float s)
    {
        var k = c.Coat; float t = clock + c.Phase;
        if (c.Gold) Glow(x, y, 34 * s, C("#ffe27a"), 0.5f + 0.12f * Sin(t * 3));
        Rlgl.PushMatrix();
        Rlgl.Translatef(x, y, 0);
        Rlgl.Scalef(s * c.Flip, s * (1 + 0.03f * Sin(t * 2)), 1);
        Vector2 t0 = V(16, 4), t1 = V(15, 20), t2 = V(-7, 15);
        Quad(t0, t1, t2, 5.6f + LW * 2, LineCol);
        EllO(3, 0, 19, 13.5f, k.Base);
        Quad(t0, t1, t2, 5.6f, k.Tail);
        if (k.P == Pattern.Tabby) { Line(4, -11.5f, 4.5f, -7, 2.2f, k.Mark); Line(10, -10.5f, 10, -6, 2.2f, k.Mark); Line(15.5f, -7.5f, 15, -3.5f, 2.2f, k.Mark); }
        if (k.P == Pattern.Calico) Ell(11, -4, 7, 5.5f, k.Mark);
        Rlgl.PushMatrix();
        Rlgl.Translatef(-7, 4, 0);
        Rlgl.Scalef(0.7f, 0.7f, 1);
        DrawCatHead(k, Eyes.Sleep, t);
        Rlgl.PopMatrix();
        Rlgl.PopMatrix();
    }

    // Twinkles circling a golden cat.
    static void GoldSparkle(float x, float y, float s, float t)
    {
        for (int i = 0; i < 3; i++)
        {
            float a = t * 1.6f + i * 2.1f;
            DrawStar(x + Cos(a) * 27 * s, y + Sin(a * 1.3f) * 20 * s, (0.55f + 0.35f * Sin(t * 5 + i * 2)) * s, C("#fff3a8"));
        }
    }

    static void DrawTimer(Cat c)
    {
        float frac = c.T / c.TMax; bool urgent = c.T < 3;
        float x = c.X + (urgent ? Sin(clock * 40) * 1.5f : 0), y = c.Y - 58;
        Color col = urgent ? C("#ee6a6a") : (frac < 0.5f ? C("#f0b24f") : C("#7fba8c"));
        float r = urgent ? 15 + Sin(clock * 12) * 1.2f : 14;
        Tri(V(x - 4, y + r), V(x + 4, y + r), V(x, y + r + 7), LineCol, 1.5f);
        EllO(x, y, r + 2, r + 2, Cream);
        Tri(V(x - 3.2f, y + r), V(x + 3.2f, y + r), V(x, y + r + 5.5f), Cream);
        DrawRing(V(x, y), r - 4.5f, r, 0, 360, 48, C("#ecdcc6"));
        DrawRing(V(x, y), r - 4.5f, r, -90, -90 + 360 * MathF.Max(0.003f, frac), 48, col);
        Text(((int)MathF.Ceiling(c.T)).ToString(), x, y, 12.5f, urgent ? C("#d9534f") : Ink);
        // on Mars the payout climbs as the timer drops, so show what the cat is worth right now
        if (mars) TextO($"+{CatValue(c)}", x, y - r - 15, 17, C("#fff3bf"), LineCol, 2.2f);
    }

    // ---------- the players: chibi kids in animal onesies ----------
    // Player 1: pink cat onesie, brown scalloped fringe, brown eyes.
    // Player 2: blue bunny onesie, dark straight fringe, teal eyes, round glasses.
    // Player 3: yellow bear onesie, ginger parted fringe, green eyes, freckles.
    static readonly Color[] SuitShade = { C("#ebb5c0"), C("#b1c9e6"), C("#e8cb7a") };
    static readonly Color[] SkinCols = { C("#ffe6d5"), C("#fbdcc4"), C("#ffe2cc") };
    static readonly Color[] HairCols = { C("#8b5e4b"), C("#4b4559"), C("#d9824a") };
    static readonly Color[] IrisCols = { C("#a8664f"), C("#6fb3a0"), C("#7dab5e") };
    static readonly Color[] RingCols = { C("#fbf3e4"), C("#cfe2fb"), C("#fbe9ac") };

    static void DrawPlayer(Player p)
    {
        int id = Math.Clamp(p.Id, 0, 2);
        bool cat = id == 0, bunny = id == 1, bear = id == 2;
        bool astro = bonus;
        float bob = p.Moving ? -MathF.Abs(Sin(p.Walk)) * (astro ? 9f : 2.6f) : Sin(clock * 2.5f + id * 1.7f) * 0.7f;
        Color accent = SuitShade[id];
        Color suit = astro ? C("#f6f6fa") : SuitCols[id], suitShade = astro ? C("#d0d3e0") : SuitShade[id], skin = SkinCols[id], hair = HairCols[id], iris = IrisCols[id];

        // reach circle: a ring of soft dots in the player's colour
        Ell(p.X, p.Y + 8, Reach, Reach, Fade(RingCols[id], 0.10f));
        Dots(p.X, p.Y + 8, Reach, Reach, 30, 2.6f, Fade(RingCols[id], 0.9f), clock * (bunny ? -0.9f : 0.9f) + id * 0.33f);

        Rlgl.PushMatrix();
        Rlgl.Translatef(p.X, p.Y, 0);
        Ell(0, 24, 17, 5, Shadow(0.2f));
        Rlgl.Scalef(p.Flip, 1, 1);
        float st = p.Moving ? Sin(p.Walk) * 3.5f : 0;
        EllO(-6 + st, 21.5f, 5.5f, 3.6f, suitShade); EllO(6 - st, 21.5f, 5.5f, 3.6f, suitShade);
        Rlgl.Translatef(0, bob, 0);

        // tail, arms, body
        if (astro) RRectO(-19, -3, 9, 20, 4, suitShade);         // life-support pack
        else if (bunny) EllO(-13, 13, 4.8f, 4.8f, Cream);
        else if (bear) EllO(-12.5f, 14, 3.4f, 3.4f, suitShade);
        else { Quad(V(-9, 14), V(-20, 16), V(-18, 5), 4 + LW * 2, LineCol); Quad(V(-9, 14), V(-20, 16), V(-18, 5), 4, suit); }
        Line(-9, 4, -15.5f, 10 - st * 0.7f, 5.5f + LW * 2, LineCol); Line(9, 4, 15.5f, 10 + st * 0.7f, 5.5f + LW * 2, LineCol);
        EllO(0, 8.5f, 12, 12.5f, suit);
        Line(-9, 4, -15.5f, 10 - st * 0.7f, 5.5f, suit); Line(9, 4, 15.5f, 10 + st * 0.7f, 5.5f, suit);
        if (astro)
        {
            RRectO(-6, 6, 12, 9, 3, accent, 1.5f);
            DrawCircleV(V(-2.6f, 10.5f), 1.4f, Cream); DrawCircleV(V(2.6f, 10.5f), 1.4f, C("#ee6a6a"));
        }
        else Ell(0, 11, 7, 7.5f, Cream);

        // hood with animal ears (one outline for the whole silhouette)
        if (astro)
        {
            // space helmet: antenna, ear pieces, white shell, visor rim in the player's colour
            Line(13, -38, 18, -51, 2.4f, LineCol); EllO(18, -52, 3.2f, 3.2f, accent, 1.5f);
            EllO(-21.5f, -19, 4, 6.5f, accent); EllO(21.5f, -19, 4, 6.5f, accent);
            Ell(0, -21, 22 + LW, 20 + LW, LineCol);
            Ell(0, -21, 22, 20, suit);
            Ell(1.5f, -18, 19.5f, 17.5f, accent);
        }
        else if (bunny)
        {
            float flop = Sin(clock * 2.5f + 1) * 2 + (p.Moving ? Sin(p.Walk) * 4 : 0);
            Ell(-9, -51, 5.2f + LW, 14 + LW, LineCol, -9 + flop); Ell(9, -51, 5.2f + LW, 14 + LW, LineCol, 9 + flop);
            Ell(0, -21, 22 + LW, 20 + LW, LineCol);
            Ell(-9, -51, 5.2f, 14, suit, -9 + flop); Ell(9, -51, 5.2f, 14, suit, 9 + flop);
            Ell(0, -21, 22, 20, suit);
            Ell(-9, -52, 2.2f, 9.5f, C("#f6b9bf"), -9 + flop); Ell(9, -52, 2.2f, 9.5f, C("#f6b9bf"), 9 + flop);
        }
        else if (bear)
        {
            Ell(-16, -37, 7.5f + LW, 7.5f + LW, LineCol); Ell(16, -37, 7.5f + LW, 7.5f + LW, LineCol);
            Ell(0, -21, 22 + LW, 20 + LW, LineCol);
            Ell(-16, -37, 7.5f, 7.5f, suit); Ell(16, -37, 7.5f, 7.5f, suit);
            Ell(0, -21, 22, 20, suit);
            Ell(-16.5f, -37.5f, 3.8f, 3.8f, suitShade); Ell(16.5f, -37.5f, 3.8f, 3.8f, suitShade);
        }
        else
        {
            Vector2 la = V(-19, -29), lb = V(-15, -46), lc = V(-4, -38);
            Vector2 ra = V(19, -29), rb = V(15, -46), rc = V(4, -38);
            Tri(la, lb, lc, LineCol, LW); Tri(ra, rb, rc, LineCol, LW);
            Ell(0, -21, 22 + LW, 20 + LW, LineCol);
            Tri(la, lb, lc, suit); Tri(ra, rb, rc, suit);
            Ell(0, -21, 22, 20, suit);
            Tri(V(-16, -32), V(-14.2f, -41.5f), V(-8, -37), Cream); Tri(V(16, -32), V(14.2f, -41.5f), V(8, -37), Cream);
        }

        // face (nudged toward the walking direction)
        Rlgl.Translatef(1.5f, 0, 0);
        EllO(0, -18, 16.5f, 14.5f, skin, 1.6f);
        Rlgl.PushMatrix();
        Rlgl.Translatef(0, -20.5f, 0);
        Rlgl.Scalef(15.8f, 12, 1);
        DrawCircleSector(Vector2.Zero, 1, 180, 360, 36, hair);
        Rlgl.PopMatrix();
        if (bunny)
        {
            RRect(-14, -25, 28, 7.5f, 2.5f, hair);
            Ell(-14.4f, -14.5f, 2.8f, 9, hair); Ell(14.4f, -14.5f, 2.8f, 9, hair);
        }
        else if (bear)
        {
            // parted in the middle, swept to both sides
            Ell(-8, -21.5f, 8.5f, 4.6f, hair, -14); Ell(8, -21.5f, 8.5f, 4.6f, hair, 14);
            Ell(-14.8f, -18.5f, 2.2f, 4, hair); Ell(14.8f, -18.5f, 2.2f, 4, hair);
        }
        else
        {
            Ell(-8.5f, -20.5f, 5.2f, 3.6f, hair); Ell(0, -20, 5.6f, 4, hair); Ell(8.5f, -20.5f, 5.2f, 3.6f, hair);
            Ell(-14.6f, -16.5f, 2.4f, 6, hair); Ell(14.6f, -16.5f, 2.4f, 6, hair);
        }

        const float ex = 6.6f, ey = -12.5f;
        bool blink = ((clock + id * 1.3f) % 4.1f) < 0.12f;
        foreach (float sx in new[] { -ex, ex })
        {
            if (blink) { Arc(sx, ey - 1, 3, 20, 160, 1.7f, FaceCol); continue; }
            Ell(sx, ey, 3.4f, 4.5f, FaceCol);
            Ell(sx, ey + 1.5f, 2.3f, 2.5f, iris);
            Ell(sx - 1.2f, ey - 1.9f, 1.4f, 1.4f, Color.White);
            Ell(sx + 1.3f, ey + 2, 0.7f, 0.7f, Color.White);
        }
        if (bunny)
        {
            DrawRing(V(-ex, ey), 5.1f, 6.2f, 0, 360, 28, LineCol);
            DrawRing(V(ex, ey), 5.1f, 6.2f, 0, 360, 28, LineCol);
            Line(-0.5f, ey - 0.5f, 0.5f, ey - 0.5f, 1.2f, LineCol);
        }
        Ell(-11, -6.5f, 3.4f, 2, Blush); Ell(11, -6.5f, 3.4f, 2, Blush);
        if (bear)
        {
            Color freckle = C("#d49574");
            foreach (float sx in new[] { -1f, 1f })
            {
                DrawCircleV(V(sx * 9.5f, -7.6f), 0.7f, freckle); DrawCircleV(V(sx * 11.5f, -6.4f), 0.7f, freckle); DrawCircleV(V(sx * 12.8f, -8), 0.7f, freckle);
            }
        }
        if (p.Moving) Ell(0, -6.2f, 1.8f, 2.1f, C("#c9605f"));
        else if (bear) Arc(0, -8.4f, 3.2f, 15, 165, 1.5f, FaceCol);
        else Arc(0, -7.6f, 2.2f, 20, 160, 1.4f, FaceCol);
        if (astro)
        {
            Ell(0, -18, 16.5f, 14.5f, Fade(C("#bfe4ff"), 0.22f));           // visor glass
            Arc(0, -18, 12, 195, 250, 2.4f, Fade(Color.White, 0.75f));
        }
        Rlgl.PopMatrix();

        string tag = names[id].Trim();
        if (tag.Length > 0 && phase != Phase.Menu)
        {
            float tw = TextSize(tag, 11).X + 16, ty = p.Y - (bunny && !astro ? 80 : 63) + bob;
            RRectO(p.X - tw / 2, ty - 8, tw, 16, 8, suit, 1.5f);
            Text(tag, p.X, ty, 11, Ink);
        }
    }

    static void DrawHeart(float x, float y, float s)
    {
        if (s <= 0) return;
        Rlgl.PushMatrix();
        Rlgl.Translatef(x, y, 0);
        Rlgl.Scalef(s, s, 1);
        DrawCircleV(V(-3.4f, -4), 4.2f, Rose);
        DrawCircleV(V(3.4f, -4), 4.2f, Rose);
        DrawTriangle(V(-7.2f, -2.2f), V(0, 6.5f), V(7.2f, -2.2f), Rose);
        DrawCircleV(V(-4.2f, -5.2f), 1.3f, Fade(Color.White, 0.8f));
        Rlgl.PopMatrix();
    }

    static void DrawStar(float x, float y, float s, Color c)
    {
        if (s <= 0) return;
        Ell(x, y, 5.5f * s, 1.5f * s, c); Ell(x, y, 1.5f * s, 5.5f * s, c);
        Ell(x, y, 2.2f * s, 2.2f * s, c);
    }

    // ---------- scene ----------
    static void DrawScene()
    {
        DrawMapBack();
        DrawBed();
        int n = cats.Count;
        float bedScale = Math.Clamp(1.02f - n * 0.035f, 0.6f, 0.92f);

        var inBed = cats.Where(c => c.State == CatState.Bed).OrderBy(c => c.Y).ToList();
        foreach (var c in inBed) DrawSleepingCat(c, c.X, c.Y, bedScale);

        // where the player is walking to
        if (players[0].Target is Vector2 mt && phase == Phase.Play)
            Paw(mt.X, mt.Y, 1 + Sin(clock * 8) * 0.08f, Fade(Color.White, 0.8f));

        // in-reach markers under cats
        foreach (var c in cats)
        {
            if (c.State == CatState.Free && c.Near && phase == Phase.Play)
            {
                float rr = 28 + Sin(clock * 9) * 2;
                Ell(c.X, c.Y + 20, rr + 2, 12, Rose);
                Ell(c.X, c.Y + 20, rr - 1, 9, C("#fbe3e3"));
            }
        }

        // furniture, cats and the player, sorted back to front
        var items = MapProps();
        foreach (var p in players)
        {
            var pl = p;
            items.Add((pl.Y, () => DrawPlayer(pl)));
        }
        foreach (var c in cats)
        {
            if (c.State != CatState.Free) continue;
            var cat = c;
            items.Add((cat.Y, () => DrawCat(cat, cat.X, cat.Y, 1, cat.Late ? Eyes.Late : Eyes.Open)));
        }
        foreach (var s in shardList)
        {
            var sh = s;
            items.Add((sh.Y, () => DrawShard(sh)));
        }
        foreach (var it in items.OrderBy(i => i.y)) it.draw();

        DrawAmbience();

        if (!bonus || mars) foreach (var c in cats) if (c.State == CatState.Free) DrawTimer(c);

        foreach (var c in cats)
        {
            if (c.State != CatState.Hop) continue;
            float k = MathF.Min(1, c.Hop);
            DrawCat(c, c.X, c.Y - Sin(k * MathF.PI) * 95, 1 + (bedScale - 1) * k, Eyes.Happy);
        }

        if (inBed.Count > 0)
        {
            for (int i = 0; i < 3; i++)
            {
                float k = (clock * 0.4f + i / 3f) % 1f;
                TextO("z", Bed.X + 34 + k * 30 + Sin(k * 6) * 5, Bed.Y - 62 - k * 56, 13 + k * 12,
                    Fade(C("#8088c8"), Sin(k * MathF.PI)), Fade(Cream, Sin(k * MathF.PI) * 0.9f), 1.6f);
            }
        }

        foreach (var h in particles)
        {
            float grow = MathF.Min(1, h.Life * 3);
            if (h.Star) DrawStar(h.X, h.Y, (0.6f + (1 - h.Life) * 0.5f) * grow, C("#ffe9a3"));
            else DrawHeart(h.X, h.Y, (0.75f + (1 - h.Life) * 0.6f) * grow);
        }
        foreach (var f in floats)
        {
            float a = Math.Clamp(f.Life, 0, 1);
            TextO(f.Text, f.X, f.Y, 17, Fade(RoseDeep, a), Fade(Cream, a), 2.2f);
        }
        DrawBanner();
        DrawBonusClock();
    }

    // Overlay card, drawn in room coordinates. Stores the button rectangles for hit-testing.
    static readonly Cat cardCat = new() { Coat = Coats[0], Flip = -1 };

    static void DrawOverlay(Vector2 mouseVirtual)
    {
        ovRects.Clear();
        if (!overlayVisible) return;
        DrawRectangleRec(new Rectangle(0, 0, W, H), Fade(Dusk, 0.42f));
        const float textSize = 18, lineH = 26, bh = 48, gap = 18, bSize = 20;
        float[] widths = ovButtons.Select(b => TextSize(b.label, bSize).X + 52).ToArray();
        float rowW = widths.Sum() + gap * (widths.Length - 1);
        float cw = MathF.Max(phase == Phase.Menu && NameFields == 3 ? 580 : 520, rowW + 80);
        var lines = Wrap(ovText, textSize, cw - 80);
        bool fields = phase == Phase.Menu;
        float ch = 46 + 40 + 12 + lines.Count * lineH + 20 + bh + 40 + (fields ? 82 : 0);
        float cx = W / 2, top = (H - ch) / 2 + 14;
        RRect(cx - cw / 2 - 2, top + 6, cw + 4, ch, 26, Shadow(0.25f));
        RRectO(cx - cw / 2, top, cw, ch, 24, Cream, 2.5f);
        DrawSleepingCat(cardCat, cx, top - 20, 2.1f);
        float y = top + 46 + 12;
        Text(ovTitle, cx, y, 32, RoseDeep);
        y += 24 + 14;
        foreach (var l in lines) { Text(l, cx, y + lineH / 2, textSize, Ink); y += lineH; }
        y += 20;

        Array.Clear(nameRects);
        if (fields)
        {
            int nf = NameFields;
            float fw = nf == 3 ? 160 : 200, fgap = nf == 3 ? 16 : 24, fh = 40;
            float fx0 = cx - (nf * fw + (nf - 1) * fgap) / 2;
            for (int i = 0; i < nf; i++)
            {
                float fx = fx0 + i * (fw + fgap), fy = y + 22;
                bool focus = nameFocus == i, empty = names[i].Length == 0;
                Text($"Player {i + 1} name", fx + fw / 2, y + 8, 13, Fade(Ink, 0.8f));
                nameRects[i] = new Rectangle(fx, fy + HUD, fw, fh);
                if (focus) RRect(fx - 5, fy - 5, fw + 10, fh + 10, 17, RoseDeep);
                RRectO(fx, fy, fw, fh, 12, focus ? Color.White : SuitCols[i]);
                if (empty && !focus) Text("click to type", fx + fw / 2, fy + fh / 2, 16, Fade(Ink, 0.4f));
                else
                {
                    Text(names[i], fx + fw / 2, fy + fh / 2, 18, Ink);
                    if (focus && clock % 1f < 0.55f)
                    {
                        float cxr = fx + fw / 2 + TextSize(names[i], 18).X / 2 + 3;
                        DrawLineEx(V(cxr, fy + 9), V(cxr, fy + fh - 9), 2, Ink);
                    }
                }
            }
            y += 22 + fh + 20;
        }

        float bx = cx - rowW / 2;
        for (int i = 0; i < ovButtons.Count; i++)
        {
            var b = ovButtons[i];
            float bw = widths[i];
            var hitRect = new Rectangle(bx, y + HUD, bw, bh + 5);
            ovRects.Add(hitRect);
            bool hover = b.enabled && Hit(hitRect, mouseVirtual);
            bool selected = b.enabled && padConnected && i == ovSelected;
            float press = hover && IsMouseButtonDown(MouseButton.Left) ? 3 : 0;
            bool secondary = b.label == "Menu";
            Color face = !b.enabled ? C("#e6d8c4") : secondary ? (hover ? Color.White : Paper) : (hover ? C("#f0aab6") : Rose);
            Color under = !b.enabled ? C("#cdbda6") : secondary ? C("#d9c4a4") : RoseDeep;
            RRectO(bx, y + 5, bw, bh, 24, under);
            RRectO(bx, y + press, bw, bh, 24, face);
            Text(b.label, bx + bw / 2, y + bh / 2 + press, bSize, !b.enabled ? Fade(Ink, 0.45f) : secondary ? Ink : Color.White);
            if (selected) Paw(bx + bw / 2, y + bh + 22, 0.85f + Sin(clock * 6) * 0.06f, RoseDeep);
            bx += bw + gap;
        }
    }

    // HUD strip, drawn in virtual window coordinates.
    static void DrawHud()
    {
        DrawRectangleRec(new Rectangle(0, 0, W, HUD), Paper);
        DrawRectangleRec(new Rectangle(0, HUD - 3, W, 3), LineCol);
        Paw(34, 31, 1.5f, Rose);
        if (hasKana)
        {
            Text("Catnap Roundup", 58, 24, 27, Ink, center: false);
            Text("ねこ おやすみ", 60, 47, 13, RoseDeep, center: false);
        }
        else Text("Catnap Roundup", 58, 30, 28, Ink, center: false);

        float x = W - 20;
        const float size = 17, pad = 12, h = 34;
        float Chip(string label, string value, Color bg, float iconW = 0)
        {
            float lw = label.Length > 0 ? TextSize(label, size).X : iconW, vw = value.Length > 0 ? TextSize(value, size).X + 7 : 0;
            float w = lw + vw + pad * 2;
            x -= w;
            RRectO(x, (HUD - 3 - h) / 2, w, h, h / 2, bg);
            if (label.Length > 0) Text(label, x + pad, (HUD - 3) / 2, size, Ink, center: false);
            if (value.Length > 0) Text(value, x + pad + lw + 7, (HUD - 3) / 2, size, RoseDeep, center: false);
            float left = x;
            x -= 8;
            return left;
        }

        float right = x;
        float sLeft = Chip(soundOn ? "Sound on" : "Sound off", "", C("#d5e3c4"));
        soundRect = new Rectangle(sLeft, (HUD - 3 - 34) / 2, right - sLeft, 34);
        if (!(multiplayer && players.Count > 2)) Chip("Best", Best.ToString(), Cream);    // three score chips need the room
        if (multiplayer && phase != Phase.Menu)
        {
            for (int i = players.Count - 1; i >= 0; i--) Chip(names[i], (!bonus ? roundCats[i] : phase == Phase.Play ? roundPts[i] : earned[i]).ToString(), SuitCols[i]);
        }
        else Chip("In bed", $"{cats.Count(c => c.State != CatState.Free)}/{CatTotal}", Cream);
        if (mars) Chip("Mars bonus", $"{cats.Count(c => c.State == CatState.Free)} left", C("#f7d9c8"));
        else if (bonus) Chip("Moon bonus", $"{(int)MathF.Ceiling(bonusT)}s", C("#dfe3f7"));
        else
        {
            if (phase != Phase.Menu)
            {
                // moon shards and mars rocks collected so far, side by side in one chip
                string sv = $"{shards}/{ShardGoal}", rv = $"{rocks}/{RockGoal}";
                float svW = TextSize(sv, size).X, rvW = TextSize(rv, size).X, cy = (HUD - 3) / 2;
                bool ready = shards >= ShardGoal || rocks >= RockGoal;
                float cx = Chip("", "", ready ? C("#ffe9a3") : Cream, 30 + svW + 14 + 30 + rvW) + pad;
                MoonRock(cx + 12, cy, 0.95f, 1);
                Text(sv, cx + 30, cy, size, RoseDeep, center: false);
                cx += 30 + svW + 14;
                MoonRock(cx + 12, cy, 0.95f, 1, true);
                Text(rv, cx + 30, cy, size, RoseDeep, center: false);
            }
            Chip("Level", $"{level}/{MaxLevel}", Cream);
        }
        if (!multiplayer && phase != Phase.Menu) Chip("Score", (score[0] + roundPts[0]).ToString(), Cream);
    }

    // ---------- startup ----------
    static void LoadGameFont()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "assets", "MochiyPopOne-Regular.ttf"),
            "/usr/share/fonts/liberation/LiberationSans-Bold.ttf",
            "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"
        };
        int[] codepoints = Enumerable.Range(32, 95).Concat("おやすみねこ".Select(ch => (int)ch)).ToArray();
        font = GetFontDefault();
        foreach (var path in candidates)
        {
            if (!File.Exists(path)) continue;
            var f = LoadFontEx(path, 72, codepoints, codepoints.Length);
            if (f.Texture.Id == 0) continue;
            GenTextureMipmaps(ref f.Texture);
            SetTextureFilter(f.Texture, TextureFilter.Trilinear);
            font = f;
            hasKana = GetGlyphIndex(f, 'お') != GetGlyphIndex(f, '?');
            return;
        }
    }

    // Renders the launcher icon to a PNG and exits (used once at install time).
    static void ExportIcon(string path)
    {
        SetConfigFlags(ConfigFlags.HiddenWindow | ConfigFlags.Msaa4xHint);
        InitWindow(256, 256, "Catnap Roundup icon");
        Rlgl.DisableBackfaceCulling();
        var rt = LoadRenderTexture(256, 256);
        BeginTextureMode(rt);
        ClearBackground(new Color(0, 0, 0, 0));
        Ell(128, 128, 124, 124, LineCol);
        Ell(128, 128, 118, 118, C("#dcab7c"));
        Ell(128, 132, 98, 96, LineCol);
        Ell(128, 132, 93, 91, C("#fdf5e8"));
        DrawSleepingCat(new Cat { Coat = Coats[0], Flip = -1 }, 122, 136, 4.3f);
        EndTextureMode();
        var img = LoadImageFromTexture(rt.Texture);
        ImageFlipVertical(ref img);
        ExportImage(img, path);
        UnloadImage(img);
        UnloadRenderTexture(rt);
        CloseWindow();
    }

    // ---------- controller ----------
    // The controller database bundled with the graphics library is old. Any pad driven by the
    // kernel's xpad driver (Xbox-layout pads, 8BitDo included) gets the standard Xbox layout here.
    static void RegisterXpadMappings()
    {
        try
        {
            foreach (var js in Directory.GetDirectories("/sys/class/input", "js*"))
            {
                string dev = Path.Combine(js, "device");
                string driver = Path.Combine(dev, "device", "uevent");
                if (!File.Exists(driver) || !File.ReadAllText(driver).Contains("DRIVER=xpad")) continue;
                string Id(string f) => File.ReadAllText(Path.Combine(dev, "id", f)).Trim();
                string Le(string h) => h.Substring(2, 2) + h.Substring(0, 2);
                string guid = $"{Le(Id("bustype"))}0000{Le(Id("vendor"))}0000{Le(Id("product"))}0000{Le(Id("version"))}0000";
                string name = File.ReadAllText(Path.Combine(dev, "name")).Trim().Replace(",", " ");
                SetGamepadMappings($"{guid},{name},a:b0,b:b1,x:b2,y:b3,back:b6,start:b7,guide:b8,leftshoulder:b4,rightshoulder:b5,leftstick:b9,rightstick:b10,leftx:a0,lefty:a1,rightx:a3,righty:a4,lefttrigger:a2,righttrigger:a5,dpup:h0.1,dpright:h0.2,dpdown:h0.4,dpleft:h0.8,platform:Linux,");
            }
        }
        catch { /* no sysfs or unreadable: the built-in database still applies */ }
    }

    // Motion sensors (e.g. Apple's applesmc) show up as joysticks; they are not controllers.
    static bool IsRealPad(int i)
    {
        if (!IsGamepadAvailable(i)) return false;
        string name = GetGamepadName_(i) ?? "";
        return !name.Contains("applesmc", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("accelerometer", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("motion", StringComparison.OrdinalIgnoreCase);
    }

    // Left stick or d-pad to move; X catches (A works too, so menus feel natural).
    // Fills `pads` with one entry per controller and returns them combined (menus, single player).
    static (Vector2 move, bool x) ReadPads()
    {
        int mask = 0;
        for (int i = 0; i < 4; i++) if (IsGamepadAvailable(i)) mask |= 1 << i;
        if (mask != padMask) { padMask = mask; RegisterXpadMappings(); }      // something was plugged in or removed

        pads.Clear();
        Vector2 move = Vector2.Zero; bool x = false;
        for (int i = 0; i < 4; i++)
        {
            if (!IsRealPad(i)) continue;
            Vector2 s = V(GetGamepadAxisMovement(i, GamepadAxis.LeftX), GetGamepadAxisMovement(i, GamepadAxis.LeftY));
            if (IsGamepadButtonDown(i, GamepadButton.LeftFaceLeft)) s.X -= 1;
            if (IsGamepadButtonDown(i, GamepadButton.LeftFaceRight)) s.X += 1;
            if (IsGamepadButtonDown(i, GamepadButton.LeftFaceUp)) s.Y -= 1;
            if (IsGamepadButtonDown(i, GamepadButton.LeftFaceDown)) s.Y += 1;
            float len = s.Length();
            s = len < 0.25f ? Vector2.Zero : len > 1 ? s / len : s;
            bool px = IsGamepadButtonPressed(i, GamepadButton.RightFaceLeft) || IsGamepadButtonPressed(i, GamepadButton.RightFaceDown);
            pads.Add((s, px));
            if (s.Length() > move.Length()) move = s;
            x |= px;
        }
        return (move, x);
    }

    // Prints what the game sees for each controller slot, then exits.
    static void ProbePads()
    {
        SetConfigFlags(ConfigFlags.HiddenWindow);
        InitWindow(200, 200, "Catnap Roundup pads");
        RegisterXpadMappings();
        for (int f = 0; f < 20; f++) { BeginDrawing(); EndDrawing(); }
        for (int i = 0; i < 4; i++)
        {
            if (!IsGamepadAvailable(i)) { Console.WriteLine($"slot {i}: empty"); continue; }
            Console.WriteLine($"slot {i}: \"{GetGamepadName_(i)}\" real={IsRealPad(i)} " +
                $"leftTrigger={GetGamepadAxisMovement(i, GamepadAxis.LeftTrigger):0.00} " +
                $"stick=({GetGamepadAxisMovement(i, GamepadAxis.LeftX):0.00},{GetGamepadAxisMovement(i, GamepadAxis.LeftY):0.00})");
        }
        CloseWindow();
    }

    static void Main(string[] args)
    {
        int iconArg = Array.IndexOf(args, "--icon");
        if (iconArg >= 0 && iconArg + 1 < args.Length) { ExportIcon(args[iconArg + 1]); return; }
        if (args.Contains("--pads")) { ProbePads(); return; }

        int shotArg = Array.IndexOf(args, "--shot");
        bool shot = shotArg >= 0 && shotArg + 1 < args.Length;
        SetConfigFlags(ConfigFlags.Msaa4xHint | ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint | (shot ? ConfigFlags.HiddenWindow : 0));
        InitWindow((int)W, (int)VH, "Catnap Roundup");
        SetWindowMinSize(480, 332);
        SetTargetFPS(144);
        Rlgl.DisableBackfaceCulling();          // characters are mirrored with a negative scale
        LoadGameFont();

        InitAudioDevice();
        audioReady = IsAudioDeviceReady();
        if (audioReady)
        {
            sMew = Tone((720, 1150, 0.11f, 0, false), (1150, 820, 0.16f, 0.1f, false));
            sWin = Tone((523, 523, 0.18f, 0, true), (659, 659, 0.18f, 0.11f, true), (784, 784, 0.18f, 0.22f, true), (1047, 1047, 0.24f, 0.33f, true));
            sShard = Tone((1320, 1320, 0.12f, 0, false), (1760, 1760, 0.22f, 0.08f, false), (2640, 2640, 0.18f, 0.16f, false));
            sLose = Tone((520, 300, 0.3f, 0, true), (300, 180, 0.4f, 0.25f, true));
        }

        try
        {
            if (File.Exists(BestPath))
            {
                var parts = File.ReadAllText(BestPath).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < parts.Length && i < 2; i++) int.TryParse(parts[i], out bests[i]);
                if (parts.Length > 2) int.TryParse(parts[2], out bestScore);
            }
        }
        catch { }

        try
        {
            if (File.Exists(NamesPath))
            {
                var saved = File.ReadAllLines(NamesPath);
                for (int i = 0; i < saved.Length && i < 3; i++)
                {
                    string clean = new string(saved[i].Where(ch => ch >= 32 && ch <= 126).ToArray()).Trim();
                    if (clean.Length > 0) names[i] = clean.Length > MaxName ? clean[..MaxName] : clean;
                }
            }
        }
        catch { }

        // --level N starts from a later level; --single / --multi skip the menu (handy for testing)
        int levelArg = Array.IndexOf(args, "--level");
        if (levelArg >= 0 && levelArg + 1 < args.Length && int.TryParse(args[levelArg + 1], out int lv)) startLevel = Math.Max(1, lv);

        ShowMenu();
        if (args.Contains("--three")) StartGame(3);          // testing without a second pad
        else if (args.Contains("--multi")) StartGame(2);
        else if (args.Contains("--single")) StartGame(1);

        // more testing switches: --shards N presets the shard count, --bonus jumps to the moon round,
        // --win beds every cat, --shot FILE renders a few seconds of play to a PNG and exits
        int shardArg = Array.IndexOf(args, "--shards");
        if (shardArg >= 0 && shardArg + 1 < args.Length && int.TryParse(args[shardArg + 1], out int sn)) shards = Math.Clamp(sn, 0, ShardGoal);
        // --rocks N presets the mars rock count, --mars jumps to the Mars round, --gold makes the first cat golden
        int rockArg = Array.IndexOf(args, "--rocks");
        if (rockArg >= 0 && rockArg + 1 < args.Length && int.TryParse(args[rockArg + 1], out int rn)) rocks = Math.Clamp(rn, 0, RockGoal);
        if (args.Contains("--gold") && phase == Phase.Play) { forceGold = true; SetupLevel(level); }
        if (args.Contains("--bonus") && phase == Phase.Play) StartBonus(false);
        if (args.Contains("--mars") && phase == Phase.Play) StartBonus(true);
        if (args.Contains("--win")) foreach (var c in cats.ToList()) CatchCat(c, players[0]);
        if (shot)
        {
            for (int i = 0; i < 270; i++) Update(1 / 60f);
            var rt = LoadRenderTexture((int)W, (int)VH);
            BeginTextureMode(rt);
            ClearBackground(Dusk);
            DrawHud();
            Rlgl.PushMatrix();
            Rlgl.Translatef(0, HUD, 0);
            DrawScene();
            DrawOverlay(V(-1, -1));
            Rlgl.PopMatrix();
            EndTextureMode();
            var img = LoadImageFromTexture(rt.Texture);
            ImageFlipVertical(ref img);
            ExportImage(img, args[shotArg + 1]);
            UnloadImage(img);
            CloseWindow();
            return;
        }

        while (!WindowShouldClose())
        {
            float dt = MathF.Min(0.05f, GetFrameTime());
            int sw = GetScreenWidth(), sh = GetScreenHeight();
            float scale = MathF.Min(sw / W, sh / VH);
            var cam = new Camera2D
            {
                Offset = V((sw - W * scale) / 2, (sh - VH * scale) / 2),
                Target = Vector2.Zero, Rotation = 0, Zoom = scale
            };

            // ----- input -----
            Vector2 mv = GetScreenToWorld2D(GetMousePosition(), cam);     // virtual window coords
            Vector2 mr = V(mv.X, mv.Y - HUD);                             // room coords
            bool pressed = IsMouseButtonPressed(MouseButton.Left);
            bool hand = false;
            var pad = ReadPads();
            if (phase == Phase.Menu) RefreshMenu();
            foreach (var p in players) { p.InX = 0; p.InY = 0; }
            if (!IsMouseButtonDown(MouseButton.Left)) players[0].Dragging = false;

            if (Hit(soundRect, mv))
            {
                hand = true;
                if (pressed) { soundOn = !soundOn; pressed = false; }
            }
            if (overlayVisible)
            {
                Action? chosen = null;
                bool typing = false;
                if (phase == Phase.Menu)
                {
                    bool onField = false;
                    for (int i = 0; i < 3; i++)
                    {
                        if (!Hit(nameRects[i], mv)) continue;
                        onField = true; hand = true;
                        if (pressed) { nameFocus = i; pressed = false; }
                    }
                    if (pressed && !onField) nameFocus = -1;
                    if (nameFocus >= 0)
                    {
                        typing = true;
                        int f = nameFocus, ch;
                        while ((ch = GetCharPressed()) > 0)
                        {
                            if (ch < 32 || ch > 126 || names[f].Length >= MaxName) continue;
                            if (ch == ' ' && names[f].Length == 0) continue;
                            names[f] += (char)ch;
                        }
                        if ((IsKeyPressed(KeyboardKey.Backspace) || IsKeyPressedRepeat(KeyboardKey.Backspace)) && names[f].Length > 0)
                            names[f] = names[f][..^1];
                        if (IsKeyPressed(KeyboardKey.Tab)) nameFocus = (f + 1) % NameFields;
                        if (IsKeyPressed(KeyboardKey.Enter)) nameFocus = -1;
                    }
                }
                for (int i = 0; i < ovRects.Count && i < ovButtons.Count; i++)
                {
                    if (!ovButtons[i].enabled || !Hit(ovRects[i], mv)) continue;
                    hand = true;
                    if (pressed) chosen = ovButtons[i].act;
                }
                // controller / keyboard: left and right pick a button, X confirms
                int nav = pad.move.X > 0.5f || (!typing && IsKeyPressed(KeyboardKey.Right)) ? 1
                        : pad.move.X < -0.5f || (!typing && IsKeyPressed(KeyboardKey.Left)) ? -1 : 0;
                if (nav != 0 && lastNav == 0)
                {
                    int next = Math.Clamp(ovSelected + nav, 0, ovButtons.Count - 1);
                    if (ovButtons[next].enabled) ovSelected = next;
                }
                lastNav = MathF.Abs(pad.move.X) > 0.5f ? nav : 0;
                if ((pad.x || (!typing && (IsKeyPressed(KeyboardKey.Enter) || IsKeyPressed(KeyboardKey.Space))))
                    && ovSelected < ovButtons.Count && ovButtons[ovSelected].enabled) chosen ??= ovButtons[ovSelected].act;
                chosen?.Invoke();
            }
            else if (phase == Phase.Play)
            {
                // mouse drives player 1
                var p0 = players[0];
                var c = CatAt(mr, 36);
                bool canCatch = c != null && Dist(p0.X, p0.Y, c.X, c.Y) <= Reach + 6;
                if (canCatch) hand = true;
                if (pressed && mv.Y >= HUD)
                {
                    if (canCatch) CatchCat(c!, p0);
                    else { p0.Target = mr; p0.Dragging = true; }
                }
                else if (p0.Dragging) p0.Target = mr;

                if (!multiplayer)
                {
                    // single player: any controller also drives the one character
                    p0.InX = pad.move.X; p0.InY = pad.move.Y;
                    if (pad.x) TryCatchNearest(p0);
                }
                else
                {
                    // first controller is player 2, second controller is player 3
                    for (int k = 0; k < pads.Count && k + 1 < players.Count; k++)
                    {
                        var pp = players[k + 1];
                        pp.InX = pads[k].move.X; pp.InY = pads[k].move.Y;
                        if (pads[k].x) TryCatchNearest(pp);
                    }
                }
            }
            SetMouseCursor(hand ? MouseCursor.PointingHand : MouseCursor.Default);

            Update(dt);

            // ----- draw -----
            BeginDrawing();
            ClearBackground(Dusk);
            BeginMode2D(cam);
            DrawHud();
            BeginScissorMode((int)cam.Offset.X, (int)(cam.Offset.Y + HUD * scale), (int)MathF.Ceiling(W * scale), (int)MathF.Ceiling(H * scale));
            Rlgl.PushMatrix();
            Rlgl.Translatef(0, HUD, 0);
            DrawScene();
            DrawOverlay(mv);
            Rlgl.PopMatrix();
            EndScissorMode();
            EndMode2D();
            EndDrawing();
        }

        if (audioReady) CloseAudioDevice();
        CloseWindow();
    }
}
