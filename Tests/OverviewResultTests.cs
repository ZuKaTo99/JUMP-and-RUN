using System;
using System.Collections;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using JUMP_and_RUN;

internal static partial class RegressionTests
{
    static void ShowTransparentMenu(Form form)
    {form.Opacity=0;form.ShowInTaskbar=false;form.Show();Application.DoEvents();}

    static void CheckListFits(ListView list)
    {Expect(list.Columns.Cast<ColumnHeader>().Sum(c=>c.Width)<=list.ClientSize.Width-16,"List columns require horizontal scrolling");}

    static void CheckSearchCaption(Form form)
    {
        var caption=MenuControl(form,"searchCaption");
        Expect(caption.Visible && caption.Height>=24 && caption.Width>=100 && caption.Bottom<=caption.Parent.Height,"Search caption has no visible layout space");
        for(Control child=caption;child.Parent!=null && child!=form;child=child.Parent)
            Expect(child.Parent.ClientRectangle.Contains(child.Bounds),"Search control overflows parent layout: "+child.GetType().Name+" "+child.Bounds);
    }

    static void TestOverviewMenus(string output)
    {
        Expect(AppSettings.UsePlayer("Overview"),"Cannot select overview test profile");
        int bank=AppSettings.TotalCoins;
        var stats=PlayerStatsStore.Get("Overview");
        string path=(string)Get(typeof(HighscoreStore),"FilePath");Directory.CreateDirectory(Path.GetDirectoryName(path));
        long ticks=DateTime.UtcNow.Ticks-TimeSpan.FromDays(2).Ticks;
        var entries=Enumerable.Range(0,380).Select(i=>new HighscoreEntry {
            Name=i%3==0?"Overview":"Runner "+i,Score=1000+i,Meters=800-i,Coins=i%50,Deaths=i%4,TimeUtcTicks=ticks+i
        }).ToList();
        entries.Add(new HighscoreEntry{Name="Overview",Score=int.MaxValue,Meters=12500,Coins=999,Deaths=12,TimeUtcTicks=ticks-1});
        entries.Add(new HighscoreEntry{Name="Neuester",Score=1,Meters=1,TimeUtcTicks=ticks+1000});
        string[] lines=entries.Select(e=>(string)Call(typeof(HighscoreStore),"ToLine",e)).ToArray();
        File.WriteAllLines(path,lines.Concat(new[]{lines[10]}));
        using(var form=new HighscoresForm())
        {
            ShowTransparentMenu(form);((ComboBox)Get(form,"_mode")).SelectedIndex=0;var list=(ListView)Get(form,"_list");
            Expect(list.Items.Count==383,"Bestenliste still hides runs after 350");
            Expect(((HighscoreEntry)list.Items[0].Tag).Score==int.MaxValue,"Default score ordering failed");
            foreach(Size size in new[]{new Size(800,540),new Size(1020,650),new Size(1280,760)})
            {form.ClientSize=size;CaptureMenu(form,Path.Combine(output,"scores-"+size.Width+".png"));CheckMenuBounds(form);CheckListFits(list);CheckSearchCaption(form);}
            var search=(TextBox)Get(form,"_search");var mine=(CheckBox)Get(form,"_mine");var sort=(ComboBox)Get(form,"_sort");
            search.Text="oVeRvIeW";Expect(list.Items.Count==128,"Case-insensitive player search failed");
            mine.Checked=true;Expect(list.Items.Count==128,"Active profile filter excludes own runs");
            search.Text="Runner";Expect(list.Items.Count==0 && !((Button)Get(form,"_btnDelete")).Enabled,"Empty score filter keeps a stale deletion selection");
            Expect(((Label)Get(form,"_empty")).Visible,"Empty score filter has no explanation");
            mine.Checked=false;search.Clear();sort.SelectedIndex=1;
            Expect(((HighscoreEntry)list.Items[0].Tag).Meters==12500,"Distance sorting failed");
            sort.SelectedIndex=2;Expect(((HighscoreEntry)list.Items[0].Tag).Name=="Neuester","Latest-run sorting failed");
            search.Text="Runner 10";
            var duplicate=list.Items.Cast<ListViewItem>().First(item=>((HighscoreEntry)item.Tag).Name=="Runner 10");duplicate.Selected=true;
            Expect(((Button)Get(form,"_btnDelete")).Enabled,"Selected run cannot be deleted");
            var selected=(HighscoreEntry)Call(form,"SelectedRun");
            Expect(ReferenceEquals(selected,duplicate.Tag),"Filtered selection points to a different source run");
            Expect((bool)Call(form,"DeleteRun",selected),"Filtered run deletion failed");
            Expect(HighscoreStore.LoadAll().Count==382 && HighscoreStore.LoadAll().Count(e=>e.Name=="Runner 10")==1,"Deleting one duplicate removed another run");
            Expect((bool)Call(form,"DeleteRun",selected) && HighscoreStore.LoadAll().Count==382,"Repeated deletion is not idempotent");
            search.Text="absent";CaptureMenu(form,Path.Combine(output,"scores-empty-filter.png"));
        }
        Expect(HighscoreStore.Reset(),"Cannot clear isolated overview scores");
        using(var form=new HighscoresForm())
        {ShowTransparentMenu(form);Expect(!((Button)Get(form,"_btnReset")).Enabled,"Empty leaderboard offers reset");CaptureMenu(form,Path.Combine(output,"scores-empty.png"));}
        Near(PlayerStatsStore.Get("Overview").MetersLifetime,stats.MetersLifetime,"Overview actions changed lifetime distance");
        Expect(AppSettings.TotalCoins==bank,"Overview actions changed bank coins");

        Type store=GameType("AchievementStore");
        Call(store,"Unlock",Enum.Parse(GameType("AchievementId"),"Meters100"));
        Call(store,"Unlock",Enum.Parse(GameType("AchievementId"),"Dash1"));
        var before=(IDictionary)Call(store,"GetSnapshot");int done=before.Values.Cast<bool>().Count(v=>v);
        using(var form=(Form)Activator.CreateInstance(GameType("AchievementsForm"),true))
        {
            ShowTransparentMenu(form);var board=(Control)Get(form,"_board");var cards=(IList)Get(board,"_entries");int count=cards.Count;
            foreach(Size size in new[]{new Size(800,550),new Size(960,660),new Size(1280,760),new Size(1920,1000)})
            {form.ClientSize=size;Call(board,"SelectEntry",0);CaptureMenu(form,Path.Combine(output,"milestones-"+size.Width+".png"));CheckMenuBounds(form);CheckSearchCaption(form);Expect((int)Get(board,"_cardWidth")>=250,"Milestone cards are too narrow");}
            Call(board,"OnMouseWheel",new MouseEventArgs(MouseButtons.None,0,20,20,-120));Expect((int)Get(board,"_scroll")>0,"Mouse wheel cannot scroll milestone cards");
            var thumb=(Rectangle)Call(board,"ScrollThumb");Call(board,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,thumb.Left+2,thumb.Top+2,0));
            Call(board,"OnMouseMove",new MouseEventArgs(MouseButtons.Left,0,thumb.Left+2,board.ClientSize.Height-3,0));Call(board,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,thumb.Left+2,board.ClientSize.Height-3,0));
            Expect((int)Get(board,"_scroll")>100,"Milestone scrollbar cannot be dragged");Call(board,"SelectEntry",0);
            var padType=GameType("GamepadDevice");GamepadState pad=default(GamepadState);
            SetStatic(padType,"ReadOverride",new Func<GamepadState>(()=>pad));
            try
            {
                form.Activate();Application.DoEvents();board.Focus();pad.Connected=true;PollMenuPad(form);
                pad.Buttons=0x0002;PollMenuPad(form);Expect((int)Get(board,"_selected")==(int)Get(board,"_columns"),"Controller cannot navigate milestone cards");
                pad.Buttons=0;PollMenuPad(form);pad.Buttons=0x1000;PollMenuPad(form);Expect(form.Visible,"Controller A unexpectedly closes milestone cards");
            }
            finally{SetStatic(padType,"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));}
            var status=(ComboBox)Get(form,"_filter");var search=(TextBox)Get(form,"_search");
            status.SelectedIndex=2;Expect(cards.Count==done,"Unlocked filter does not reflect snapshot");
            status.SelectedIndex=1;Expect(cards.Count==count-done,"Open filter does not reflect snapshot");
            status.SelectedIndex=0;
            int combined=0;
            for(int i=1;i<6;i++)
            {
                ((Button)MenuControl(form,"milestoneCategory"+i)).PerformClick();combined+=cards.Count;
                Expect(cards.Count>0,"Empty milestone category: "+i);
                foreach(object entry in cards)Expect((string)Call(GameType("AchievementsForm"),"GroupOf",Get(entry,"Id"))==((Control)MenuControl(form,"milestoneCategory"+i)).AccessibleName,"Wrong milestone category");
            }
            Expect(combined==count,"Categories duplicate or omit milestones");
            ((Button)MenuControl(form,"milestoneCategory3")).PerformClick();search.Text="dash";Expect(cards.Count>0,"Description/title search failed");
            Call(board,"SelectEntry",0);
            Expect(((Label)Get(form,"_detail")).Text.Contains((string)Get(cards[0],"Description")),"Selected milestone does not show full description");
            Call(board,"OnKeyDown",new KeyEventArgs(Keys.End));Expect((int)Get(board,"_selected")==cards.Count-1,"Keyboard cannot reach the last milestone");
            var last=(Rectangle)Call(board,"CardBounds",cards.Count-1);Expect(last.Top>=0 && last.Bottom<=board.ClientSize.Height,"Selected card does not scroll into view");
            Call(board,"OnKeyDown",new KeyEventArgs(Keys.Home));Expect((int)Get(board,"_selected")==0,"Keyboard cannot return to first milestone");
            search.Text="no such milestone";Expect(cards.Count==0 && ((Label)Get(form,"_empty")).Visible,"Missing empty milestone state");
            CaptureMenu(form,Path.Combine(output,"milestones-empty-filter.png"));
        }
        var after=(IDictionary)Call(store,"GetSnapshot");
        Expect(before.Count==after.Count && before.Keys.Cast<object>().All(key=>Equals(before[key],after[key])),"Browsing milestones unlocks achievements");
        Expect(AppSettings.TotalCoins==bank,"Browsing milestones spends coins");
        Console.WriteLine("PASS: 383 score rows, three sizes, search/profile/sort filters, exact duplicate deletion, six milestone categories/status/detail and read-only profile progress");
    }

    static Form ResultForm(object result,bool preferMenu)
    {return (Form)Activator.CreateInstance(GameType("RunResultsForm"),Flags,null,new object[]{result,"SehrLangerSpieler",true,preferMenu},null);}

    static void TestRunResultMenus(string output)
    {
        object result=Make("RunSummary");Set(result,"Meters",12584.5f);Set(result,"Score",1234567);Set(result,"Coins",1234);
        Set(result,"Deaths",12);Set(result,"Checkpoints",31);Set(result,"EventsSurvived",7);Set(result,"MissionsCompleted",3);Set(result,"BestCombo",42);Set(result,"DeathPenaltyTotal",6700L);
        using(var form=ResultForm(result,false))
        {
            foreach(Size size in new[]{new Size(700,540),new Size(820,610),new Size(1100,720)})
            {
                form.ClientSize=size;CaptureMenu(form,Path.Combine(output,"result-"+size.Width+".png"));CheckMenuBounds(form);
                foreach(var value in MenuControls(form).OfType<Label>().Where(l=>Equals(l.Tag,"resultNumber")))
                {
                    var font=(Font)Get(value,"FittedFont");
                    Expect(value.Width>=150 && value.Height>=35,"Result value does not fill its tile");
                    Expect(TextRenderer.MeasureText(value.Text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width<=value.ClientSize.Width-8,"Result value clips: "+value.Text);
                }
            }
            Expect(form.AcceptButton==MenuControl(form,"resultReplay") && form.CancelButton==MenuControl(form,"resultMenu"),"Death result Enter/Escape defaults are wrong");
            Expect(MenuControls(form).OfType<Label>().Any(l=>l.Text=="−6.700"),"Result does not show actual total penalty");
            Call(MenuControl(form,"resultReplay"),"OnClick",EventArgs.Empty);Expect((bool)Get(form,"Replay"),"Replay button does not request new run");
        }
        using(var form=ResultForm(result,true))
        {
            Expect(form.AcceptButton==MenuControl(form,"resultMenu"),"Pause exit does not default to main menu");
            Call(MenuControl(form,"resultMenu"),"OnClick",EventArgs.Empty);Expect(!(bool)Get(form,"Replay") && form.DialogResult==DialogResult.OK,"Main menu result choice failed");
        }
        Console.WriteLine("PASS: paused result layout at three sizes, German score/penalty display, replay and menu defaults");
    }

    static void TestRunResultFlow()
    {
        Expect(AppSettings.UsePlayer("ResultFlow"),"Cannot select result flow profile");AppSettings.AutoRun=false;
        int records=HighscoreStore.LoadAll().Count;float lifetime=PlayerStatsStore.Get(AppSettings.PlayerName).MetersLifetime;
        using(var game=Seeded(923))
        {
            Call(game,"CreateLevel");Set(game,"_gameStarted",true);Set(game,"_gameHasFocus",false);
            Set(game,"farthestX",(float)Get(game,"runStartX")+20*50f);Set(game,"_bonusScore",550);Set(game,"coinsCollected",7);
            Set(game,"playerY",game.ClientSize.Height-40f);Set(game,"onGround",false);Set(game,"invulnTimer",0f);
            Call(game,"AdvanceGameFrame",0.1f);
            Expect((bool)Get(game,"_runResultPending") && (int)Get(game,"deaths")==1,"Real fatal step did not request a result");
            float x=(float)Get(game,"playerX"),y=(float)Get(game,"playerY"),bg=(float)Get(game,"_bgTime");
            for(int i=0;i<5;i++){Call(game,"AdvanceGameFrame",0.1f);Call(game,"UpdateGame",1f/180f);}
            Press(game,Keys.R);Press(game,Keys.Space);
            Near((float)Get(game,"playerX"),x,"Player moves while result is pending");Near((float)Get(game,"playerY"),y,"Player falls while result is pending");
            Near((float)Get(game,"_bgTime"),bg,"World time advances during result");Expect((int)Get(game,"deaths")==1,"Pending result repeats death");
            int choices=0;int finalScore=(int)Get(game,"score");
            Set(game,"RunResultReplayOverride",new Func<bool,bool>(preferMenu=>
            {
                choices++;Expect(!preferMenu,"Terminal death defaults to leaving instead of replay");
                Expect((bool)Get(game,"_runResultOpen") && !(bool)Get(Get(game,"_timer"),"Enabled"),"Result does not stop game clock");
                Set(game,"_gameHasFocus",true);Call(game,"ResumeGameLoop");Expect(!(bool)Get(Get(game,"_timer"),"Enabled"),"Focus resumes clock under result window");Set(game,"_gameHasFocus",false);
                var summary=Get(game,"_lastSummary");Expect((int)Get(summary,"Score")==finalScore && (int)Get(summary,"Deaths")==1 && (long)Get(summary,"DeathPenaltyTotal")==100,"Result captures values before death penalty");
                Expect((int)Get(summary,"Coins")==7,"Result loses run coins");
                Call(game,"RecordRunIfMeaningful");Expect(HighscoreStore.LoadAll().Count==records+1,"Result/close records the same run twice");
                return true;
            }));
            Call(game,"PresentRunResult");Call(game,"PresentRunResult");
            Expect(choices==1 && !(bool)Get(game,"_runResultPending") && !(bool)Get(game,"_runResultOpen"),"Result opens repeatedly or remains paused after choice");
            Expect((int)Get(game,"deaths")==0 && (int)Get(game,"score")==0 && !(bool)Get(game,"_runRecorded"),"Replay does not start a clean run");
            Near(PlayerStatsStore.Get(AppSettings.PlayerName).MetersLifetime,lifetime+20,"Result counts lifetime distance twice");
            // A checkpoint death remains inside the current run, without an end screen.
            Set(game,"_activeCheckpointId",0);Call(game,"CaptureCheckpointSnapshot");
            Set(game,"playerY",game.ClientSize.Height-40f);Set(game,"invulnTimer",0f);Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"deaths")==1 && !(bool)Get(game,"_runResultPending"),"Checkpoint death ends the run");
            Near((float)Get(game,"playerX"),(float)Get(game,"spawnX"),"Checkpoint death no longer respawns");
            Set(game,"farthestX",(float)Get(game,"runStartX")+5*50f);
            Set(game,"RunResultReplayOverride",new Func<bool,bool>(preferMenu=>{choices++;Expect(preferMenu,"Pause exit lost main-menu preference");return false;}));
            Call(game,"RequestRunResult",true);Call(game,"PresentRunResult");Call(game,"RecordRunIfMeaningful");
            Expect(choices==2 && HighscoreStore.LoadAll().Count==records+2,"Menu exit loses run or duplicates final record");
        }
        using(var game=Seeded(924))
        {
            Call(game,"CreateLevel");Set(game,"farthestX",(float)Get(game,"runStartX")+4*50f);Call(game,"RestartRun");
            Expect(HighscoreStore.LoadAll().Count==records+3 && (int)Get(game,"score")==0,"Quick restart loses previous record");
            Expect(!(bool)Get(game,"_runResultPending"),"Quick restart opens an unwanted result window");
        }
        Console.WriteLine("PASS: fatal physics step freezes result, blocked run input/focus, one record per run, actual death penalty, clean replay, checkpoint respawn, menu exit and quick restart");
    }
}
