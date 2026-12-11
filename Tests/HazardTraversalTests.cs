using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    sealed class TraversalPolicy
    {
        internal int JumpLead = -1, Hold = 200, DoubleAfter = -1, DashLead = -1;
        internal bool FromApproach;
        public override string ToString() { return "jump=" + JumpLead + ";hold=" + Hold + ";double=" + DoubleAfter + ";dash=" + DashLead + ";approach=" + FromApproach; }
    }
    static IEnumerable<TraversalPolicy> TraversalPolicies()
    {
        yield return new TraversalPolicy();
        foreach (int dash in new[] {30, 60, 90, 120}) yield return new TraversalPolicy {DashLead = dash};
        foreach (int lead in new[] {40, 60, 80, 100, 120, 140, 180, 220})
        foreach (int hold in new[] {12, 24, 36, 200}) yield return new TraversalPolicy {JumpLead = lead, Hold = hold};
        foreach (int lead in new[] {60, 90, 120, 160, 200})
        {
            foreach (int dash in new[] {30, 60, 90, 120, 160})
                yield return new TraversalPolicy {JumpLead = lead, DashLead = dash};
            yield return new TraversalPolicy {JumpLead = lead, DoubleAfter = 24};
            yield return new TraversalPolicy {JumpLead = lead, DoubleAfter = 40, DashLead = 60};
        }
    }
    static IEnumerable<TraversalPolicy> ApproachPolicies()
    {
        foreach (int lead in new[] {180, 220, 260, 320})
        foreach (int hold in new[] {12, 24, 200})
        {
            yield return new TraversalPolicy {FromApproach = true, JumpLead = lead, Hold = hold};
            yield return new TraversalPolicy {FromApproach = true, JumpLead = lead, Hold = hold, DashLead = 90};
        }
    }
    static Dictionary<string, List<Dictionary<FieldInfo, object>>> HazardState(Form1 game)
    {
        var result = new Dictionary<string, List<Dictionary<FieldInfo, object>>>();
        foreach (string list in new[] {"_hazards", "_lasers", "_stompers"})
            result.Add(list, List(game, list).Cast<object>().Select(item => item.GetType().GetFields(Flags).Where(f => !f.IsStatic).ToDictionary(f => f, f => f.GetValue(item))).ToList());
        return result;
    }
    static void RestoreHazardState(Form1 game, Dictionary<string, List<Dictionary<FieldInfo, object>>> state)
    {
        foreach (var list in state)
            for (int i = 0; i < list.Value.Count; i++)
                foreach (var field in list.Value[i]) field.Key.SetValue(List(game, list.Key)[i], field.Value);
    }
    static void MakeTraversalScene(Form1 game, string kind, int seed, bool fast)
    {
        Call(game, "CreateLevel");
        foreach (string list in WorldLists) List(game, list).Clear();
        List(game, "_runMissions").Clear();
        Call(game, "RebuildIcePlatformSet");
        object cache = Get(game, "_achievementCache");
        foreach (object value in Enum.GetValues(GameType("AchievementId"))) cache.GetType().GetMethod("Add").Invoke(cache, new[] {value});
        List(game, "_platforms").Add(new RectangleF(-100000, 460, 200000, 40));
        float width = seed % 2 == 0 ? 190 : 260;
        RectangleF platform = new RectangleF(1000, 350, width, 20);
        List(game, "_platforms").Add(new RectangleF(685, 350, 250, 20));
        List(game, "_platforms").Add(platform);
        Set(game, "runStartX", fast ? -250000f : 1000f);
        float safeLanding = (float)Call(game, "MainRouteLandingClearance", platform);
        platform.Width = Math.Max(platform.Width, safeLanding + 148f);
        List(game, "_platforms")[2] = platform;
        List(game, "_platforms").Add(new RectangleF(platform.Right + 65, 350, 420, 20));
        Set(game, "spawnX", 1000f - (float)Get(game, "playerW") + 2);
        Set(game, "spawnY", 350f - (float)Get(game, "playerH"));
        Set(game, "runStartX", fast ? -250000f : 1000f);
        Set(game, "_difficultyTier", seed == 0 ? 0 : 6);
        Set(game, "_activeEvent", EnumValue("RunEventKind", kind == "Laser" ? "LaserPhase" : kind == "Stomper" ? "StomperPhase" : "None"));
        object section = EnumValue("SectionKind", "Hard");
        float diff = seed == 0 ? 0.4f : 1f;
        if (kind == "CeilingSpikes" || kind == "DropSpike") Call(game, "Spawn" + kind, platform, diff, section, true, false);
        else if (kind == "Laser") Call(game, "SpawnLaser", platform, diff, section, false);
        else Call(game, "Spawn" + kind, platform, diff, section);
        Set(game, "_activeCheckpointId", 1); Set(game, "_nextEventAtMeters", float.MaxValue);
        Set(game, "_lastPlatform", new RectangleF(1000000, 350, 300, 20));
        Call(game, "CaptureCheckpointSnapshot");
    }
    static void SetTraversalPhase(Form1 game, string kind, float phase)
    {
        float cycle = 0;
        if (kind == "Laser")
        {
            object laser = List(game, "_lasers")[0]; cycle = (float)Get(laser, "OnTime") + (float)Get(laser, "OffTime");
        }
        else if (kind == "Stomper")
        {
            object s = List(game, "_stompers")[0]; cycle = (float)Get(s, "UpWait") + (float)Get(s, "DropTime") + (float)Get(s, "DownWait") + (float)Get(s, "RiseTime");
        }
        else if (kind == "Saw")
        {
            object saw = List(game, "_hazards")[0]; cycle = 2 * ((float)Get(saw, "MaxX") - (float)Get(saw, "MinX")) / (float)Get(saw, "MoveSpeed");
        }
        for (int i = 0; i < cycle * phase * 180; i++)
        {
            Call(game, "UpdateLasers", 1f / 180f); Call(game, "UpdateStompers", 1f / 180f);
            if (kind == "Saw") Call(game, "UpdateHazards", 1f / 180f);
        }
    }
    static bool Traverse(Form1 game, Dictionary<string, List<Dictionary<FieldInfo, object>>> state, TraversalPolicy policy, float wind, float hazardLeft, float goal, bool auto, out List<PointF> trace)
    {
        Call(game, "RestoreCheckpointSnapshot"); Call(game, "ResetToSpawn"); RestoreHazardState(game, state);
        if (policy.FromApproach) { Set(game, "playerX", 800f); Set(game, "cameraX", 560f); }
        AppSettings.AutoRun = auto;
        Set(game,"AutoRunner",auto); // Explicit isolated fixture mode; normal runs lock this at CreateLevel.
        Set(game, "_windVel", wind); Set(game, "deaths", 0); Set(game, "invulnTimer", 0f);
        Set(game, "farthestX", Get(game, "spawnX"));
        Set(game, "velX", (float)Call(game, "SpeedAtMeters", ((float)Get(game, "playerX") - (float)Get(game, "runStartX")) / 50));
        Press(game, Keys.D); int jumpFrame = -1; bool doubled = false, dashed = false;
        trace = new List<PointF>();
        for (int frame = 0; frame < 1000; frame++)
        {
            float x = (float)Get(game, "playerX");
            trace.Add(new PointF(x + 22, (float)Get(game, "playerY") + 44));
            if (jumpFrame < 0 && policy.JumpLead >= 0 && x >= hazardLeft - policy.JumpLead)
            { Press(game, Keys.Space); jumpFrame = frame; }
            if (jumpFrame >= 0 && frame - jumpFrame == policy.Hold) Release(game, Keys.Space);
            if (!doubled && jumpFrame >= 0 && policy.DoubleAfter >= 0 && frame - jumpFrame >= policy.DoubleAfter)
            { Release(game, Keys.Space); Press(game, Keys.Space); doubled = true; }
            if (!dashed && policy.DashLead >= 0 && x >= hazardLeft - policy.DashLead)
            { Press(game, Keys.LShiftKey); dashed = true; }
            Call(game, "UpdateGame", 1f / 180f);
            if ((int)Get(game, "deaths") != 0) return false;
            if ((float)Get(game, "playerX") >= goal && (bool)Get(game, "onGround")) return true;
        }
        return false;
    }
    static void SaveTraversalTrace(string file, RectangleF[] obstacles, List<PointF> trace, float width)
    {
        using (var bitmap = new Bitmap(1000, 500))
        using (Graphics g = Graphics.FromImage(bitmap))
        using (var pen = new Pen(Color.Cyan, 2))
        {
            g.Clear(Color.FromArgb(8, 8, 20));
            g.FillRectangle(Brushes.DimGray, -255, 350, 250, 20);
            g.FillRectangle(Brushes.DimGray, 60, 350, width, 20); g.FillRectangle(Brushes.DimGray, 60 + width + 65, 350, 420, 20);
            foreach (RectangleF r in obstacles) g.FillRectangle(Brushes.Red, r.X - 940, r.Y, r.Width, r.Height);
            if (trace.Count > 1) g.DrawLines(pen, trace.Select(p => new PointF(p.X - 940, p.Y)).ToArray());
            bitmap.Save(file);
        }
    }
    static void TestHazardClocks()
    {
        using (var game = new Form1())
        {
            object laser = Entity(game, "_lasers", "LaserBeam", new RectangleF(100, 100, 60, 10));
            Set(laser, "OffTime", 0.27f); Set(laser, "OnTime", 0.83f); Set(laser, "Timer", 0.2f);
            Call(game, "UpdateLasers", 1f);
            Expect(!(bool)Get(laser, "IsOn") && Math.Abs((float)Get(laser, "Timer") - 0.1f) < 0.0001f, "Laser discarded elapsed time at a phase boundary");
            Set(laser, "Timer", 0.2f); Set(laser, "IsOn", false);
            for (int i = 0; i < 180; i++) Call(game, "UpdateLasers", 1f / 180f);
            float fineLaser = (float)Get(laser, "Timer"); bool fineOn = (bool)Get(laser, "IsOn");
            Set(laser, "Timer", 0.2f); Set(laser, "IsOn", false);
            for (int i = 0; i < 360; i++) Call(game, "UpdateLasers", 1f / 360f);
            Expect(fineOn == (bool)Get(laser, "IsOn") && Math.Abs(fineLaser - (float)Get(laser, "Timer")) < 0.0001f, "Laser timing depends on step subdivision");
            object stomper = Entity(game, "_stompers", "Stomper", new RectangleF(200, 80, 44, 44));
            Set(stomper, "UpRect", new RectangleF(200, 80, 44, 44)); Set(stomper, "DownRect", new RectangleF(200, 300, 44, 44));
            Set(stomper, "UpWait", 0.6f); Set(stomper, "DropTime", 0.3f); Set(stomper, "DownWait", 0.2f); Set(stomper, "RiseTime", 0.4f);
            Set(stomper, "Timer", 0.2f); Set(stomper, "State", EnumValue("StomperState", "UpWait"));
            Call(game, "UpdateStompers", 1.5f);
            Expect(Get(stomper, "State").ToString() == "UpWait" && Math.Abs((float)Get(stomper, "Timer") - 0.2f) < 0.0001f, "Stomper discarded part of a complete cycle");
            Expect((RectangleF)Get(stomper, "Rect") == (RectangleF)Get(stomper, "UpRect"), "Stomper phase and physical rectangle disagree");
            Set(stomper, "Timer", 0.2f); Set(stomper, "State", EnumValue("StomperState", "UpWait"));
            for (int i = 0; i < 270; i++) Call(game, "UpdateStompers", 1f / 180f);
            float fineStomper = (float)Get(stomper, "Timer"); string fineState = Get(stomper, "State").ToString();
            Set(stomper, "Timer", 0.2f); Set(stomper, "State", EnumValue("StomperState", "UpWait"));
            for (int i = 0; i < 540; i++) Call(game, "UpdateStompers", 1f / 360f);
            Expect(fineState == Get(stomper, "State").ToString() && Math.Abs(fineStomper - (float)Get(stomper, "Timer")) < 0.0001f, "Stomper timing depends on step subdivision");
        }
        using (var game = new Form1())
        {
            object stomper = Entity(game, "_stompers", "Stomper", new RectangleF(200, 80, 44, 44));
            Set(stomper, "UpRect", new RectangleF(200, 80, 44, 44)); Set(stomper, "DownRect", new RectangleF(200, 300, 44, 44));
            Set(stomper, "UpWait", 0.6f); Set(stomper, "DropTime", 0.3f); Set(stomper, "DownWait", 0.2f); Set(stomper, "RiseTime", 0.4f);
            Call(game, "UpdateStompers", 0.75f);
            Expect(Get(stomper, "State").ToString() == "Dropping", "Stomper did not enter dropping phase");
            Near(((RectangleF)Get(stomper, "Rect")).Y, 190f, "Stomper rectangle lost leftover drop time");
            Call(game, "UpdateStompers", 0.45f);
            Expect(Get(stomper, "State").ToString() == "Rising", "Stomper did not cross the down-wait phase");
            Near(((RectangleF)Get(stomper, "Rect")).Y, 245f, "Stomper rectangle lost leftover rise time");
        }
        Console.WriteLine("PASS: laser/stomper phase boundaries preserve elapsed time and physical positions");
    }
    static void TestHazardTraversals(string output)
    {
        int cases = 0, solved = 0, skipped = 0, attempts = 0;
        var rows = new List<string> {"kind,seed,fast,wind,phase,auto,solved,attempts,policy"};
        var failures = new List<string>();
        foreach (int seed in new[] {0, 1, 2, 3})
        foreach (string kind in new[] {"Spikes", "Pillar", "Saw", "CeilingSpikes", "DropSpike", "Laser", "Stomper"})
        foreach (bool fast in new[] {false, true})
        using (var game = Seeded(607 + seed))
        {
            MakeTraversalScene(game, kind, seed, fast);
            RectangleF[] bounds = ((IEnumerable)Call(game, "ObstacleBounds")).Cast<RectangleF>().ToArray();
            if (bounds.Length == 0) { skipped++; continue; }
            float hazardLeft = bounds.Min(r => r.Left), goal = bounds.Max(r => r.Right) + 10;
            float platformWidth = List(game,"_platforms").Cast<RectangleF>().Single(p=>p.Left==1000f).Width;
            foreach (float wind in new[] {-135f, 0f, 135f})
            foreach (float phase in kind == "Laser" || kind == "Stomper" || kind == "Saw" ? new[] {0f, 0.25f, 0.5f, 0.75f} : new[] {0f})
            foreach (bool auto in new[] {false, true})
            {
                Call(game, "RestoreCheckpointSnapshot"); Set(game, "playerX", 0f); SetTraversalPhase(game, kind, phase);
                var state = HazardState(game); cases++; bool success = false; int tried = 0;
                string selected = "none"; List<PointF> bestTrace = null; float farthest = float.MinValue;
                foreach (TraversalPolicy policy in TraversalPolicies().Concat(ApproachPolicies()))
                {
                    List<PointF> trace; tried++; attempts++;
                    if (Traverse(game, state, policy, wind, hazardLeft, goal, auto, out trace))
                    { success = true; selected = policy.ToString(); break; }
                    float progress = trace.Max(p => p.X);
                    if (progress > farthest) { farthest = progress; bestTrace = trace; }
                }
                if (success) solved++;
                else
                {
                    string id = kind + "-s" + seed + "-fast" + fast + "-wind" + wind + "-phase" + phase.ToString(CultureInfo.InvariantCulture) + "-auto" + auto;
                    failures.Add(id); SaveTraversalTrace(Path.Combine(output, "traversal-" + id + ".png"), bounds, bestTrace, platformWidth);
                }
                rows.Add(kind + "," + seed + "," + fast + "," + wind.ToString(CultureInfo.InvariantCulture) + "," + phase.ToString(CultureInfo.InvariantCulture) + "," + auto + "," + success + "," + tried + "," + selected);
            }
        }
        AppSettings.AutoRun = false;
        File.WriteAllLines(Path.Combine(output, "hazard-traversals.csv"), rows);
        Console.WriteLine((failures.Count == 0 ? "PASS" : "FAIL") + ": traversal search: " + solved + "/" + cases + " cases solved, " + attempts + " attempts, " + skipped + " spawn skips");
        if (failures.Count > 0) Console.WriteLine("Unsolved controller searches: " + string.Join(" | ", failures));
        Expect(skipped == 0 && cases == 768, "Traversal fixtures did not cover all intended obstacle cases");
        Expect(failures.Count == 0, "Traversal controller found no safe route in " + failures.Count + " cases; inspect CSV and traces before judging reachability");
    }
}
