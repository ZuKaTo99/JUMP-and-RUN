using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    sealed class Platform
    {
        internal RectangleF Rect;
        internal float TravelX, TravelY;
        internal bool Falling;
    }
    static List<Platform> MainRoute(Form1 game)
    {
        var result = List(game, "_platforms").Cast<RectangleF>().Skip(1).Select(r => new Platform {Rect = r}).ToList();
        foreach (object p in List(game, "_fallingPlatforms")) result.Add(new Platform {Rect = (RectangleF)Get(p, "OriginalRect"), Falling = true});
        foreach (object p in List(game, "_movingPlatforms")) result.Add(new Platform {Rect = (RectangleF)Get(p, "OriginalRect"), TravelX = ((float)Get(p, "MaxX") - (float)Get(p, "MinX")) / 2, TravelY = ((float)Get(p, "MaxY") - (float)Get(p, "MinY")) / 2});
        return result.OrderBy(p => p.Rect.Left).ToList();
    }
    // Unabhängige Integration der Sprungbahn; Aufstieg und schnellerer Fall wie im Spiel.
    static float TraversalSpeed(float x, float runStart)
    {
        return Math.Min(520f, 300f + 18f * Math.Max(0, Math.Min(50, (int)((x - runStart) / 50 / 300))));
    }
    static IEnumerable<Platform> MotionExtremes(Platform platform)
    {
        RectangleF low = platform.Rect; low.Offset(-platform.TravelX, -platform.TravelY);
        yield return new Platform {Rect = low, Falling = platform.Falling};
        if (platform.TravelX != 0 || platform.TravelY != 0)
        {
            RectangleF high = platform.Rect; high.Offset(platform.TravelX, platform.TravelY);
            yield return new Platform {Rect = high, Falling = platform.Falling};
        }
    }
    static bool CanLand(Form1 game, Platform from, Platform to, float wind, bool allowDouble = false)
    {
        foreach (Platform departure in MotionExtremes(from))
        foreach (Platform destination in MotionExtremes(to))
            if (!CanLandPositions(game, departure, destination, wind, allowDouble)) return false;
        return true;
    }
    static bool CanLandPositions(Form1 game, Platform from, Platform to, float wind, bool allowDouble = false)
    {
        float width = (float)Get(game, "playerW");
        float runStart = (float)Get(game, "runStartX");
        float speed = (float)Call(game, "SpeedAtMeters", (from.Rect.Left - width - runStart) / 50) + wind;
        float dt = 1f / 180f, y = 0, vy = -560;
        float targetY = to.Rect.Top - to.TravelY - (from.Rect.Top + from.TravelY);
        float earliest = from.Rect.Left - from.TravelX - width + 2;
        float latest = from.Rect.Right - from.TravelX - width - 8;
        if (from.Falling) latest = Math.Min(latest, earliest + speed * (0.24f - 3 * dt));
        foreach (int doubleAt in allowDouble ? new[] {-1, 42, 54, 62} : new[] {-1})
        foreach (int releaseAt in new[] {int.MaxValue, 12, 24, 36})
        {
        y = 0; vy = -560;
        float earliestTravel = 0, latestTravel = 0;
        for (int step = 1; step <= 300; step++)
        {
            earliestTravel += (TraversalSpeed(earliest + earliestTravel, runStart) + wind) * dt;
            latestTravel += (TraversalSpeed(latest + latestTravel, runStart) + wind) * dt;
            if (step == doubleAt) vy = -520f;
            float previous = y;
            float gravity = vy > 0 ? 1600 * 1.12f : vy < 0 && step - Math.Max(0, doubleAt) >= releaseAt ? 1600 * 2.15f : 1600;
            vy += gravity * dt;
            y += vy * dt;
            if (vy > 0 && previous <= targetY && y >= targetY)
            {
                float leftAtLanding = to.Rect.Left + to.TravelX - width + 5;
                float rightAtLanding = to.Rect.Right + to.TravelX - 5;
                if (latest + latestTravel >= leftAtLanding && earliest + earliestTravel <= rightAtLanding) return true;
                break;
            }
        }
        }
        return false;
    }
    static void CheckScene(Form1 game, int seed)
    {
        var platforms = MainRoute(game);
        foreach (object coin in List(game, "_coins"))
        {
            RectangleF rect = (RectangleF)Get(coin, "Rect");
            Expect(!(bool)Call(game, "IntersectsPlatform", rect), "Coin inside platform, seed " + seed);
        }
        foreach (object bounds in (IEnumerable)Call(game, "ObstacleBounds"))
            Expect(!(bool)Call(game, "IntersectsPlatform", bounds), "Hazard motion intersects platform, seed " + seed + " " + bounds);
        foreach (object laser in List(game, "_lasers"))
            Expect((float)Get(laser, "OffTime") >= 0.2f, "Laser has no useful inactive window");
        foreach (object brown in List(game, "_fallingPlatforms"))
            Expect((float)Get(brown, "Delay") >= 0.24f && (float)Get(brown, "Delay") <= 0.32f, "Brown platform delay regressed");
    }
    static void TestGenerator()
    {
        int links = 0, brownCount = 0, movingCount = 0;
        for (int seed = 0; seed < 48; seed++)
        using (var game = Seeded(seed))
        {
            game.ClientSize = new Size(900, 500); Call(game, "CreateLevel");
            Set(game, "_difficultyTier", seed % 4 == 0 ? 40 : seed % 4 * 3);
            Set(game, "_activeEvent", EnumValue("RunEventKind", seed % 3 == 0 ? "LaserPhase" : seed % 3 == 1 ? "StomperPhase" : "None"));
            float checkedRight = float.MinValue; Platform last = null;
            var verifiedUpper = new HashSet<RectangleF>();
            for (int section = 0; section < 70; section++)
            {
                Call(game, "SpawnNextSection", 460f);
                foreach (Platform platform in MainRoute(game).Where(p => p.Rect.Left > checkedRight))
                {
                    if (last != null)
                    {
                        string context = "seed=" + seed + " section=" + section + " from=" + last.Rect + " to=" + platform.Rect;
                        Expect(platform.Rect.Left - platform.TravelX >= last.Rect.Right + last.TravelX - 0.02f, "Main platform motion ranges overlap: " + context);
                        foreach (float wind in new[] {-135f, 0f, 135f})
                            Expect(CanLand(game, last, platform, wind), "Unreachable main route with wind " + wind + ": " + context);
                        links++;
                    }
                    if (platform.Falling) brownCount++;
                    if (platform.TravelX > 0 || platform.TravelY > 0) movingCount++;
                    last = platform; checkedRight = platform.Rect.Left;
                }
                var sources = MainRoute(game);
                foreach (RectangleF upper in List(game, "_topPlatforms"))
                {
                    var target = new Platform {Rect = upper};
                    if (!verifiedUpper.Contains(upper))
                    {
                        Expect(sources.Any(source => source.Rect.Left <= upper.Left && CanLand(game, source, target, -135, true)), "Unreachable upper-route entry, seed " + seed + " " + upper);
                        verifiedUpper.Add(upper);
                    }
                    sources.Add(target);
                }
                CheckScene(game, seed);
                Set(game, "cameraX", last.Rect.Left - 240); Call(game, "CleanupWorldBehindCamera");
            }
        }
        Expect(brownCount > 100 && movingCount > 100, "Generator test did not cover dynamic platforms");
        Console.WriteLine("PASS: " + links + " main-route links across 48 seeds, three winds, " + brownCount + " brown and " + movingCount + " moving platforms");
    }
    static string Geometry(Form1 game)
    {
        return string.Join(";", WorldLists.Select(name => name + ":" + string.Join("|", List(game, name).Cast<object>().Select(p => p is RectangleF ? p.ToString() : Get(p, "Rect").ToString()))));
    }
    static void TestRandomIsolation()
    {
        using (var a = Seeded(8723))
        using (var b = Seeded(8723))
        {
            Call(a, "CreateLevel"); Call(b, "CreateLevel");
            Expect(Geometry(a) == Geometry(b), "Same seed produces different initial geometry");
            for (int i = 0; i < 30; i++)
            {
                Call(b, "InitBackground"); Call(b, "SpawnBurst", 100f, 100f, 24, 50f, 180f, Color.Cyan);
                Call(b, "UpdateFireballs", 0.2f); Call(b, "SpawnTrail", 1f / 180f);
                Call(a, "SpawnNextSection", 460f); Call(b, "SpawnNextSection", 460f);
                Expect(Geometry(a) == Geometry(b), "Visual effects changed the next platform section");
            }
        }
        Console.WriteLine("PASS: background changes, particles and fireballs do not change seeded gameplay geometry");
    }
    [DllImport("user32.dll")] static extern int GetGuiResources(IntPtr process, int flags);
    static void TestLongRun(string output)
    {
        var report = new List<string> {"sample,meters,objects,managed_bytes,gdi_handles,update_ms"};
        int peakObjects = 0; long initialBytes = 0, finalBytes = 0; int initialGdi = 0;
        var stepTimes = new List<double>();
        using (var game = Seeded(4567))
        {
            AppSettings.AutoRun = false; Call(game, "CreateLevel"); Call(game, "ApplyCosmeticsFromSettings");
            Set(game, "_nextEventAtMeters", float.MaxValue);
            var process = Process.GetCurrentProcess();
            for (int sample = 0; sample < 300; sample++)
            {
                Call(game, "SpawnNextSection", game.ClientSize.Height - 40f);
                RectangleF end = (RectangleF)Get(game, "_lastPlatform");
                Set(game, "playerX", end.Left + 70); Set(game, "playerY", end.Top - (float)Get(game, "playerH"));
                Set(game, "velX", 0f); Set(game, "velY", 0f); Set(game, "onGround", true); Set(game, "_standingMovingPlatform", null);
                Set(game, "invulnTimer", 1000f);
                var watch = Stopwatch.StartNew();
                for (int step = 0; step < 1000; step++) Call(game, "UpdateGame", 1f / 180f);
                watch.Stop(); double perStep = watch.Elapsed.TotalMilliseconds / 1000; stepTimes.Add(perStep);
                int objects = WorldLists.Sum(name => List(game, name).Count) + List(game, "_particles").Count + List(game, "_fireballs").Count + List(game, "_trail").Count;
                peakObjects = Math.Max(peakObjects, objects);
                Expect(objects < 1000, "Long run object lists grow without bounds: " + objects);
                Expect(List(game, "_particles").Count <= 520 && List(game, "_fireballs").Count <= 55, "Effect caps exceeded");
                if (sample % 25 == 0 || sample == 299)
                {
                    using (var bitmap = new Bitmap(900, 500))
                    using (Graphics g = Graphics.FromImage(bitmap)) Call(game, "Form1_Paint", game, new PaintEventArgs(g, new Rectangle(0, 0, 900, 500)));
                    GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                    finalBytes = GC.GetTotalMemory(true); int gdi = GetGuiResources(process.Handle, 0);
                    if (sample == 25) { initialBytes = finalBytes; initialGdi = gdi; }
                    report.Add(sample + "," + ((float)Call(game, "CurrentRunMeters")).ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + objects + "," + finalBytes + "," + gdi + "," + perStep.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            Expect(finalBytes - initialBytes < 16 * 1024 * 1024, "Managed memory grew by more than 16 MB after warmup");
            Expect(GetGuiResources(process.Handle, 0) - initialGdi < 32, "GDI handles keep accumulating");
        }
        File.WriteAllLines(Path.Combine(output, "long-run.csv"), report);
        stepTimes.Sort();
        Console.WriteLine("PASS: 300000 physics steps, objects peak " + peakObjects + ", average update " + stepTimes.Average().ToString("0.000") + "ms, p95 " + stepTimes[(int)(stepTimes.Count * 0.95)].ToString("0.000") + "ms; memory/GDI stable");
    }
}
