using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    sealed class PreviewLauncher : LauncherForm
    {
        protected override bool ShowWithoutActivation {get{return true;}}
    }
    static void CaptureMenu(Form form,string file)
    {
        ShopHandles(form);form.PerformLayout();
        using(var bitmap=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));bitmap.Save(file);}
    }
    static IEnumerable<Control> MenuControls(Control root)
    {
        foreach(Control child in root.Controls){yield return child;foreach(var nested in MenuControls(child))yield return nested;}
    }
    static Control MenuControl(Form form,string name){return form.Controls.Find(name,true).Single();}
    static void CheckMenuBounds(Form form)
    {
        var actions=MenuControls(form).Where(c=>c is Button).ToArray();
        foreach(var action in actions)
        {
            Rectangle bounds=new Rectangle(form.PointToClient(action.Parent.PointToScreen(action.Location)),action.Size);
            Expect(form.ClientRectangle.Contains(bounds),"Menu action outside viewport: "+action.Name+" "+bounds);
            Expect(action.Width>=100 && action.Height>=36,"Menu action too small: "+action.Name);
            Expect(!string.IsNullOrWhiteSpace(action.AccessibleName),"Menu action has no accessible name: "+action.Name);
        }
    }
    static void TestMainMenus(string output)
    {
        AppSettings.UsePlayer("Menu-Alpha");AppSettings.AddCoins(17);SaveEventually();
        AppSettings.UsePlayer("Menu-Beta");AppSettings.AddCoins(45);SaveEventually();AppSettings.UsePlayer("Menu-Alpha");
        using(var launcher=new PreviewLauncher())
        {
            launcher.Opacity=0;launcher.ShowInTaskbar=false;launcher.Show();Application.DoEvents();
            typeof(LauncherForm).GetMethod("ReloadKnownPlayers",Flags).Invoke(launcher,new object[]{false});
            foreach(Size size in new[]{new Size(800,560),new Size(960,620),new Size(1280,760)})
            {
                launcher.ClientSize=size;CaptureMenu(launcher,Path.Combine(output,"launcher-"+size.Width+".png"));CheckMenuBounds(launcher);
                var combo=(ComboBox)MenuControl(launcher,"playerProfile");
                Expect(combo.Left>=0 && combo.Right<=combo.Parent.ClientSize.Width,"Player selection extends beyond its container");
                Expect(launcher.AcceptButton==MenuControl(launcher,"play"),"Enter does not select the primary play action");
            }
            var player=(ComboBox)MenuControl(launcher,"playerProfile");player.Text="Menu-Beta";
            Expect((bool)typeof(LauncherForm).GetMethod("ApplySelectedPlayer",Flags).Invoke(launcher,null),"Menu profile switch failed");
            Expect(AppSettings.TotalCoins==45 && MenuControls(launcher).OfType<Label>().Any(label=>label.Text.Contains("45 Coins")),"Launcher shows previous profile's coins");
        }
        foreach(string value in new[]{"Resume","Restart","OpenSettings","ToggleFullscreen","ExitToMenu"})
        using(var pause=new PauseMenuForm(true,"SehrLangerSpieler"))
        {
            CaptureMenu(pause,Path.Combine(output,"pause-"+value+".png"));CheckMenuBounds(pause);
            Expect(!pause.TopMost,"Pause remains above unrelated desktop windows");
            Expect(pause.AcceptButton==pause.CancelButton && ((Control)pause.CancelButton).Name=="pauseResume","Enter/Escape do not resume");
            Call(MenuControl(pause,"pause"+value),"OnClick",EventArgs.Empty);
            Expect(pause.Action.ToString()==value && pause.DialogResult==DialogResult.OK,"Wrong pause action: "+value);
        }
        using(var settings=new SettingsForm())
        {
            foreach(Size size in new[]{new Size(600,540),new Size(680,600),new Size(900,700)})
            {settings.ClientSize=size;CaptureMenu(settings,Path.Combine(output,"settings-"+size.Width+".png"));CheckMenuBounds(settings);}
            var volume=(TrackBar)Get(settings,"_vol");volume.Value=37;
            Expect(((Label)Get(settings,"_volLabel")).Text.Contains("37"),"Keyboard volume change does not update the label");
            ((CheckBox)Get(settings,"_fullscreen")).Checked=true;
            Expect(!((CheckBox)Get(settings,"_maximized")).Enabled,"Fullscreen still offers conflicting maximized-window control");
            ((CheckBox)Get(settings,"_autoRun")).Checked=true;Call(settings,"SaveOptions");
            Expect(AppSettings.Volume==37 && AppSettings.Fullscreen && AppSettings.AutoRun,"Settings actions do not apply selected values");
            Expect(((Label)Get(settings,"_feedback")).Text.Contains("übernommen"),"Settings do not show inline confirmation");
        }
        using(var controls=new ControlsForm())
        {
            foreach(Size size in new[]{new Size(600,560),new Size(660,590)})
            {controls.ClientSize=size;CaptureMenu(controls,Path.Combine(output,"controls-"+size.Width+".png"));CheckMenuBounds(controls);}
            Expect(controls.AcceptButton==controls.CancelButton,"Control guide cannot be dismissed with Enter/Escape");
        }
        AppSettings.AutoRun=false;AppSettings.Fullscreen=false;AppSettings.StartMaximized=false;SaveEventually();
        Console.WriteLine("PASS: three launcher/settings sizes, bounded profile selector, profile coin refresh, five pause actions, Enter/Escape and inline settings application");
    }

    static void TestForegroundArt(string output)
    {
        Type art=GameType("WorldArt");Call(art,"Prepare");
        var sprites=(Bitmap[])Get(art,"HardwareSprites");var frames=(Bitmap[])Get(art,"SawFrames");
        Expect(sprites.Length==10 && sprites.All(s=>s!=null),"Incomplete foreground sprite cache");
            Expect(frames.Length==16 && frames.All(s=>s!=null),"Incomplete prepared saw rotation");
        long bytes=sprites.Concat(frames).Sum(s=>(long)s.Width*s.Height*4);
        Expect(bytes<150000,"Foreground cache exceeds its small fixed budget");
        foreach(var frame in frames)
        {
            Expect(frame.GetPixel(0,0).A==0 && frame.GetPixel(29,0).A==0,"Saw art extends into empty collision corners");
            Expect(frame.GetPixel(15,15).A>200,"Saw bearing is missing");
        }
        Expect(sprites[1].GetPixel(0,0).A==0 && sprites[1].GetPixel(23,0).A==0,"Floor spike has rectangular damage-looking corners");
        Expect(sprites[2].GetPixel(0,21).A==0 && sprites[2].GetPixel(23,21).A==0,"Ceiling spike points the wrong way");
        using(var sheet=new Bitmap(820,220))using(var g=Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(14,24,38));
            for(int i=0;i<sprites.Length;i++)g.DrawImageUnscaled(sprites[i],18+i*58,14);
            for(int i=0;i<frames.Length;i++)g.DrawImageUnscaled(frames[i],18+i*48,140);
            sheet.Save(Path.Combine(output,"foreground-sprites.png"));
        }
        object cached=sprites[0];Call(art,"Prepare");Expect(ReferenceEquals(cached,sprites[0]),"Foreground cache is rebuilt during rendering");
        using(var game=Seeded(922))
        {
            Call(game,"CreateLevel");foreach(string list in WorldLists)List(game,list).Clear();
            List(game,"_platforms").Add(new RectangleF(-100000,460,200000,40));List(game,"_platforms").Add(new RectangleF(20,380,850,20));
            Set(game,"playerX",50f);Set(game,"playerY",336f);Set(game,"cameraX",0f);Set(game,"invulnTimer",0f);Set(game,"_activeCheckpointId",1);
            foreach(var pair in new[]{new{Kind="Spikes",X=155f},new{Kind="CeilingSpikes",X=225f},new{Kind="DropSpike",X=295f},new{Kind="Saw",X=375f},new{Kind="Pillar",X=460f}})
            {
                var rect=new RectangleF(pair.X,pair.Kind=="CeilingSpikes" || pair.Kind=="DropSpike"?270:350, pair.Kind=="Saw"?30:24, pair.Kind=="Saw"?30:pair.Kind=="Pillar"?30:22);
                object hazard=Entity(game,"_hazards","Hazard",rect);Set(hazard,"Kind",EnumValue("HazardKind",pair.Kind));Set(hazard,"TargetY",358f);Set(hazard,"Triggered",true);
            }
            object checkpoint=Entity(game,"_checkpoints","Checkpoint",new RectangleF(580,290,26,90));Set(checkpoint,"Id",1);
            object inactive=Entity(game,"_checkpoints","Checkpoint",new RectangleF(655,290,26,90));Set(inactive,"Id",2);
            Entity(game,"_pads","BouncePad",new RectangleF(760,368,38,12));
            string geometry=Geometry(game);
            foreach(int theme in new[]{0,3,4,6,7})
            {Set(game,"_bgTheme",theme);Set(game,"farthestX",(float)Get(game,"runStartX")+(theme*300+20)*50f);RenderPlaythrough(game,Path.Combine(output,"foreground-world-"+theme+".png"));}
            Expect(Geometry(game)==geometry,"Foreground art modified game geometry or phases");
        }
        Console.WriteLine("PASS: ten bounded hardware sprites, sixteen saw frames, triangular/round masks, active checkpoints and unchanged world geometry");
    }
}
