using System;
using System.Collections;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static Type GameType(string name) { return typeof(Form1).Assembly.GetType("JUMP_and_RUN." + name, true); }
    static void SetStatic(Type type, string name, object value)
    {
        PropertyInfo property = type.GetProperty(name, Flags);
        if (property != null) property.SetValue(null, value, null); else type.GetField(name, Flags).SetValue(null, value);
    }
    static Form1 Seeded(int seed)
    {
        return (Form1)Activator.CreateInstance(typeof(Form1), Flags, null, new object[] {(int?)seed}, null);
    }
    static void PumpUntil(Func<bool> done)
    {
        var watch = Stopwatch.StartNew();
        while (!done() && watch.ElapsedMilliseconds < 5000) { Application.DoEvents(); Thread.Sleep(10); }
        Expect(done(), "Save retry did not complete after releasing file lock");
    }
    static void SaveEventually()
    {
        AppSettings.Save();
        PumpUntil(() => !(bool)Get(typeof(AppSettings), "_dirty") && !(bool)Get(typeof(AppSettings), "_settingsDirty"));
    }
    static void TestSettings()
    {
        Expect(AppSettings.UsePlayer("Save-Test"), "Cannot create isolated profile");
        AppSettings.Volume = 31; SaveEventually();
        string settings = (string)Call(typeof(AppSettings), "SettingsPath");
        using (var locked = new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            AppSettings.Volume = 63;
            Expect(!AppSettings.Save(), "Settings save reported success despite locked file");
            Expect((bool)Get(typeof(AppSettings), "_settingsDirty"), "Failed global settings not queued for retry");
            Expect(!(bool)Get(typeof(AppSettings), "_dirty"), "Global write failure dirtied unrelated profile");
        }
        PumpUntil(() => !(bool)Get(typeof(AppSettings), "_settingsDirty"));
        Expect(File.ReadAllText(settings).Contains("=63"), "Retried settings contain wrong volume");
        string key = (string)Call(typeof(AppSettings), "ActivePlayerKey");
        string profile = (string)Call(typeof(AppSettings), "ProfilePath", key);
        int coins = AppSettings.TotalCoins;
        using (var locked = new FileStream(profile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            AppSettings.AddCoins(17);
            Expect(!AppSettings.Save(), "Locked profile reported successful save");
        }
        PumpUntil(() => !(bool)Get(typeof(AppSettings), "_dirty"));
        Expect(File.ReadAllText(profile).Contains("Coins=" + (coins + 17)), "Retried profile lost pending coins");
        using (var locked = new FileStream(settings, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Expect(AppSettings.UsePlayer("Other-Test"), "Global settings failure blocked valid profile switch");
            Expect(AppSettings.TotalCoins == 0, "New profile inherited previous balance");
        }
        PumpUntil(() => !(bool)Get(typeof(AppSettings), "_settingsDirty"));
        Expect(File.ReadAllText(settings).Contains("Other-Test"), "Profile selection not retried globally");
        Expect(AppSettings.UsePlayer("Save-Test"), "Cannot return to original profile");
        Expect(AppSettings.TotalCoins == coins + 17, "Profile balance changed after settings-only retry");
        Console.WriteLine("PASS: global/profile save failures, automatic retries and profile isolation");
    }
    static void TestProfilesAndScores()
    {
        string[] names = {"Probe-A", "Probe_A", "Probe A", "Änne", "Anne", "漢字", "A.B", "AB", "A/B", "A\\B"};
        for (int i = 0; i < names.Length; i++)
        {
            Expect(AppSettings.UsePlayer(names[i]), "Profile switch failed: " + names[i]);
            AppSettings.AddCoins(100 + i); SaveEventually();
        }
        for (int i = names.Length - 1; i >= 0; i--)
        {
            Expect(AppSettings.UsePlayer(names[i]), "Cannot reload profile");
            Expect(AppSettings.TotalCoins == 100 + i, "Similar player names share a balance");
        }
        Expect(HighscoreStore.Reset(), "Cannot reset isolated highscore file");
        HighscoreStore.AddRun("Probe-A", 200, 30, 2, 1);
        HighscoreStore.AddRun("Probe-A", 200, 30, 2, 1);
        var scores = HighscoreStore.LoadAll(); Expect(scores.Count == 2, "Duplicate scores were merged");
        Expect(HighscoreStore.DeleteEntry(scores[0]), "Cannot delete individual score");
        Expect(HighscoreStore.LoadAll().Count == 1, "Deleting one score removed another score");
        Expect(HighscoreStore.DeleteEntry(scores[0]), "Deleting same loaded entry twice is not idempotent");
        Expect(HighscoreStore.LoadAll().Count == 1, "Repeated deletion removed remaining score");
        AppSettings.PlayerName = "Regression"; AppSettings.UsePlayer("Regression"); AppSettings.AutoRun = false;
        Console.WriteLine("PASS: distinct profile names and individual highscore deletion");
    }
    static void TestMenus(string output)
    {
        using (var settings = new SettingsForm())
        {
            settings.ShowInTaskbar = false; settings.Opacity = 0; settings.Show(); Application.DoEvents();
            foreach (string field in new[] {"_fullscreen", "_maximized", "_autoRun"})
            {
                var box = (CheckBox)Get(settings, field);
                Expect(box.AutoSize && box.Width >= box.PreferredSize.Width, "Clipped checkbox label: " + box.Text);
                Expect(box.Right <= box.Parent.ClientSize.Width, "Checkbox outside settings panel");
            }
            using (var image = new Bitmap(settings.Width, settings.Height))
            {
                settings.DrawToBitmap(image, new Rectangle(Point.Empty, settings.Size));
                image.Save(Path.Combine(output, "settings.png"));
            }
            settings.Close();
        }
        Console.WriteLine("PASS: settings checkbox text and menu rendering");
    }
    static void PushPopup(Form1 game, string kind)
    {
        typeof(Form1).GetMethods(Flags).Single(m => m.Name == "PushCenterPopup" && m.GetParameters().Length == 5)
            .Invoke(game, new object[] {kind.ToUpperInvariant(), "Eine Meldung mit längerem Titel", "Auch eine längere Beschreibung bleibt innerhalb der Meldung und soll lesbar sein.", 0, EnumValue("PopupKind", kind)});
    }
    static void TestPopups(string output)
    {
        using (var game = new Form1())
        {
            foreach (Size size in new[] {new Size(480, 300), new Size(640, 360), new Size(900, 500)})
            foreach (string first in new[] {"Achievement", "Event", "EventComplete", "Mission"})
            foreach (string second in new[] {"Achievement", "Event", "EventComplete", "Mission"})
            {
                game.ClientSize = size; List(game, "_achievementPopupQueue").Clear();
                PushPopup(game, first); PushPopup(game, second);
                foreach (float age in new[] {0.01f, 0.1f, 1f})
                {
                    IList queue = List(game, "_achievementPopupQueue");
                    for (int i = 0; i < queue.Count; i++) { object popup = queue[i]; Set(popup, "Age", age); queue[i] = popup; }
                    RectangleF a = (RectangleF)Call(game, "PopupRect", 0), b = (RectangleF)Call(game, "PopupRect", 1);
                    Expect(b.IsEmpty, "More than one notification covers the viewport");
                    float scale = (float)Get(game, "PopupScale");
                    Expect(a.Left * scale >= 0 && a.Right * scale <= size.Width + 0.01f && a.Top * scale >= 0 && a.Bottom * scale <= size.Height, "Popup cropped in small window");
                    Expect(a.Top * scale >= size.Height - 95f, "Notification covers the lowest regular landing surface");
                    Expect(!a.IntersectsWith((RectangleF)Call(game, "DashWidgetRect")), "Notification overlaps dash status");
                    using (var bitmap = new Bitmap(size.Width, size.Height))
                    using (Graphics g = Graphics.FromImage(bitmap))
                    {
                        g.Clear(Color.FromArgb(8, 8, 20)); g.SmoothingMode = SmoothingMode.HighQuality;
                        var originalSmooth = g.SmoothingMode;
                        Call(game, "DrawAchievementPopups", g);
                        Expect(g.SmoothingMode == originalSmooth && g.Transform.IsIdentity, "Popup changed world drawing state");
                        if (first == "Achievement" && second == "Mission" && age == 1f) bitmap.Save(Path.Combine(output, "popups-" + size.Width + ".png"));
                    }
                }
            }
            List(game, "_achievementPopupQueue").Clear();
            PushPopup(game, "Achievement"); PushPopup(game, "Event"); PushPopup(game, "Mission");
            Call(game, "UpdateAchievementPopups", 3f);
            Expect((float)Get(List(game, "_achievementPopupQueue")[2], "Age") == 0f, "Invisible popup used up its lifetime");
            Call(game, "UpdateAchievementPopups", 0.4f);
            Expect(List(game, "_achievementPopupQueue").Count == 2 && (float)Get(List(game, "_achievementPopupQueue")[0], "Age") == 0f, "Waiting popup expired before being shown");
            Call(game, "UpdateAchievementPopups", 0.1f);
            Near((float)Get(List(game, "_achievementPopupQueue")[0], "Age"), 0.1f, "Visible popup timer did not start");
            Set(game, "_runResultOpen", true); Call(game, "UpdateAchievementPopups", 1f);
            Near((float)Get(List(game, "_achievementPopupQueue")[0], "Age"), 0.1f, "Run summary consumed a hidden notification");
        }
        Console.WriteLine("PASS: all popup combinations, animation positions, queued lifetime and narrow windows");
    }
    static void Press(Form1 game, Keys key) { Call(game, "Form1_KeyDown", game, new KeyEventArgs(key)); }
    static void Release(Form1 game, Keys key) { Call(game, "Form1_KeyUp", game, new KeyEventArgs(key)); }
    static void TestAbilities()
    {
        using (var game = new Form1())
        {
            AppSettings.AutoRun = false; Call(game, "CreateLevel");
            Press(game, Keys.D); Press(game, Keys.Right); Release(game, Keys.D);
            Expect((bool)Get(game, "rightHeld"), "Releasing D also released Right");
            Call(game, "PauseGameLoop");
            Expect(!(bool)Get(game, "rightHeld"), "Pause left a movement key held");
            Press(game, Keys.Space); Call(game, "UpdateGame", 1f / 180f);
            Expect((float)Get(game, "velY") < 0 && (int)Get(game, "airJumpsLeft") == 1, "Ground jump failed");
            Press(game, Keys.Space); Call(game, "UpdateGame", 1f / 180f);
            Expect((int)Get(game, "airJumpsLeft") == 1, "Key repeat consumed double jump");
            Release(game, Keys.Space); Press(game, Keys.Space); Call(game, "UpdateGame", 1f / 180f);
            Expect((int)Get(game, "airJumpsLeft") == 0 && (float)Get(game, "velY") < -450, "Double jump failed");
            Release(game, Keys.Space); Press(game, Keys.Space); float before = (float)Get(game, "velY"); Call(game, "UpdateGame", 1f / 180f);
            Expect((float)Get(game, "velY") > before, "Third jump granted in air");
            Release(game, Keys.Space); Set(game, "jumpBufferTimer", 0f);
            Press(game, Keys.LShiftKey);
            Expect((int)Get(game, "_airDashesLeft") == 0 && (int)Get(game, "_dashCount") == 1, "Air dash failed");
            Release(game, Keys.LShiftKey); Set(game, "_dashCooldown", 0f); Set(game, "_dashTimer", 0f);
            Press(game, Keys.RShiftKey);
            Expect((int)Get(game, "_dashCount") == 1, "Second air dash granted before landing");
            Call(game, "PauseGameLoop");
            Set(game, "_gameStarted", true); Set(game, "_gameHasFocus", false);
            float x = (float)Get(game, "playerX"); Call(game, "Timer_Tick", game, EventArgs.Empty);
            Near((float)Get(game, "playerX"), x, "Game advanced while unfocused"); Set(game, "_gameStarted", false);
            Call(game, "CreateLevel"); Set(game, "invulnTimer", 0f); Set(game, "_shieldActive", true);
            RectangleF actor = (RectangleF)Call(game, "PlayerRect");
            object hazard = Entity(game, "_hazards", "Hazard", new RectangleF(actor.X + 8, actor.Y + 8, 24, 24));
            Set(hazard, "Kind", EnumValue("HazardKind", "Spikes"));
            Call(game, "UpdateGame", 1f / 180f);
            Expect(!(bool)Get(game, "_shieldActive") && (int)Get(game, "_shieldSaves") == 1 && (int)Get(game, "deaths") == 0, "Shield did not save exactly one hit");
            Call(game, "UpdateGame", 1f / 180f); Expect((int)Get(game, "_shieldSaves") == 1, "Protection consumed another shield save");
            Call(game, "CreateLevel"); Set(game, "_shieldActive", true); Set(game, "playerX", 1000f);
            Set(game, "playerY", 460f - (float)Get(game, "playerH")); Set(game, "onGround", false);
            Set(game, "_gameStarted", true); Set(game, "_gameHasFocus", false);
            Call(game, "UpdateGame", 1f / 180f);
            Expect((bool)Get(game, "_runResultPending"), "Lava does not request the terminal result");
            Call(game, "CaptureRunSummary");
            Expect((int)Get(Get(game, "_lastSummary"), "Deaths") == 1, "Shield or respawn protection bypassed lava");
        }
        Console.WriteLine("PASS: input aliases, pause/focus, held/second jump, air dash, shield and lava");
    }
    static int Peak(byte[] wave)
    {
        int peak = 0;
        for (int i = 44; i < wave.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(wave, i)));
        return peak;
    }
    static void TestAudio()
    {
        Type audio = GameType("GameAudio"), kind = GameType("GameSound");
        foreach (object sound in Enum.GetValues(kind))
        {
            byte[] silent = (byte[])Call(audio, "CreateWave", sound, 0);
            byte[] half = (byte[])Call(audio, "CreateWave", sound, 50);
            byte[] full = (byte[])Call(audio, "CreateWave", sound, 100);
            Expect(Encoding.ASCII.GetString(full, 0, 4) == "RIFF" && BitConverter.ToInt32(full, 40) == full.Length - 44, "Invalid sound effect WAV");
            Expect(Peak(silent) == 0 && Peak(full) > 0 && Math.Abs(Peak(full) - 2 * Peak(half)) <= 2, "Volume does not control effect amplitude");
        }
        Console.WriteLine("PASS: all sound effects, mute and proportional volume");
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool hazardsOnly = args.Contains("--hazards");
        bool playthroughOnly = args.Contains("--playthrough");
        bool sequenceOnly = args.Contains("--sequence");
        bool checkpointRoutes=args.Contains("--checkpoint-routes");
        bool runwayOnly = args.Contains("--runway");
        bool gameplayOnly = args.Contains("--gameplay");
        bool performanceOnly = args.Contains("--performance");
        bool shopOnly = args.Contains("--shop");
        bool actionsOnly = args.Contains("--performance-actions");
        bool bonusPerformance = args.Contains("--performance-bonus");
        bool eventsOnly = args.Contains("--events");
        bool livePerformance = args.Contains("--live-performance");
        bool liveBonus = args.Contains("--live-bonus");
        bool liveRun=args.Contains("--live-run");
        bool bonusAutosaves = args.Contains("--bonus-autosaves");
        bool autosaveCheck = args.Contains("--autosave-check");
        bool balanceOnly = args.Contains("--balance");
        bool presentationOnly = args.Contains("--presentation");
        bool enduranceOnly = args.Contains("--endurance");
        bool flowOnly=args.Contains("--flow");
        bool resultsOnly=args.Contains("--results");
        bool resultCharacter=args.Contains("--result-character");
        string requestedOutput = args.FirstOrDefault(arg => !arg.StartsWith("--"));
        string output = Path.GetFullPath(requestedOutput ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "TestResults", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8)));
        if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
        { Console.Error.WriteLine("Bitte einen neuen oder leeren Ergebnisordner verwenden."); return 2; }
        Directory.CreateDirectory(output);
        SetStatic(GameType("GameStorage"), "RootOverride", Path.Combine(output, "SaveData"));
        SetStatic(GameType("GameAudio"), "SuppressPlayback", true);
        SetStatic(GameType("GamepadDevice"),"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var watch = Stopwatch.StartNew();
        try
        {
            AppSettings.PlayerName = "Regression"; AppSettings.Load();
            if (livePerformance || liveBonus || liveRun)
            {SetStatic(GameType("GamepadDevice"),"ReadOverride",null);ProbeVisibleFullscreen(output,liveBonus,liveRun);}
            else if (actionsOnly) {TestFrameClockAndAchievementDispatch();BenchmarkActionFrames(output);ProbeSilentNativeAudio(output);}
            else if (bonusPerformance) BenchmarkBonusRoutes(output);
            else if (bonusAutosaves) ProbeBonusAutosaves(output);
            else if (autosaveCheck) {TestDebouncedSaves(output);TestSettings();}
            else if (balanceOnly) {TestGameFeel(output);TestEncounterDesign(output);RecordEncounterBalance(output);}
            else if (eventsOnly) {TestEventPhases(output);using(var game=new Form1())TestHud(game,output);}
            else if (shopOnly) {TestShop(output);TestEnvironmentArt(output);}
            else if(resultCharacter){TestResultCharacter(output);TestResultDetailsFlow(output);}
            else if(resultsOnly){TestRunResultMenus(output);TestRunResultFlow();}
            else if(flowOnly){TestRestoredEffects(output);TestFrameClockHandleChanges();TestKeyboardBindings(output);TestGamepadInput();TestGamepadMenus();TestRunRules(output);TestDashDirection();TestNativeMenuFlow(output);}
            else if (presentationOnly) {TestForegroundArt(output);TestMainMenus(output);TestOverviewMenus(output);TestRunResultMenus(output);TestRunResultFlow();TestNativeMenuFlow(output);}
            else if (performanceOnly) {TestRunnerArt(output);TestFramePacing();BenchmarkRendering(output);BenchmarkStomperRendering(output);}
            else if (playthroughOnly) TestContinuousPlaythrough(output);
            else if (enduranceOnly) TestContinuousPlaythrough(output,2400f);
            else if (sequenceOnly) DiagnoseCheckpointSequence(output);
            else if(checkpointRoutes)CheckGeneratedCheckpointRoutes(output);
            else if (runwayOnly) TestLandingRunway();
            else if (hazardsOnly) { TestHazardShapes(); TestHazardTraversals(output); TestHazardClocks(); TestStomperReadability(output); TestWorldReadability(output); }
            else if (gameplayOnly)
            {
                TestGameFeel(output);TestRestoredEffects(output);TestFrameClockHandleChanges();TestKeyboardBindings(output);TestGamepadInput();TestRunRules(output);TestDashDirection();TestRunResultFlow();TestForegroundArt(output);TestEncounterDesign(output); TestRunScoreRules();
                TestEventPhases(output);
                TestHazardShapes(); TestLandingRunway(); TestWorldReadability(output);
                TestFrameClockAndAchievementDispatch();
                TestDebouncedSaves(output);
                TestRunnerArt(output); TestFramePacing(); TestDifficultySteps(); TestBonusLanes(output);
                TestEnvironmentArt(output);
                TestPopups(output); TestAbilities(); TestLandingSequence(); TestUpperRouteExits(); TestHazardTraversals(output); TestHazardClocks(); TestStomperReadability(output);
                TestGenerator(); TestRandomIsolation(); TestLongRun(output);
                using(var game=new Form1()) {TestViewport(game);TestEffects(game);TestMovingResize(game);TestHud(game,output);}
            }
            else
            {
                TestGameFeel(output);TestRestoredEffects(output);TestFrameClockHandleChanges();TestKeyboardBindings(output);TestGamepadInput();TestGamepadMenus();TestRunRules(output);TestDashDirection();TestNativeMenuFlow(output);TestMainMenus(output);TestOverviewMenus(output);TestRunResultMenus(output);TestRunResultFlow();TestForegroundArt(output);TestEncounterDesign(output); TestRunScoreRules();
                TestEventPhases(output);
                TestHazardShapes(); TestLandingRunway(); TestWorldReadability(output);
                TestFrameClockAndAchievementDispatch();
                TestDebouncedSaves(output);
                TestSettings(); TestProfilesAndScores(); TestAudio(); TestMenus(output); TestPopups(output);
                TestShop(output);
                TestRunnerArt(output); TestFramePacing(); TestDifficultySteps(); TestBonusLanes(output);
                TestEnvironmentArt(output);
                TestAbilities(); TestLandingSequence(); TestUpperRouteExits(); TestHazardTraversals(output); TestHazardClocks(); TestStomperReadability(output); TestGenerator(); TestRandomIsolation(); TestLongRun(output); RunViewport(output);
            }
            string summary = (playthroughOnly || enduranceOnly || sequenceOnly ? "RECORDED: exploratory playthroughs; " : balanceOnly ? "PASS: design invariants; RECORDED: route composition; " : actionsOnly || livePerformance || liveBonus || liveRun || bonusPerformance || bonusAutosaves ? "RECORDED: action/render/audio timings; " : "PASS: ") + checks + " assertions in " + watch.Elapsed.TotalSeconds.ToString("0.00") + "s";
            Console.WriteLine(summary); File.WriteAllText(Path.Combine(output, "result.txt"), summary + Environment.NewLine);
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); File.WriteAllText(Path.Combine(output, "result.txt"), e.ToString()); return 1; }
        finally { WaitRunWrites();Call(GameType("AchievementStore"),"Flush");AppSettings.Save(); PlayerStatsStore.Flush(); Call(GameType("GamepadDevice"),"Dispose");Call(GameType("GameAudio"), "Dispose"); Call(GameType("GameArt"), "Dispose"); }
    }
}
