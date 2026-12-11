using System;
using System.Collections;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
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

    static object SummaryFixture(string player="ResultFixture",RunMode mode=RunMode.Normal,int score=48626,float meters=842.6f,
        string[] missions=null,Array milestones=null,int theme=0,int[] coinSources=null,int bonusRoutes=1,int? skinArgb=null)
    {
        int[] amounts=coinSources??new[]{62,108,80,20,30};
        var coins=Activator.CreateInstance(GameType("RunCoinBreakdown"),Flags,null,amounts.Cast<object>().ToArray(),null);
        if(milestones==null)
        {
            milestones=Array.CreateInstance(GameType("AchievementId"),3);
            string[] names={"Meters750","Combo15","Checkpoints3"};
            for(int i=0;i<names.Length;i++)milestones.SetValue(Enum.Parse(GameType("AchievementId"),names[i]),i);
        }
        return Activator.CreateInstance(GameType("RunSummary"),Flags,null,new object[]{player,mode,meters,score,coins,
            1,100L,24,3,1,3,missions??new[]{"100 Coins","3 Checkpoints"},milestones,theme,skinArgb??Color.Cyan.ToArgb(),bonusRoutes},null);
    }
    static Form ResultForm(object result,bool preferMenu)
    {return (Form)Activator.CreateInstance(GameType("RunResultsForm"),Flags,null,new object[]{result,preferMenu,false,null},null);}
    static object RecordResult(object result,bool saved=true,bool previous=true,int score=40000,float meters=714.2f)
    {return Activator.CreateInstance(GameType("RunRecordResult"),Flags,null,new object[]{result,true,previous,score,meters,saved},null);}
    static Task QueueResult(object result,bool retry=false)
    {return (Task)Call(typeof(HighscoreStore),"RecordRunAsync",result,retry);}
    static void WaitRunWrites()
    {PumpUntil(()=>((Task)Call(typeof(HighscoreStore),"FlushPendingRunsAsync")).IsCompleted && (int)Get(typeof(HighscoreStore),"pendingRunWrites")==0);}

    static void TestResultData()
    {
        Expect(AppSettings.UsePlayer("ResultData"),"Cannot select isolated result profile");AppSettings.AutoRun=false;
        using(var game=Seeded(183))
        {
            FlatPacingScene(game);Release(game,Keys.D);Set(game,"velX",0f);
            List(game,"_runMissions").Clear();
            var mission=Make("RunMissionState");Set(mission,"Kind",EnumValue("RunMissionKind","Coins100"));
            Set(mission,"RewardCoins",13);Set(mission,"RewardScore",100);List(game,"_runMissions").Add(mission);
            int bank=AppSettings.TotalCoins;
            var rect=(RectangleF)Call(game,"PlayerRect");
            var main=Entity(game,"_coins","CoinPickup",rect);Set(main,"Id",120001);
            var bonus=Entity(game,"_coins","CoinPickup",rect);Set(bonus,"Id",120002);Set(bonus,"Bonus",true);
            List(game,"_coins")[0]=main;List(game,"_coins")[1]=bonus;
            var prize=Entity(game,"_topBonuses","TopBonusPickup",rect);Set(prize,"Id",120003);Set(prize,"Coins",17);
            Set(game,"_activeCheckpointId",0);Call(game,"CaptureCheckpointSnapshot");
            Call(game,"UpdateGame",1f/180f);
            Call(game,"CompleteRunMission",mission);Call(game,"CompleteRunMission",mission);
            Call(game,"FinishRunEvent",EnumValue("RunEventKind","Wind"));
            Expect((int)Get(game,"coinsCollected")==37 && AppSettings.TotalCoins==bank+37,"Actual award paths lose/duplicate coins");
            Expect((int)Get(game,"_mainPathCoins")==1 && (int)Get(game,"_bonusPathCoins")==1 && (int)Get(game,"_bonusCompletionCoins")==17 &&
                (int)Get(game,"_eventCoins")==5 && (int)Get(game,"_missionCoins")==13,"Actual coin sources misclassified");
            Set(game,"playerY",game.ClientSize.Height-40f);Set(game,"invulnTimer",0f);Call(game,"UpdateGame",1f/180f);
            Expect((int)Get(game,"deaths")==1 && (int)Get(game,"coinsCollected")==37,"Checkpoint death resets coin ledger");
            Expect(List(game,"_coins").Count==0 && List(game,"_topBonuses").Count==0,"Respawn restores previously paid rewards");
            Call(game,"UpdateGame",1f/180f);Expect(AppSettings.TotalCoins==bank+37,"Respawn grants coins twice");
            foreach(string name in new[]{"Dash1","Dash10","Meters100","Meters250","Meters500","Meters750","Combo3","Combo5","Combo8","Combo10"})
                Call(game,"UnlockAchievementIfReady",Enum.Parse(GameType("AchievementId"),name),true);
            int unlocks=List(game,"_newRunMilestones").Count;Expect(unlocks>=10,"Result milestones depend on bounded popup queue");
            List(game,"_achievementPopupQueue").Clear();
            Set(game,"farthestX",(float)Get(game,"runStartX")+50*50f);Call(game,"CaptureRunSummary");
            var summary=Get(game,"_lastSummary");
            Expect((int)Get(summary,"Coins")==37 && (int)Get(summary,"MissionsCompleted")==1 && (int)Get(summary,"MissionsTotal")==1,"Frozen result has wrong totals");
            Expect(((IList)Get(summary,"NewMilestones")).Count==unlocks,"Popup removal loses result milestones");
            int score=(int)Get(summary,"Score");Set(game,"score",999999);List(game,"_runMissions").Clear();List(game,"_newRunMilestones").Clear();
            Call(game,"CaptureRunSummary");Expect(ReferenceEquals(summary,Get(game,"_lastSummary")) && (int)Get(summary,"Score")==score && (int)Get(summary,"MissionsCompleted")==1,"Snapshot changes with live run state");
            foreach(var property in summary.GetType().GetProperties(Flags))Expect(property.GetSetMethod(true)==null,"Snapshot property is mutable: "+property.Name);
            bool readOnly=false;try{((IList)Get(summary,"CompletedMissions")).Clear();}catch(NotSupportedException){readOnly=true;}Expect(readOnly,"Snapshot collection is mutable");
            Call(game,"CreateLevel");Expect((int)Get(game,"_mainPathCoins")==0 && List(game,"_newRunMilestones").Count==0 && Get(game,"_lastSummary")==null,"New run retains prior result state");
        }
        HighscoreStore.AddRun("ResultCompare",40000,714.2f,0,0,RunMode.Normal);
        HighscoreStore.AddRun("ResultCompare",900000,9000,0,0,RunMode.Hardcore);
        HighscoreStore.AddRun("ResultCompare",950000,9500,0,0,RunMode.Unknown);
        for(int i=0;i<18;i++)HighscoreStore.AddRun("AnotherPlayer",1000000+i,10000+i,0,0,RunMode.Normal);
        var current=SummaryFixture("resultcompare");var task=QueueResult(current);Expect(ReferenceEquals(task,QueueResult(current)),"Same run queues duplicate writes");WaitRunWrites();
        var outcome=Get(task,"Result");
        Expect((bool)Get(outcome,"Saved") && (bool)Get(outcome,"NewScoreRecord") && (bool)Get(outcome,"NewDistanceRecord"),"Personal record incorrectly uses other players/modes/global top 12/current run");
        Expect((int)Get(outcome,"PreviousScore")==40000 && (float)Get(outcome,"PreviousMeters")==714.2f,"Record comparison does not use prior run");
        int records=HighscoreStore.LoadAll().Count;QueueResult(current,true);WaitRunWrites();Expect(HighscoreStore.LoadAll().Count==records,"Retry duplicates archived run");
        var tie=QueueResult(SummaryFixture("ResultCompare"));WaitRunWrites();Expect(!(bool)Get(Get(tie,"Result"),"NewScoreRecord") && !(bool)Get(Get(tie,"Result"),"NewDistanceRecord"),"Tie reported as record");
        var first=QueueResult(SummaryFixture("FirstResult"));WaitRunWrites();Expect(!(bool)Get(Get(first,"Result"),"HasPreviousRun") && (bool)Get(Get(first,"Result"),"NewScoreRecord"),"First-run distinction wrong");
        records=HighscoreStore.LoadAll().Count;var empty=QueueResult(SummaryFixture(meters:0));WaitRunWrites();Expect(!(bool)Get(Get(empty,"Result"),"Eligible") && HighscoreStore.LoadAll().Count==records,"Empty run is archived");
        var blocked=SummaryFixture("FrozenProfile",RunMode.Hardcore);var next=SummaryFixture("NextProfile");
        int uiThread=Thread.CurrentThread.ManagedThreadId,writerThread=uiThread;
        using(var entered=new ManualResetEventSlim())using(var release=new ManualResetEventSlim())
        {
            SetStatic(typeof(HighscoreStore),"RunWriteOverride",new Action<string,string[]>((path,lines)=>
            {writerThread=Thread.CurrentThread.ManagedThreadId;entered.Set();if(!release.Wait(4000))throw new IOException("Test writer timeout");Call(GameType("PlayerProfiles"),"WriteAllLines",path,lines);}));
            try
            {
                var pending=QueueResult(blocked);PumpUntil(()=>entered.IsSet);var second=QueueResult(next);
                var clock=System.Diagnostics.Stopwatch.StartNew();var cached=HighscoreStore.LoadAll();
                Expect(clock.ElapsedMilliseconds<250 && !pending.IsCompleted && !second.IsCompleted,"Pending archive blocks UI or loses write order");
                Expect(cached.Count==records,"Pending archive hides completed history");
                AppSettings.UsePlayer("ChangedWhileSaving");
                using(var scores=new HighscoresForm())
                {
                    ShowTransparentMenu(scores);
                    Expect((bool)Get(scores,"_archivePending") && !((Button)Get(scores,"_btnReset")).Enabled,"Pending archive allows blocking score edits");
                    release.Set();PumpUntil(()=>!(bool)Get(scores,"_archivePending"));
                    Expect(((IList)Get(scores,"_all")).Count==records+2,"Open leaderboard does not refresh completed runs");
                }
                release.Reset();entered.Reset();
                var closing=QueueResult(SummaryFixture("ClosingProfile"));PumpUntil(()=>entered.IsSet);
                using(var launcher=new LauncherForm())
                {
                    ShowTransparentMenu(launcher);launcher.Close();Expect(!launcher.IsDisposed && !launcher.Enabled,"Launcher exits while archive is pending");
                    release.Set();PumpUntil(()=>launcher.IsDisposed);
                }
                WaitRunWrites();Expect(writerThread!=uiThread,"Archive writes run on UI thread");
                var saved=HighscoreStore.LoadAll();
                Expect(saved.Count==records+3 && saved.Any(e=>e.Name=="FrozenProfile"&&e.Mode==RunMode.Hardcore) && saved.Any(e=>e.Name=="NextProfile"),"Queued runs merge or follow changed profile/mode");
            }
            finally{release.Set();WaitRunWrites();SetStatic(typeof(HighscoreStore),"RunWriteOverride",null);}
        }
        var failure=SummaryFixture("FailedResult");records=HighscoreStore.LoadAll().Count;
        SetStatic(typeof(HighscoreStore),"RunWriteOverride",new Action<string,string[]>((_,__)=>{throw new IOException("Expected isolated failure");}));
        try
        {
            var failed=QueueResult(failure);WaitRunWrites();Expect(!(bool)Get(Get(failed,"Result"),"Saved") && HighscoreStore.LoadAll().Count==records,"Failed archive reports success");
            using(var form=ResultForm(failure,false))
            {ShowTransparentMenu(form);Call(form,"SetRecordResult",Get(failed,"Result"));Expect(MenuControl(form,"resultRetrySave").Visible,"Failed archive has no retry action");}
        }
        finally{SetStatic(typeof(HighscoreStore),"RunWriteOverride",null);}
        QueueResult(failure,true);WaitRunWrites();Expect(HighscoreStore.LoadAll().Count==records+1,"Retry loses failed run");
        var ambiguous=SummaryFixture("AmbiguousWrite");
        SetStatic(typeof(HighscoreStore),"RunWriteOverride",new Action<string,string[]>((path,lines)=>
        {Call(GameType("PlayerProfiles"),"WriteAllLines",path,lines);throw new IOException("Expected failure after replacement");}));
        try{QueueResult(ambiguous);WaitRunWrites();}
        finally{SetStatic(typeof(HighscoreStore),"RunWriteOverride",null);}
        QueueResult(ambiguous,true);WaitRunWrites();Expect(HighscoreStore.LoadAll().Count(e=>e.Name=="AmbiguousWrite")==1,"Retry after committed write appends a duplicate");
        string root=(string)Get(GameType("GameStorage"),"RootOverride");
        try
        {
            SetStatic(GameType("GameStorage"),"RootOverride",Path.Combine(root,"FrozenArchive"));
            QueueResult(SummaryFixture("CapturedRoot"));SetStatic(GameType("GameStorage"),"RootOverride",root);WaitRunWrites();
            Expect(File.ReadAllText(Path.Combine(root,"FrozenArchive","JUMP_and_RUN","highscores.txt")).Contains("CapturedRoot"),"Archive worker follows changed storage root");
            Expect(!HighscoreStore.LoadAll().Any(e=>e.Name=="CapturedRoot"),"Archive root leaks into another profile store");
        }
        finally{SetStatic(GameType("GameStorage"),"RootOverride",root);}
        Console.WriteLine("PASS: five actual coin sources, checkpoint conservation, immutable snapshot, popup-independent milestones, per-profile/mode records, ties/first/empty runs, async ordered writes, nonblocking cache, safe launcher close and retry");
    }

    static Color PortraitAverage(Bitmap bitmap)
    {
        int count=0;long red=0,green=0,blue=0;
        for(int y=0;y<bitmap.Height;y+=3)for(int x=0;x<bitmap.Width;x+=3)
        {
            Color pixel=bitmap.GetPixel(x,y);if(pixel.A<200)continue;
            count++;red+=pixel.R;green+=pixel.G;blue+=pixel.B;
        }
        Expect(count>100,"Portrait is missing or clipped");
        return Color.FromArgb((int)(red/count),(int)(green/count),(int)(blue/count));
    }

    static void TestResultCharacter(string output)
    {
        Expect(AppSettings.UsePlayer("CharacterPreview"),"Cannot select isolated portrait profile");AppSettings.AutoRun=false;
        string oldSkin=AppSettings.EquippedSkinId;
        try
        {
            foreach(string skin in new[]{"skin_default","skin_neon_red","skin_arcade_gold","skin_shadow_black"})
            {
                AppSettings.GrantItem(skin);Call(typeof(AppSettings),"EquipItem",skin,Enum.Parse(GameType("ShopItemType"),"Skin"));
                using(var game=Seeded(183))
                {
                    Call(game,"CreateLevel");Call(game,"ApplyCosmeticsFromSettings");Call(game,"CaptureRunSummary");var summary=Get(game,"_lastSummary");
                    int color=((Color)Get(Call(GameType("ShopCatalog"),"Get",skin),"Primary")).ToArgb();
                    Expect((int)Get(summary,"SkinArgb")==color,"Result does not capture equipped skin: "+skin);
                    Color expected;
                    using(var reference=new Bitmap(512,512))using(var graphics=Graphics.FromImage(reference))
                    using(var tint=(System.Drawing.Imaging.ImageAttributes)Call(GameType("GameArt"),"CreateTint",Color.FromArgb(color)))
                    {
                        Call(GameType("GameArt"),"DrawRunnerPreview",graphics,new RectangleF(0,0,512,512),4,tint);
                        expected=PortraitAverage(reference);
                    }
                    var displayed=SummaryFixture(skinArgb:color);
                    using(var form=ResultForm(displayed,false))
                    {
                        ShowTransparentMenu(form);Call(form,"SetRecordResult",RecordResult(displayed));Call(form,"FinishIntro");
                        foreach(Size size in new[]{new Size(700,540),new Size(820,610),new Size(1000,760),new Size(1280,720),new Size(1920,1080)})
                        {
                            form.ClientSize=size;
                            var hero=(Rectangle)Get(form,"_heroRect");var canvas=(Rectangle)Get(form,"_characterRect");var robot=(Rectangle)Get(form,"_robotRect");
                            var orbit=(RectangleF)Get(form,"_characterOrbit");var platform=(RectangleF)Get(form,"_platformSurface");
                            Expect(hero.Contains(canvas) && canvas.Contains(robot),"Portrait clips its stage at "+size);
                            Expect(Math.Abs(robot.Left+robot.Width*.5f-(orbit.Left+orbit.Width*.5f))<.01f,"Robot and orbit centers differ");
                            Expect(Math.Abs(robot.Left+robot.Width*.5f-(platform.Left+platform.Width*.5f))<.01f,"Robot and platform centers differ");
                            Expect(platform.Bottom+6<hero.Bottom && platform.Left>=hero.Left+hero.Width*.68f && platform.Right<=hero.Right,"Platform overflows stage");
                            Expect(robot.Bottom>platform.Top && robot.Bottom<platform.Bottom,"Feet do not contact platform");
                            var portrait=(Bitmap)Get(form,"_portrait");
                            Expect(portrait.Size==canvas.Size,"Portrait is rescaled during rendering");
                            var source=((Rectangle[])Get(GameType("GameArt"),"Frames"))[4];
                            Expect(Math.Abs(robot.Width/(float)robot.Height-source.Width/(float)source.Height)<.01f,"Robot proportions are distorted");
                            Color actual=PortraitAverage(portrait);
                            Expect(Math.Abs(actual.R-expected.R)<8 && Math.Abs(actual.G-expected.G)<8 && Math.Abs(actual.B-expected.B)<8,"Portrait differs from equipped in-game tint: "+skin);
                            string suffix=skin.Replace("skin_","")+"-"+size.Width;
                            CaptureMenu(form,Path.Combine(output,"character-"+suffix+".png"));
                            var cached=Get(form,"_portrait");Call(form,"PrepareArt");Expect(ReferenceEquals(cached,Get(form,"_portrait")),"Portrait cache rebuilt at unchanged size");
                            if(skin=="skin_default" && size.Width==1920)
                            {
                                using(var target=new Bitmap(size.Width,size.Height))using(var graphics=Graphics.FromImage(target))
                                {
                                    var samples=new double[120];
                                    for(int i=0;i<samples.Length;i++){var watch=System.Diagnostics.Stopwatch.StartNew();Call(form,"DrawCharacter",graphics);samples[i]=watch.Elapsed.TotalMilliseconds;}
                                    Array.Sort(samples);
                                    Console.WriteLine("RECORDED: cached character drawing median "+samples[60].ToString("F3",CultureInfo.InvariantCulture)+" ms; p95 "+samples[114].ToString("F3",CultureInfo.InvariantCulture)+" ms (without debugger)");
                                    Expect(ReferenceEquals(cached,Get(form,"_portrait")),"Character animation rebuilds the portrait");
                                }
                            }
                        }
                    }
                }
            }
        }
        finally{AppSettings.EquippedSkinId=oldSkin;}
        Console.WriteLine("PASS: four equipped skins, five window/full-HD sizes, centered undistorted portraits, anchored feet, bounded platform and cache reuse");
    }

    static void TestRunResultMenus(string output)
    {
        TestResultData();
        object result=SummaryFixture("SehrLangerSpieler");
        using(var form=ResultForm(result,false))
        {
            ShowTransparentMenu(form);Call(form,"SetRecordResult",RecordResult(result));Call(form,"FinishIntro");
            foreach(Size size in new[]{new Size(700,540),new Size(820,610),new Size(1000,760),new Size(1280,720),new Size(1920,1080)})
            {
                form.ClientSize=size;CaptureMenu(form,Path.Combine(output,"result-"+size.Width+".png"));
                foreach(var button in MenuControls(form).OfType<Button>().Where(b=>b.Visible))
                {
                    Expect(form.ClientRectangle.Contains(button.Bounds),"Result action outside viewport: "+button.Name);
                    Expect(!string.IsNullOrEmpty(button.AccessibleName),"Result action lacks accessibility label");
                }
                var sections=new[]{"_headerRect","_heroRect","_distanceRect","_coinsRect","_statsRect","_honorsRect","_footerRect"}.Select(n=>(Rectangle)Get(form,n)).ToArray();
                foreach(var rect in sections)Expect(form.ClientRectangle.Contains(rect),"Result section outside viewport: "+rect);
                for(int i=0;i<sections.Length;i++)for(int j=i+1;j<sections.Length;j++)Expect(!sections[i].IntersectsWith(sections[j]),"Result sections overlap");
                Expect(TextRenderer.MeasureText("48.626",(Font)Get(form,"_scoreFont")).Width<sections[1].Width*.68f,"Score clips");
            }
            Expect(form.AcceptButton==MenuControl(form,"resultReplay") && form.CancelButton==MenuControl(form,"resultMenu"),"Death result Enter/Escape defaults are wrong");
            Expect((string)Get(form,"_penaltyText")=="−100 Punkte bereits berücksichtigt","Result loses actual penalty");
            Expect((string)Get(form,"_coinText")=="+300" && (string)Get(form,"_scoreText")=="48.626","Animated totals are wrong");
            Call(MenuControl(form,"resultReplay"),"OnClick",EventArgs.Empty);Expect((bool)Get(form,"Replay"),"Replay button does not request new run");
        }
        using(var form=ResultForm(result,true))
        {
            Expect(form.AcceptButton==MenuControl(form,"resultMenu"),"Pause exit does not default to main menu");
            Call(MenuControl(form,"resultMenu"),"OnClick",EventArgs.Empty);Expect(!(bool)Get(form,"Replay") && form.DialogResult==DialogResult.OK,"Main menu result choice failed");
        }
        using(var form=ResultForm(SummaryFixture(score:int.MaxValue),false))
        {form.ClientSize=new Size(700,540);Call(form,"FinishIntro");CaptureMenu(form,Path.Combine(output,"result-large-score.png"));}
        var empty=SummaryFixture(score:0,meters:0,missions:new string[0],milestones:Array.CreateInstance(GameType("AchievementId"),0),coinSources:new int[5],bonusRoutes:0);
        using(var form=ResultForm(empty,true))
        {
            ShowTransparentMenu(form);Call(form,"FinishIntro");
            Expect(!MenuControl(form,"resultHonors").Visible && ((IList)Get(form,"_honors")).Count==0,"Empty run invents honors");
            Expect((string)Get(form,"_scoreText")=="0" && (string)Get(form,"_coinText")=="+0" && (string)Get(form,"_statusText")=="","Empty run has incorrect values/save error");
            CaptureMenu(form,Path.Combine(output,"result-empty.png"));
        }
        using(var form=ResultForm(result,false))
        using(var bitmap=new Bitmap(1920,1080))
        {
            form.ClientSize=bitmap.Size;ShowTransparentMenu(form);Call(form,"FinishIntro");
            var cached=Get(form,"_backdrop");var samples=new double[80];
            for(int i=0;i<samples.Length;i++){var watch=System.Diagnostics.Stopwatch.StartNew();form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));samples[i]=watch.Elapsed.TotalMilliseconds;}
            Array.Sort(samples);Expect(ReferenceEquals(cached,Get(form,"_backdrop")),"Steady result rendering rebuilds environment assets");
            File.WriteAllText(Path.Combine(output,"result-render-timings.txt"),"Full-HD native result DrawToBitmap: median "+samples[40].ToString("F2",CultureInfo.InvariantCulture)+" ms; p95 "+samples[76].ToString("F2",CultureInfo.InvariantCulture)+" ms. Diagnostic, without F5 debugger.");
        }
        Console.WriteLine("PASS: graphical result at five sizes, disjoint sections, accessible actions, animated totals, penalty, replay/menu defaults and large-score rendering");
        TestResultDetailsFlow(output);
    }

    static void TestResultDetailsFlow(string output)
    {
        Expect(AppSettings.UsePlayer("ResultPreview"),"Cannot select native result profile");
        AppSettings.AutoRun=false;AppSettings.Fullscreen=true;AppSettings.StartMaximized=false;
        GamepadState pad=default(GamepadState);Form1 running=null;object summary=null;int bank=AppSettings.TotalCoins,resultFonts=0;
        SetStatic(GameType("GamepadDevice"),"ReadOverride",new Func<GamepadState>(()=>pad));
        SetStatic(GameType("GameWindowHooks"),"BeforeShow",new Action<Form>(form=>{form.Opacity=0;form.ShowInTaskbar=false;}));
        try
        {
            using(var driver=new NativeFlowDriver())using(var root=new LauncherForm())
            {
                driver.ExpectWindow("LauncherForm",form=>ClickMenu(form,"play"));
                driver.ExpectWindow("Form1",form=>
                {
                    running=(Form1)form;Call(running,"PauseGameLoop");
                    Set(running,"farthestX",(float)Get(running,"runStartX")+842.6f*50);
                    Set(running,"_mainPathCoins",62);Set(running,"_bonusPathCoins",108);Set(running,"_bonusCompletionCoins",80);Set(running,"_eventCoins",20);
                    Set(running,"coinsCollected",270);Set(running,"_bestCoinCombo",24);Set(running,"checkpointsReached",3);Set(running,"_eventsSurvivedThisRun",1);Set(running,"_bonusRoutesFinished",1);
                    var missions=List(running,"_runMissions");
                    for(int i=0;i<2;i++){Set(missions[i],"RewardCoins",15);Call(running,"CompleteRunMission",missions[i]);}
                    Set(missions[2],"Failed",true);
                    Set(running,"_bonusScore",30000);Set(running,"_activeCheckpointId",-1);Set(running,"playerY",running.ClientSize.Height-40f);Set(running,"invulnTimer",0f);
                    Call(running,"AdvanceGameFrame",1f/60f);Set(running,"_gameHasFocus",true);Call(running,"Timer_Tick",running,EventArgs.Empty);
                });
                driver.ExpectWindow("RunResultsForm",form=>
                {
                    WaitRunWrites();PumpUntil(()=>(float)Get(form,"_intro")>=1f);
                    summary=Get(running,"_lastSummary");Expect(ReferenceEquals(summary,Get(form,"_result")),"Native screen does not use frozen gameplay result");
                    Expect(form.FormBorderStyle==FormBorderStyle.None && form.Bounds==Screen.FromControl(running).Bounds,"Result does not cover fullscreen monitor");
                    CaptureMenu(form,Path.Combine(output,"result-native-fullscreen.png"));
                    resultFonts=((IList)typeof(GameMenuForm).GetField("_menuFonts",Flags).GetValue(form)).Count;
                    ClickMenu(form,"resultCoinDetails");
                });
                driver.ExpectWindow("DetailsForm",form=>
                {
                    var list=(ListView)Get(form,"list");Expect(list.Items.Count==5,"Coin details omit a source");
                    int sum=list.Items.Cast<ListViewItem>().Sum(row=>int.Parse(row.SubItems[1].Text));Expect(sum==300 && sum==(int)Get(summary,"Coins"),"Native coin details do not reconcile");
                    CaptureMenu(form,Path.Combine(output,"result-native-coins.png"));
                    pad=new GamepadState{Connected=true};PollMenuPad(form);pad.Buttons=0x1000;PollMenuPad(form);Expect(form.Visible,"Controller A closes read-only result details");
                    pad.Buttons=0;PollMenuPad(form);pad.Buttons=0x0002;PollMenuPad(form);Expect(list.SelectedIndices[0]==1,"Controller cannot navigate coin sources");
                    pad.Buttons=0;PollMenuPad(form);pad.Buttons=0x2000;PollMenuPad(form);
                });
                driver.ExpectWindow("RunResultsForm",form=>
                {
                    Expect(((IList)typeof(GameMenuForm).GetField("_menuFonts",Flags).GetValue(form)).Count==resultFonts,"Opening coin details retains extra fonts in the result window");
                    pad=default(GamepadState);ClickMenu(form,"resultHonors");
                });
                driver.ExpectWindow("DetailsForm",form=>
                {
                    var list=(ListView)Get(form,"list");Expect(list.Items.Count>=((IList)Get(summary,"NewMilestones")).Count+2,"Honor detail loses missions/milestones");
                    CaptureMenu(form,Path.Combine(output,"result-native-honors.png"));
                    Expect(!PreprocessKey(form,Keys.Enter,false) || form.Visible,"Enter closes a read-only honor list");
                    ClickMenu(form,"resultDetailsBack");
                });
                driver.ExpectWindow("RunResultsForm",form=>ClickMenu(form,"resultCoinDetails"));
                driver.ExpectWindow("DetailsForm",form=>
                {
                    var total=MenuControls(form).OfType<Label>().Single(label=>Equals(label.Tag,"resultNumber"));
                    Expect(((Font)Get(total,"FittedFont")).Height>0 && total.Text=="300","Reopening details uses disposed fonts or changed rewards");
                    MenuControl(form,"resultDetailsBack").Focus();Expect(PreprocessKey(form,Keys.Enter,false),"Keyboard cannot leave result details");
                });
                driver.ExpectWindow("RunResultsForm",form=>
                {
                    Expect(ReferenceEquals(summary,Get(running,"_lastSummary")) && (int)Get(summary,"Coins")==300,"Details mutate result snapshot");
                    pad=new GamepadState{Connected=true};PollMenuPad(form);MenuControl(form,"resultReplay").Focus();pad.Buttons=0x1000;PollMenuPad(form);
                });
                driver.ExpectWindow("Form1",form=>
                {
                    Expect((int)Get(running,"coinsCollected")==0 && (int)Get(running,"_missionCoins")==0 && Get(running,"_lastSummary")==null,"Native replay retains result ledger");
                    Call(running,"PollGamepadInput");Expect((float)Get(running,"jumpBufferTimer")==0,"Held result A becomes a gameplay jump");pad.Buttons=0;
                    NativeFlowKey(running,Keys.Escape);
                });
                driver.ExpectWindow("PauseMenuForm",form=>ClickMenu(form,"pauseExitToMenu"));
                driver.ExpectWindow("RunResultsForm",form=>ClickMenu(form,"resultMenu"));
                driver.ExpectWindow("LauncherForm",form=>form.Close());
                root.ShowDialog();driver.Verify();Expect(driver.Completed==13,"Native result/detail flow missed a transition");
            }
            Expect(AppSettings.TotalCoins==bank+30,"Opening results/details reissues rewards");
        }
        finally
        {
            SetStatic(GameType("GameWindowHooks"),"BeforeShow",null);SetStatic(GameType("GamepadDevice"),"ReadOverride",new Func<GamepadState>(()=>default(GamepadState)));
            AppSettings.Fullscreen=false;AppSettings.AutoRun=false;
        }
        Console.WriteLine("PASS: actual fullscreen gameplay result, five-source detail reconciliation, complete honors, keyboard/controller details, replay and no repeated rewards; isolated representative fixture screenshots");
    }

    static void TestRunResultFlow()
    {
        Expect(AppSettings.UsePlayer("ResultFlow"),"Cannot select result flow profile");AppSettings.AutoRun=false;
        int records=HighscoreStore.LoadAll().Count;float lifetime=PlayerStatsStore.Get(AppSettings.PlayerName).MetersLifetime;
        using(var game=Seeded(923))
        {
            Call(game,"CreateLevel");Set(game,"_gameStarted",true);Set(game,"_gameHasFocus",false);
            Set(game,"farthestX",(float)Get(game,"runStartX")+20*50f);Set(game,"_bonusScore",550);Set(game,"coinsCollected",7);Set(game,"_mainPathCoins",7);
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
                Call(game,"RecordRunIfMeaningful");WaitRunWrites();Expect(HighscoreStore.LoadAll().Count==records+1,"Result/close records the same run twice");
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
            WaitRunWrites();
            Expect(choices==2 && HighscoreStore.LoadAll().Count==records+2,"Menu exit loses run or duplicates final record");
        }
        using(var game=Seeded(924))
        {
            Call(game,"CreateLevel");Set(game,"farthestX",(float)Get(game,"runStartX")+4*50f);Call(game,"RestartRun");
            WaitRunWrites();
            Expect(HighscoreStore.LoadAll().Count==records+3 && (int)Get(game,"score")==0,"Quick restart loses previous record");
            Expect(!(bool)Get(game,"_runResultPending"),"Quick restart opens an unwanted result window");
        }
        Console.WriteLine("PASS: fatal physics step freezes result, blocked run input/focus, one record per run, actual death penalty, clean replay, checkpoint respawn, menu exit and quick restart");
    }
}
