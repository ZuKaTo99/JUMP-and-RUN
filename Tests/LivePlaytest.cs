using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static class LivePlaytest
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly HashSet<Form1> Attached = new HashSet<Form1>();
    static StreamWriter Log;
    static readonly Dictionary<Form1, Action> EnforcePause = new Dictionary<Form1, Action>();
    static object Read(object target, string name) { return target.GetType().GetField(name, Flags).GetValue(target); }
    static void Invoke(object target, string name, params object[] args) { target.GetType().GetMethod(name, Flags).Invoke(target, args); }
    static void Down(Form1 game, Keys key) { Invoke(game, "Form1_KeyDown", game, new KeyEventArgs(key)); }
    static void Up(Form1 game, Keys key) { Invoke(game, "Form1_KeyUp", game, new KeyEventArgs(key)); }
    static string Value(object value) { return Convert.ToString(value, CultureInfo.InvariantCulture); }
    static void Attach(Form1 game)
    {
        var bar = new FlowLayoutPanel {Height = 24, Width = 640, Left = Math.Max(0, game.ClientSize.Width - 646), Top = game.ClientSize.Height - 24, Anchor = AnchorStyles.Right | AnchorStyles.Bottom, BackColor = Color.FromArgb(18,18,26), WrapContents = false, Margin = Padding.Empty, Padding = Padding.Empty};
        var step = new CheckBox {Text = "Nach Impuls pausieren", Checked = true, AutoSize = true, ForeColor = Color.White, Margin = new Padding(3,3,0,0)};
        var pulse = new Timer {Interval = 10}; var watch = new Stopwatch(); int duration = 0; bool frozen = true;
        Action resume = () => { frozen = false; Invoke(game, "ResumeGameLoop"); };
        Action release = () => { pulse.Stop(); Up(game, Keys.D); Up(game, Keys.A); Up(game, Keys.Space); Up(game, Keys.LShiftKey); if (step.Checked) { frozen = true; Invoke(game, "PauseGameLoop"); } };
        EnforcePause[game] = () => { if (frozen && (bool)Read(game,"_timer").GetType().GetProperty("Enabled",Flags).GetValue(Read(game,"_timer"),null)) Invoke(game,"PauseGameLoop"); };
        Invoke(game,"PauseGameLoop");
        Action<int, bool, bool> move = (milliseconds, jump, left) =>
        {
            release(); resume(); Down(game, left ? Keys.A : Keys.D);
            if (jump) Down(game, Keys.Space);
            duration = milliseconds; watch.Restart(); pulse.Start();
        };
        pulse.Tick += (_, __) => { if (watch.ElapsedMilliseconds >= duration) release(); };
        Action<string,int,Action> add = (text,width,action) =>
        {
            var button = new Button {Text = text, Width = width, Height = 23, Margin = new Padding(1,0,1,0), BackColor = Color.FromArgb(32,32,42), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 8)};
            button.Click += (_, __) => action(); bar.Controls.Add(button);
        };
        add("← 0,25 s", 74, () => move(250,false,true));
        add("→ 0,25 s", 74, () => move(250,false,false));
        add("Sprung →", 84, () => move(600,true,false));
        add("Doppelsprung", 99, () => { release(); resume(); Down(game,Keys.D); Down(game,Keys.Space); duration = 350; watch.Restart(); pulse.Start(); });
        add("Dash", 54, () => { release(); resume(); Down(game,Keys.D); Down(game,Keys.LShiftKey); Up(game,Keys.LShiftKey); duration = 140; watch.Restart(); pulse.Start(); });
        add("Loslassen", 78, release);
        bar.Controls.Add(step);
        step.CheckedChanged += (_, __) => { if (step.Checked) release(); else resume(); };
        game.Controls.Add(bar); bar.BringToFront();
        game.KeyDown += (_, e) => { if (e.KeyCode == Keys.F10) { bar.Visible = !bar.Visible; e.SuppressKeyPress = true; } };
        string lastTrace = null;
        var trace = new Timer {Interval = 100};
        trace.Tick += (_, __) =>
        {
            if (game.IsDisposed) return;
            string[] names = {"playerX","playerY","velX","velY","onGround","cameraX","runStartX","farthestX","deaths","coinsCollected","checkpointsReached","_activeCheckpointId","_activeEvent","_dashCount"};
            string values = string.Join(",", names.Select(n => Value(Read(game,n))));
            if (values == lastTrace) return;
            lastTrace = values;
            Log.WriteLine(DateTime.UtcNow.ToString("o") + "," + values);
            Log.Flush();
        };
        trace.Start();
        game.FormClosed += (_, __) => { pulse.Stop(); trace.Stop(); pulse.Dispose(); trace.Dispose(); Attached.Remove(game); EnforcePause.Remove(game); };
    }
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        string data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PlaytestData"); Directory.CreateDirectory(data);
        typeof(Form1).Assembly.GetType("JUMP_and_RUN.GameStorage").GetProperty("RootOverride", Flags).SetValue(null,data,null);
        Log = new StreamWriter(Path.Combine(data,"live-run.csv"),false);
        Log.WriteLine("utc,x,y,vx,vy,ground,camera,run_start,farthest,deaths,coins,checkpoints,checkpoint_id,event,dashes");
        Application.ThreadException += (_, e) => { File.WriteAllText(Path.Combine(data,"exception.txt"),e.Exception.ToString()); MessageBox.Show(e.Exception.ToString(),"Playtest-Fehler"); };
        AppSettings.PlayerName = "Playtest"; AppSettings.Load(); AppSettings.UsePlayer("Playtest");
        AppSettings.Volume = 30; AppSettings.AutoRun = false; AppSettings.Fullscreen = false; AppSettings.StartMaximized = false;
        Application.Idle += (_, __) => { foreach (var game in Application.OpenForms.OfType<Form1>().ToArray()) { if (Attached.Add(game)) Attach(game); EnforcePause[game](); } };
        Application.ApplicationExit += (_, __) => { PlayerStatsStore.Flush(); AppSettings.Save(); Log.Dispose(); };
        var gameForm = (Form1)Activator.CreateInstance(typeof(Form1), Flags, null, new object[] {(int?)607}, null);
        Application.Run(gameForm);
    }
}
