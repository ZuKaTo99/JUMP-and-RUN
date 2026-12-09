using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static int checks;
    static object Get(object obj, string name)
    {
        Type t = obj as Type ?? obj.GetType();
        FieldInfo field = t.GetField(name, Flags);
        return field != null ? field.GetValue(obj is Type ? null : obj) : t.GetProperty(name, Flags).GetValue(obj, null);
    }
    static void Set(object obj, string name, object value)
    {
        Type t = obj.GetType();
        FieldInfo field = t.GetField(name, Flags);
        if (field != null) field.SetValue(obj, value); else t.GetProperty(name, Flags).SetValue(obj, value, null);
    }
    static object Call(object obj, string name, params object[] args)
    {
        try { return (obj as Type ?? obj.GetType()).GetMethod(name, Flags).Invoke(obj is Type ? null : obj, args); }
        catch (TargetInvocationException e) { throw e.InnerException; }
    }
    static IList List(object obj, string name) { return (IList)Get(obj, name); }
    static object Make(string name) { return Activator.CreateInstance(typeof(Form1).GetNestedType(name, Flags), true); }
    static object EnumValue(string name, string value) { return Enum.Parse(typeof(Form1).GetNestedType(name, Flags), value); }
    static void Expect(bool condition, string message) { checks++; if (!condition) throw new Exception(message); }
    static void Near(float actual, float expected, string message) { Expect(Math.Abs(actual - expected) < 0.02f, message + ": " + actual + " != " + expected); }
    static object Entity(Form1 game, string list, string type, RectangleF rect)
    {
        object entity = Make(type); Set(entity, "Rect", rect); List(game, list).Add(entity); return entity;
    }
    static readonly string[] WorldLists = {"_platforms", "_topPlatforms", "_topBonuses", "_fallingPlatforms", "_movingPlatforms", "_hazards", "_lasers", "_stompers", "_pads", "_coins", "_powerups", "_icePlatforms", "_checkpoints"};
    static void SeedWorld(Form1 game)
    {
        Call(game, "CreateLevel");
        foreach (string list in WorldLists) List(game, list).Clear();
        List(game, "_platforms").Add(new RectangleF(-100000, game.ClientSize.Height - 40, 200000, 40));
        RectangleF main = new RectangleF(900, game.ClientSize.Height - 158, 350, 20);
        List(game, "_platforms").Add(main);
        List(game, "_topPlatforms").Add(new RectangleF(1200, 180, 190, 18));
        List(game, "_icePlatforms").Add(main); Call(game, "RebuildIcePlatformSet");
        object falling = Entity(game, "_fallingPlatforms", "FallingPlatform", new RectangleF(1300, 310, 120, 20));
        Set(falling, "OriginalRect", Get(falling, "Rect")); Set(falling, "Delay", 0.26f);
        object moving = Entity(game, "_movingPlatforms", "MovingPlatform", new RectangleF(1450, 300, 180, 20));
        Set(moving, "OriginalRect", Get(moving, "Rect")); Set(moving, "MinX", 1450f); Set(moving, "MaxX", 1450f); Set(moving, "MinY", 280f); Set(moving, "MaxY", 320f); Set(moving, "Speed", 60f); Set(moving, "Dir", 1);
        object hazard = Entity(game, "_hazards", "Hazard", new RectangleF(1550, 100, 25, 30));
        Set(hazard, "Kind", EnumValue("HazardKind", "DropSpike")); Set(hazard, "TargetY", 300f); Set(hazard, "MinX", 1550f); Set(hazard, "MaxX", 1550f);
        object laser = Entity(game, "_lasers", "LaserBeam", new RectangleF(1700, 290, 40, 40)); Set(laser, "OnTime", 1f); Set(laser, "OffTime", 2f);
        object stomper = Entity(game, "_stompers", "Stomper", new RectangleF(1800, 100, 40, 50));
        Set(stomper, "UpRect", Get(stomper, "Rect")); Set(stomper, "DownRect", new RectangleF(1800, 300, 40, 50));
        Entity(game, "_pads", "BouncePad", new RectangleF(1000, main.Top - 5, 40, 5));
        object power = Entity(game, "_powerups", "PowerUpPickup", new RectangleF(1120, main.Top - 50, 24, 24)); Set(power, "Id", 18);
        object top = Entity(game, "_topBonuses", "TopBonusPickup", new RectangleF(1250, 140, 24, 24)); Set(top, "Id", 19);
        object checkpoint = Entity(game, "_checkpoints", "Checkpoint", new RectangleF(1050, main.Top - 68, 34, 68)); Set(checkpoint, "Id", 1);
        Type coinType = typeof(Form1).GetNestedType("CoinPickup", Flags);
        List(game, "_coins").Add(Activator.CreateInstance(coinType, Flags, null, new object[] {17, new RectangleF(1100, main.Top - 34, 18, 18)}, null));
        Set(game, "spawnX", 1000f); Set(game, "spawnY", main.Top - (float)Get(game, "playerH"));
        Set(game, "playerX", 1000f); Set(game, "playerY", Get(game, "spawnY"));
        Set(game, "_activeCheckpointId", 1); Set(game, "_lastPlatform", new RectangleF(1850, 320, 240, 20));
        Set(game, "_lastCheckpointPlacedAtX", 1050f); Set(game, "_lastPowerupPlacedAtX", 1120f);
        Call(game, "CaptureCheckpointSnapshot");
        List(game, "_particles").Clear(); List(game, "_fireballs").Clear(); List(game, "_trail").Clear();
        foreach (string type in new[] {"Particle", "Fireball", "TrailPoint"})
        {
            object effect = Make(type); Set(effect, "X", 1030f); Set(effect, "Y", 330f); Set(effect, "Life", 0.5f);
            List(game, type == "Particle" ? "_particles" : type == "Fireball" ? "_fireballs" : "_trail").Add(effect);
        }
    }
    static void AddRect(Dictionary<string, PointF> coords, string key, RectangleF rect) { coords.Add(key, rect.Location); }
    static Dictionary<string, PointF> Coordinates(Form1 game)
    {
        var coords = new Dictionary<string, PointF>();
        coords.Add("player", new PointF((float)Get(game, "playerX"), (float)Get(game, "playerY")));
        coords.Add("spawn", new PointF((float)Get(game, "spawnX"), (float)Get(game, "spawnY")));
        AddRect(coords, "frontier", (RectangleF)Get(game, "_lastPlatform"));
        CaptureLists(game, WorldLists, coords, "live.");
        foreach (string name in new[] {"_particles", "_fireballs", "_trail"})
            for (int i = 0; i < List(game, name).Count; i++)
                coords.Add(name + i, new PointF((float)Get(List(game, name)[i], "X"), (float)Get(List(game, name)[i], "Y")));
        object snapshot = Get(game, "_checkpointSnapshot");
        coords.Add("saved.spawn", new PointF((float)Get(snapshot, "SpawnX"), (float)Get(snapshot, "SpawnY")));
        AddRect(coords, "saved.frontier", (RectangleF)Get(snapshot, "LastPlatform"));
        CaptureLists(snapshot, new[] {"Platforms", "TopPlatforms", "TopBonuses", "FallingPlatforms", "MovingPlatforms", "Hazards", "Lasers", "Stompers", "Pads", "Coins", "PowerUps", "IcePlatforms", "Checkpoints"}, coords, "saved.");
        return coords;
    }
    static void CaptureLists(object owner, string[] names, Dictionary<string, PointF> coords, string prefix)
    {
        foreach (string name in names)
        {
            IList items = List(owner, name);
            for (int i = 0; i < items.Count; i++)
            {
                object item = items[i]; string key = prefix + name + i;
                if (item is RectangleF) { AddRect(coords, key, (RectangleF)item); continue; }
                foreach (string field in new[] {"Rect", "OriginalRect", "UpRect", "DownRect"})
                    if (item.GetType().GetField(field, Flags) != null) AddRect(coords, key + "." + field, (RectangleF)Get(item, field));
                if (name.EndsWith("ovingPlatforms"))
                {
                    coords.Add(key + ".min", new PointF((float)Get(item, "MinX"), (float)Get(item, "MinY")));
                    coords.Add(key + ".max", new PointF((float)Get(item, "MaxX"), (float)Get(item, "MaxY")));
                }
                if (name.EndsWith("azards")) coords.Add(key + ".target", new PointF(0, (float)Get(item, "TargetY")));
            }
        }
    }
    static void CheckShift(Dictionary<string, PointF> before, Dictionary<string, PointF> after, float dx, float dy)
    {
        Expect(before.Count == after.Count, "Geometry count changed on viewport shift");
        foreach (var entry in before)
        {
            float expectedDX = entry.Key == "live._platforms0" || entry.Key.EndsWith(".target") ? 0 : dx;
            Near(after[entry.Key].X, entry.Value.X + expectedDX, entry.Key + " X");
            Near(after[entry.Key].Y, entry.Value.Y + dy, entry.Key + " Y");
        }
    }
    static void TestViewport(Form1 game)
    {
        SeedWorld(game);
        var original = Coordinates(game); float oldVelocity = 145f; Set(game, "velY", oldVelocity);
        for (int i = 0; i < 80; i++)
        {
            Size size = i % 2 == 0 ? new Size(1280, 720) : new Size(900, 500);
            game.ClientSize = size; Call(game, "HandleViewportChanged", true);
            CheckShift(original, Coordinates(game), 0, size.Height - 500);
            Near((float)Get(game, "velY"), oldVelocity, "Resize changed jump velocity");
        }
        game.ClientSize = new Size(100, 100); CheckShift(original, Coordinates(game), 0, 0);
        game.ClientSize = new Size(1024, 600); CheckShift(original, Coordinates(game), 0, 100);
        Expect((int)Get(List(game, "_coins")[0], "Id") == 17, "Resize changed coin identity");
        Expect((bool)Call(game, "IsIcePlatform", List(game, "_icePlatforms")[0]), "Resize lost ice collision lookup");
        var snapshotBefore = Coordinates(game).Where(x => x.Key.StartsWith("saved.")).ToDictionary(x => x.Key, x => x.Value);
        Call(game, "RestoreCheckpointSnapshot");
        foreach (var entry in snapshotBefore) Near(Coordinates(game)[entry.Key].Y, entry.Value.Y, "Restore moved saved geometry twice");
        Near((float)Get(game, "spawnY"), (float)Get(Get(game, "_checkpointSnapshot"), "SpawnY"), "Resize restored wrong spawn height");
        Set(game, "playerY", game.ClientSize.Height - 40 - (float)Get(game, "playerH") + 4f);
        game.ClientSize = new Size(900, 500);
        Near((float)Get(game, "playerY") + (float)Get(game, "playerH"), 464f, "Resize rescued a player already below lava");
        Console.WriteLine("PASS: 80 viewport changes, all live/saved geometry, coin identity, ice and lava boundary");
    }
    static void TestEffects(Form1 game)
    {
        SeedWorld(game); var before = Coordinates(game);
        Set(game, "cameraX", 220100f); Call(game, "RebaseIfNeeded");
        CheckShift(before, Coordinates(game), -110000, 0);
        Call(game, "ResetToSpawn"); Expect(List(game, "_trail").Count == 0, "Respawn kept the old trail");
        Set(game, "_trailKind", EnumValue("TrailKind", "Solid")); Set(game, "_trailA", Color.Cyan);
        Call(game, "UpdateTrail", 1f / 180f); Expect(List(game, "_trail").Count == 1, "Respawn connected the old trail to the new position");
        Console.WriteLine("PASS: world rebasing keeps effects aligned; respawn starts a new trail");
    }
    static void TestMovingResize(Form1 game)
    {
        game.ClientSize = new Size(900, 500); SeedWorld(game);
        foreach (string list in new[] {"_hazards", "_lasers", "_stompers", "_pads", "_coins", "_powerups", "_checkpoints", "_topPlatforms", "_topBonuses", "_fallingPlatforms", "_runMissions"}) List(game, list).Clear();
        Set(game, "_nextEventAtMeters", float.MaxValue);
        Set(game, "_lastPlatform", new RectangleF(1000000, 320, 240, 20));
        object platform = List(game, "_movingPlatforms")[0];
        Set(game, "playerX", 1500f); Set(game, "playerY", 300f - (float)Get(game, "playerH"));
        Set(game, "velX", 0f); Set(game, "velY", 0f); Set(game, "onGround", true); Set(game, "_standingMovingPlatform", platform);
        int deaths = (int)Get(game, "deaths");
        for (int i = 0; i < 180; i++)
        {
            if (i % 15 == 0) game.ClientSize = (i / 15) % 2 == 0 ? new Size(1280, 720) : new Size(900, 500);
            string diagnostic = "step=" + i + " player=" + Call(game, "PlayerRect") + " platform=" + Get(platform, "Rect") + " support=" + (Get(game, "_standingMovingPlatform") == platform) + " grounded=" + Get(game, "onGround") + " dx=" + Get(platform, "LastDX") + " dy=" + Get(platform, "LastDY");
            Call(game, "UpdateGame", 1f / 180f);
            if (Math.Abs((float)Get(game, "playerY") + (float)Get(game, "playerH") - ((RectangleF)Get(platform, "Rect")).Top) > 0.02f) Console.WriteLine(diagnostic + " AFTER player=" + Call(game, "PlayerRect") + " platform=" + Get(platform, "Rect") + " deaths=" + Get(game, "deaths"));
            Near((float)Get(game, "playerY") + (float)Get(game, "playerH"), ((RectangleF)Get(platform, "Rect")).Top, "Viewport change detached rider");
            Expect((bool)Get(game, "onGround"), "Rider fell during resize");
            Expect((int)Get(game, "deaths") == deaths, "Rider died during viewport change");
        }
        Console.WriteLine("PASS: 180 physics steps with a moving platform and 12 viewport changes");
        game.ClientSize = new Size(900, 500); SeedWorld(game);
        foreach (string list in new[] {"_hazards", "_lasers", "_stompers", "_pads", "_coins", "_powerups", "_checkpoints", "_topPlatforms", "_topBonuses", "_fallingPlatforms", "_runMissions"}) List(game, list).Clear();
        platform = List(game, "_movingPlatforms")[0];
        Set(platform, "Dir", -1);
        List(game, "_platforms").Add(new RectangleF(1450, 236, 180, 20));
        Set(game, "playerX", 1500f); Set(game, "playerY", 256f); Set(game, "velX", 0f); Set(game, "velY", 0f);
        Set(game, "onGround", true); Set(game, "_standingMovingPlatform", platform); Set(game, "_shieldActive", true);
        Set(game, "_nextEventAtMeters", float.MaxValue); Set(game, "_lastPlatform", new RectangleF(1000000, 320, 240, 20));
        deaths = (int)Get(game, "deaths"); Call(game, "UpdateGame", 1f / 180f);
        Expect((int)Get(game, "deaths") == deaths + 1, "Tolerance suppressed real crushing against a ceiling");
        Console.WriteLine("PASS: real ceiling crush still triggers death");
    }
    static void TestHud(Form1 game, string outputRoot)
    {
        AppSettings.PlayerName = "Langer Spielername";
        Call(game, "CreateLevel"); Set(game, "_shieldActive", true); Set(game, "_magnetTimer", 7.3f); Set(game, "_scoreX2Timer", 5.2f);
        Set(game, "_activeEvent", EnumValue("RunEventKind", "Wind")); Set(game, "_eventTimer", 6.4f); Set(game, "_windVel", -135f);
        foreach (bool autoRunner in new[] {false, true})
        foreach (Size size in new[] {new Size(900, 500), new Size(800, 450), new Size(640, 360), new Size(1280, 720), new Size(1360, 700), new Size(1920, 1080)})
        {
            Set(game, "AutoRunner", autoRunner);
            game.ClientSize = size;
            using (var bitmap = new Bitmap(size.Width, size.Height))
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.FromArgb(8, 8, 20));
                float[] priorTransform = g.Transform.Elements;
                Call(game, "DrawGameplayHud", g);
                Expect(priorTransform.SequenceEqual(g.Transform.Elements), "HUD changed the world transform");
                SizeF viewport = (SizeF)Get(game, "HudViewport"); float scale = (float)Get(game, "HudScale");
                RectangleF badge = (RectangleF)Call(game, "DashKeyBadgeRect", g);
                RectangleF dash = (RectangleF)Call(game, "DashWidgetRect");
                float powerTop = badge.Top - 108 - 14;
                IList lines = List(game, "_hudLines"); Font font = (Font)Get(game, "_hudFont");
                float mainBottom = 8 + lines.Count * font.GetHeight(g) + (lines.Count - 1) * 2 + 20;
                Expect(mainBottom + 6 <= powerTop, "Main HUD overlaps active powerups at " + size);
                Expect(badge.Bottom + 5 <= dash.Top, "SHIFT badge overlaps dash button");
                Expect(dash.Bottom * scale <= size.Height, "Dash outside viewport");
                float maxWidth = (float)Get(game, "MainHudMaxWidth");
                RectangleF banner=(RectangleF)Call(game,"EventBannerRect");
                Near(banner.Left+banner.Width*0.5f,viewport.Width*0.5f,"Event banner is not centered");
                Expect(banner.Top>=0 && banner.Bottom<100,"Event banner is not at the top");
                var bannerGlow=banner;bannerGlow.Inflate(8,8);
                float gapX = (8 + maxWidth + 8) * scale;
                for (int y = (int)(12 * scale); y < (int)(Math.Min(mainBottom, 232) * scale); y++)
                {
                    if(bannerGlow.Contains(gapX/scale,y/scale))continue;
                    Expect(bitmap.GetPixel((int)gapX, y).ToArgb() == Color.FromArgb(8, 8, 20).ToArgb(), "HUD panels paint over their separating gap at " + size);
                }
                foreach (object line in lines)
                {
                    string text = (string)line.GetType().GetField("Item1").GetValue(line);
                    Expect(g.MeasureString(text, font).Width <= maxWidth - 24 + 1, "Normal HUD text truncated: " + text + " at " + size);
                }
                bitmap.Save(System.IO.Path.Combine(outputRoot, (autoRunner ? "hud-hardcore-" : "hud-") + size.Width + "x" + size.Height + ".png"), ImageFormat.Png);
            }
        }
        Console.WriteLine("PASS: HUD renders without overlap at six resolutions, with active event and all powerups");
    }
    static void TestFullscreen(Form1 game)
    {
        AppSettings.PlayerName = "ViewportTest"; AppSettings.StartMaximized = false; AppSettings.Fullscreen = false;
        game.Opacity = 0; game.ShowInTaskbar = false; game.Show(); Application.DoEvents(); Call(game, "PauseGameLoop"); Set(game, "_gameStarted", false);
        foreach (Screen screen in Screen.AllScreens)
        {
            Rectangle area = screen.WorkingArea;
            game.WindowState = FormWindowState.Normal;
            game.Bounds = new Rectangle(area.Left + 20, area.Top + 20, Math.Min(916, area.Width - 40), Math.Min(539, area.Height - 40));
            Rectangle normalBounds = game.Bounds;
            for (int i = 0; i < 4; i++)
            {
                AppSettings.Fullscreen = true; Call(game, "ApplyWindowSettings"); Application.DoEvents();
                Expect(game.ClientSize == screen.Bounds.Size, "Fullscreen did not cover current monitor: " + game.ClientSize + " vs " + screen.Bounds.Size);
                AppSettings.Fullscreen = false; Call(game, "ApplyWindowSettings"); Application.DoEvents();
                Expect(game.WindowState == FormWindowState.Normal && game.Bounds == normalBounds, "Fullscreen round-trip changed normal window bounds");
            }
            game.WindowState = FormWindowState.Maximized; Application.DoEvents();
            Rectangle restore = game.RestoreBounds;
            AppSettings.Fullscreen = true; Call(game, "ApplyWindowSettings"); Application.DoEvents();
            Expect((Rectangle)Get(game, "_windowedBounds") == restore, "Fullscreen saved maximized bounds instead of restore bounds");
            AppSettings.Fullscreen = false; Call(game, "ApplyWindowSettings"); Application.DoEvents();
            Expect(game.WindowState == FormWindowState.Maximized, "Fullscreen lost maximized state");
            game.WindowState = FormWindowState.Normal; Application.DoEvents();
            Expect(game.Bounds == restore, "Fullscreen damaged normal restore bounds: " + game.Bounds + " vs " + restore);
        }
        Rectangle visible = (Rectangle)Call(typeof(Form1), "VisibleWindowBounds", new Rectangle(-100000, -100000, 900, 500));
        Expect(Screen.AllScreens.Any(x => x.WorkingArea.Contains(visible)), "Restored window remains off-screen after monitor removal");
        Console.WriteLine("PASS: normal/maximized fullscreen round-trips on " + Screen.AllScreens.Length + " monitor(s), off-screen restore");
        game.Close();
    }
    static void RunViewport(string outputRoot)
    {
        using (var game = new Form1()) { TestViewport(game); TestEffects(game); TestMovingResize(game); TestHud(game, outputRoot); }
        using (var game = new Form1()) TestFullscreen(game);
    }
}
