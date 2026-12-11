using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void TestRunRules(string output)
    {
        AppSettings.UsePlayer("RunRules");AppSettings.AutoRun=false;
        using(var game=Seeded(932))
        {
            Call(game,"CreateLevel");AppSettings.AutoRun=true;Call(game,"UpdateGame",1f/180f);
            Expect(!(bool)Get(game,"AutoRunner"),"Changing settings changes a running normal game");
            Set(game,"farthestX",(float)Get(game,"runStartX")+5*50f);Call(game,"RecordRunIfMeaningful");
            WaitRunWrites();
            Expect(HighscoreStore.LoadLatest(1)[0].Mode==RunMode.Normal,"Recorded mode follows pending setting instead of run rules");
            Call(game,"CreateLevel");Expect((bool)Get(game,"AutoRunner"),"New run ignores selected hardcore mode");
            AppSettings.AutoRun=false;Call(game,"UpdateGame",1f/180f);Expect((bool)Get(game,"AutoRunner"),"Running hardcore game can switch to normal");
            Set(game,"farthestX",(float)Get(game,"runStartX")+6*50f);Call(game,"RecordRunIfMeaningful");
            WaitRunWrites();
            Expect(HighscoreStore.LoadLatest(1)[0].Mode==RunMode.Hardcore,"Hardcore record lost run mode");
            string before=Geometry(game);
            using(var bitmap=new Bitmap(900,500))using(var g=Graphics.FromImage(bitmap))Call(game,"Form1_Paint",game,new PaintEventArgs(g,game.ClientRectangle));
            Expect(Geometry(game)==before,"Rendering changes level geometry");
        }
        HighscoreStore.AddRun("UnknownArchive",90000,100,2,1);
        var old=HighscoreStore.LoadAll().Last(e=>e.Name=="UnknownArchive");
        Expect(old.Mode==RunMode.Unknown,"Archive mode guessed incorrectly");
        foreach(string value in new[]{"Normal","Hardcore","Unknown","Invalid","999"})
        {
            object[] args={"Legacy|123|12|638000000000000000|2|1|"+value,null};
            bool parsed=(bool)GameType("HighscoreStore").GetMethod("TryParseLine",Flags).Invoke(null,args);
            Expect(parsed && ((HighscoreEntry)args[1]).Mode==(value=="Normal"?RunMode.Normal:value=="Hardcore"?RunMode.Hardcore:RunMode.Unknown),"Mode parsing rejects/guesses old or invalid mode");
        }
        foreach(string line in new[]{"Legacy|123|12","Legacy|123|12|638000000000000000","Legacy|123|12|638000000000000000|2|1"})
        {
            object[] args={line,null};Expect((bool)GameType("HighscoreStore").GetMethod("TryParseLine",Flags).Invoke(null,args) && ((HighscoreEntry)args[1]).Mode==RunMode.Unknown,"Old highscore format is no longer readable");
        }
        using(var scores=new HighscoresForm())
        {
            ShowTransparentMenu(scores);var mode=(ComboBox)Get(scores,"_mode");var list=(ListView)Get(scores,"_list");
            Expect(mode.SelectedIndex==0 && list.Items.Count==HighscoreStore.LoadAll().Count,"Default scoreboard hides previous records");
            mode.SelectedIndex=1;Expect(list.Items.Cast<ListViewItem>().All(row=>((HighscoreEntry)row.Tag).Mode==RunMode.Normal),"Normal scoreboard includes other modes");
            mode.SelectedIndex=2;Expect(list.Items.Count>0 && list.Items.Cast<ListViewItem>().All(row=>((HighscoreEntry)row.Tag).Mode==RunMode.Hardcore),"Hardcore filter mixes modes");
            mode.SelectedIndex=3;Expect(list.Items.Count>0 && list.Items.Cast<ListViewItem>().All(row=>((HighscoreEntry)row.Tag).Mode==RunMode.Unknown),"Archive filter mixes modes");
            scores.ClientSize=new Size(800,540);CaptureMenu(scores,Path.Combine(output,"scores-mode-800.png"));CheckMenuBounds(scores);CheckListFits(list);
        }
        using(var settings=new SettingsForm())
        {
            settings.ClientSize=new Size(600,540);CaptureMenu(settings,Path.Combine(output,"settings-600.png"));CheckMenuBounds(settings);
        }
        AppSettings.AutoRun=false;SaveEventually();
        Console.WriteLine("PASS: fixed per-run modes, actual mode recording, normal/hardcore/archive filters and old/invalid formats");
    }
}
