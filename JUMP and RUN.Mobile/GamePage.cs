using System.Diagnostics;
using JUMP_and_RUN;
using Microsoft.Maui.Graphics;
using Rect=System.Drawing.RectangleF;
namespace JumpRun.Mobile;

internal enum GameScreen {Loading,Main,Run,Pause,Settings,Shop,Scores,Milestones,Result,Details}
internal sealed partial class GamePage : ContentPage,IDrawable
{
    private static readonly Color Ink=Color.FromArgb("#080C16"),Card=Color.FromArgb("#132033"),Accent=Color.FromArgb("#46E1EB"),Muted=Color.FromArgb("#AFC4D8"),Gold=Color.FromArgb("#FFCC66");
    private readonly Assets assets=new();
    private readonly GraphicsView surface;
    private readonly Border panel;
    private readonly IDispatcherTimer timer;
    private readonly Stopwatch frameClock=new(),introClock=new();
    private readonly TouchInput touch=new();
    private readonly List<Button> actions=new();
    private readonly List<Action> commands=new();
    private readonly HashSet<string> controllerKeys=new(),blockedKeys=new();
    private readonly WorldRenderer renderer;
    private Form1 world;
    private GameScreen screen=GameScreen.Loading,returnScreen=GameScreen.Main;
    private RunSummary result;
    private RunRecordResult record;
    private Action detailReturn;
    private string[] resultStats;
    private bool ready,loaded,background,preferMenu,resultIntroDone,storageReady;
    private float scale=1,logicalWidth=900,axis;
    private float hudTime;
    private int selection,shopType;
    private string hud="",resultScore="0",resultCoins="+0";
    private double lastMenuAxis;
    internal bool Running=>screen==GameScreen.Run && !background;
    internal GamePage()
    {
        BackgroundColor=Ink;SafeAreaEdges=SafeAreaEdges.All;NativeInput.Page=this;
        renderer=new WorldRenderer(assets);surface=new GraphicsView {Drawable=this,BackgroundColor=Ink};
        surface.HandlerChanged+=(_,__)=>NativeInput.Surface=surface.Handler?.PlatformView;
        surface.SizeChanged+=(_,__)=>{LayoutGame();surface.Invalidate();};
        panel=new Border {StrokeThickness=0,BackgroundColor=Colors.Transparent,Padding=12};
        var root=new Grid();root.Children.Add(surface);root.Children.Add(panel);Content=root;
        timer=Dispatcher.CreateTimer();timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=Tick;
        touch.Pressed+=action=>{if(action==TouchAction.Dash)world?.Dash();else if(action==TouchAction.Pause)Pause();};
        Loaded+=async (_,__)=>{if(loaded)return;loaded=true;await Initialize();};
        SetPanel("JUMP AND RUN",new Label {Text="Grafiken und Spielstände werden geladen …",TextColor=Muted});
    }
    private async Task Initialize()
    {
        try
        {
            GameStorage.RootOverride=FileSystem.AppDataDirectory;
#if DEBUG
            if(NativeInput.TestStorage!=null)GameStorage.RootOverride=NativeInput.TestStorage;
#endif
            AppSettings.Load();
            storageReady=true;
            await Task.WhenAll(assets.Load(),NativeAudio.Initialize());
            ready=true;timer.Start();MainMenu();
#if ANDROID && DEBUG
            if(NativeInput.PlaytestRequested)_ = RunDevicePlaytest((MainActivity)Platform.CurrentActivity);
#endif
        }
        catch(Exception error)
        {SetPanel("Start nicht möglich",new Label {Text=error.Message,TextColor=Gold});}
    }
    private void LayoutGame()
    {
        float w=(float)surface.Width,h=(float)surface.Height;if(w<=0||h<=0)return;
        float controls=Math.Clamp(h*.23f,68,94);scale=Math.Max(.1f,(h-controls)/500f);logicalWidth=w/scale;
        world?.Resize(logicalWidth);
        float size=Math.Min(66,controls-10),y=h-controls+(controls-size)/2;
        touch.LeftArea=new Rect(14,y,size,size);touch.RightArea=new Rect(24+size,y,size,size);
        touch.JumpArea=new Rect(w-size-14,y,size,size);touch.DashArea=new Rect(w-size*2-24,y,size,size);
        touch.PauseArea=new Rect(w-59,4,50,35);
    }
    private void Tick(object sender,EventArgs e)
    {
        if(background)return;
        SaveDebounce.Pump();
        if(Running)
        {
            float dt=(float)frameClock.Elapsed.TotalSeconds;frameClock.Restart();
            world.Step(dt);hudTime-=dt;
            if(hudTime<=0){hudTime=.1f;hud=$"{world.Score:N0}  ·  {world.Meters:N1} m   ● {world.Coins}";}
            if(world.Ended){_ = ShowResult(false);return;}
            surface.Invalidate();
        }
        else if(screen==GameScreen.Result && result!=null && !resultIntroDone)
        {
            double t=Math.Min(1,introClock.Elapsed.TotalMilliseconds/680),ease=1-Math.Pow(1-t,3);
            resultScore=((int)(result.Score*ease)).ToString("N0");resultCoins="+"+((int)(result.Coins*ease)).ToString("N0");resultIntroDone=t>=1;surface.Invalidate();
        }
        else timer.Interval=TimeSpan.FromSeconds(1);
    }
    private void ResetInput()
    {
        touch.Clear();world?.ClearInput();axis=0;
        foreach(string key in controllerKeys)blockedKeys.Add(key);
    }
    internal void Contact(long id,float x,float y,TouchPhase phase)
    {
        if(!Running)return;touch.Process(id,x,y,phase);if(Running)ApplyInput();
    }
    private void ApplyInput()
    {world?.Move(touch.Left||axis<-.22f||controllerKeys.Contains("Left"),touch.Right||axis>.22f||controllerKeys.Contains("Right"));world?.Jump(touch.Jump||controllerKeys.Contains("Jump")&&!blockedKeys.Contains("Jump"));}
    internal void ControllerAxis(float value)
    {
        if(Running){axis=value;ApplyInput();return;}
        if(Math.Abs(value)>.5 && Math.Abs(lastMenuAxis)<.5 && actions.Count>0)
        {selection=(selection+(value>0?1:actions.Count-1))%actions.Count;actions[selection].Focus();}
        lastMenuAxis=value;
    }
    internal void ControllerKey(string key,bool down)
    {
        bool previous=controllerKeys.Contains(key);
        if(down)controllerKeys.Add(key);else{controllerKeys.Remove(key);blockedKeys.Remove(key);}
        if(down==previous)return;
        if(Running)
        {
            if(down&&!blockedKeys.Contains(key))
            {if(key=="Dash")world.Dash();else if(key=="Pause"||key=="Back"){Pause();return;}}
            ApplyInput();
        }
        else if(down&&!blockedKeys.Contains(key))
        {if(key=="Back"||key=="Pause")Back();else if(key=="Jump"&&commands.Count>0)commands[Math.Clamp(selection,0,commands.Count-1)]();}
    }
    internal void TrackController(string key,bool down)
    {if(down)controllerKeys.Add(key);else{controllerKeys.Remove(key);blockedKeys.Remove(key);}}
    private void BeginRun()
    {
        if(!ready)return;world?.Dispose();world=new Form1();assets.Runner(world.SkinArgb);ResetInput();
        screen=GameScreen.Run;panel.IsVisible=false;LayoutGame();frameClock.Restart();timer.Interval=TimeSpan.FromSeconds(1d/60);timer.Start();DeviceDisplay.KeepScreenOn=true;
    }
    private void Resume()
    {
        ResetInput();screen=GameScreen.Run;panel.IsVisible=false;frameClock.Restart();timer.Interval=TimeSpan.FromSeconds(1d/60);timer.Start();DeviceDisplay.KeepScreenOn=true;surface.Invalidate();
    }
    private void Pause()
    {
        if(!Running)return;ResetInput();screen=GameScreen.Pause;frameClock.Stop();timer.Interval=TimeSpan.FromSeconds(1);DeviceDisplay.KeepScreenOn=false;NativeAudio.Suspend();
        ResetActions();var stack=Stack();stack.Add(ActionButton("Weiter",Resume,true));stack.Add(ActionButton("Missionen",()=>Details("DEINE MISSIONEN",world.MissionDescriptions(),PausePanel)));
        stack.Add(ActionButton("Einstellungen",()=>{returnScreen=GameScreen.Pause;Settings();}));stack.Add(ActionButton("Run beenden",()=>_ = ShowResult(true)));
        SetPanel("PAUSE",stack,$"{world.Meters:N1} m · {world.Score:N0} Punkte");surface.Invalidate();
    }
    private void PausePanel(){screen=GameScreen.Run;Pause();}
    internal void Suspend()
    {
        if(Running)Pause();background=true;ResetInput();timer.Stop();DeviceDisplay.KeepScreenOn=false;
        NativeAudio.Suspend();_ = Flush();
    }
    internal void Restored(){background=false;frameClock.Restart();SaveDebounce.Pump();timer.Start();surface.Invalidate();}
    private async Task Flush()
    {
        if(!storageReady)return;
        try{SaveDebounce.Pump(true);await HighscoreStore.FlushPendingRunsAsync();await Task.Run(()=>{BackgroundFileWriter.Flush();AchievementStore.Flush();});}
        catch{ }
    }
    internal void Back()
    {
        if(Running){Pause();return;}
        if(screen==GameScreen.Pause){Resume();return;}
        if(screen==GameScreen.Result){MainMenu();return;}
        if(screen==GameScreen.Details){detailReturn?.Invoke();return;}
        if(returnScreen==GameScreen.Pause){PausePanel();return;}
        MainMenu();
    }
    protected override bool OnBackButtonPressed(){if(screen==GameScreen.Main)return base.OnBackButtonPressed();Back();return true;}
    private async Task ShowResult(bool menu)
    {
        if(screen==GameScreen.Result || world==null)return;
        ResetInput();DeviceDisplay.KeepScreenOn=false;preferMenu=menu;result=world.Finish();record=null;screen=GameScreen.Result;
        resultStats=new[]{result.Checkpoints.ToString(),result.EventsSurvived.ToString(),result.MissionsCompleted+"/"+result.MissionsTotal,result.BestCombo.ToString(),result.Deaths.ToString()};
        resultScore="0";resultCoins="+0";resultIntroDone=false;introClock.Restart();BuildResult();timer.Interval=TimeSpan.FromSeconds(1d/60);timer.Start();
        var frozen=result;var pending=world.RecordTask;
        if(pending!=null){var completed=await pending;if(screen==GameScreen.Result && ReferenceEquals(result,frozen)){record=completed;BuildResult();surface.Invalidate();}}
    }
    private void FinishIntro(){if(result==null)return;resultIntroDone=true;resultScore=result.Score.ToString("N0");resultCoins="+"+result.Coins.ToString("N0");introClock.Stop();}
    private void BuildResult()
    {
        screen=GameScreen.Result;actions.Clear();commands.Clear();selection=0;panel.IsVisible=true;panel.BackgroundColor=Colors.Transparent;
        var buttons=Stack();buttons.WidthRequest=236;buttons.VerticalOptions=LayoutOptions.Center;buttons.HorizontalOptions=LayoutOptions.End;
        buttons.Add(Text(result.PlayerName+" · "+(result.Mode==RunMode.Hardcore?"Hardcore":"Normal"),14,Muted));
        buttons.Add(ActionButton("Erneut spielen",()=>{FinishIntro();BeginRun();},!preferMenu));buttons.Add(ActionButton("Hauptmenü",()=>{FinishIntro();MainMenu();},preferMenu));
        buttons.Add(ActionButton("Münzdetails",CoinDetails));buttons.Add(ActionButton("Erfolge & Missionen",HonorDetails));
        if(record!=null&&!record.Saved)
            buttons.Add(ActionButton("Speichern wiederholen",async ()=>{record=await HighscoreStore.RecordRunAsync(result,true);if(screen==GameScreen.Result)BuildResult();}));
        panel.Content=buttons;surface.Invalidate();
    }
    private void CoinDetails()
    {
        FinishIntro();var c=result.CoinBreakdown;
        Details("DEINE MÜNZBILANZ",new[]{"Hauptweg: "+c.MainPath,"Bonuswege: "+c.BonusPath,"Abschlussbelohnungen: "+c.BonusCompletion,"Events: "+c.Events,"Missionen: "+c.Missions,"Insgesamt verdient: "+c.Total},BuildResult);
    }
    private void HonorDetails()
    {
        FinishIntro();var lines=result.NewMilestones.Select(id=>"★ "+AchievementStore.TitleOf(id)).Concat(result.CompletedMissions.Select(m=>"✓ "+m)).ToList();
        if(record?.NewScoreRecord==true)lines.Add("★ Persönlicher Score-Rekord");if(record?.NewDistanceRecord==true)lines.Add("★ Persönliche Bestdistanz");
        if(lines.Count==0)lines.Add("In diesem Run wurden keine neuen Erfolge freigeschaltet.");Details("DEINE ERFOLGE",lines,BuildResult);
    }
    private void Details(string title,IEnumerable<string> lines,Action back)
    {
        screen=GameScreen.Details;detailReturn=back;ResetActions();var stack=Stack();foreach(string line in lines)stack.Add(Text(line,16,Colors.White));
        SetPanel(title,new ScrollView {Content=stack});var button=ActionButton("Zurück",back,true);((Grid)panel.Content).Add(button,1,0);surface.Invalidate();
    }
    private static VerticalStackLayout Stack()=>new VerticalStackLayout {Spacing=8};
    private static Label Text(string text,double size,Color color)=>new Label {Text=text,FontSize=size,TextColor=color,VerticalTextAlignment=TextAlignment.Center};
    private Button ActionButton(string text,Action action,bool primary=false)
    {
        var button=new Button {Text=text,HeightRequest=46,MinimumHeightRequest=46,CornerRadius=9,FontSize=14,FontAttributes=FontAttributes.Bold,BackgroundColor=primary?Color.FromArgb("#087D91"):Card,TextColor=Colors.White,BorderColor=primary?Accent:Color.FromArgb("#37536E"),BorderWidth=1};
        SemanticProperties.SetDescription(button,text);button.Clicked+=(_,__)=>action();actions.Add(button);commands.Add(action);return button;
    }
    private void SetPanel(string title,View body,string subtitle="")
    {
        selection=0;panel.IsVisible=true;panel.BackgroundColor=Ink.WithAlpha(.95f);
        var grid=new Grid {ColumnDefinitions=new ColumnDefinitionCollection {new ColumnDefinition(GridLength.Star),new ColumnDefinition(140)},RowDefinitions=new RowDefinitionCollection {new RowDefinition(52),new RowDefinition(GridLength.Star)},ColumnSpacing=12};
        var heading=Stack();heading.Spacing=0;heading.Add(Text(title,23,Accent));if(subtitle.Length>0)heading.Add(Text(subtitle,12,Muted));grid.Add(heading,0,0);grid.Add(body,0,1);Grid.SetColumnSpan(body,2);panel.Content=grid;
    }
    private void ResetActions(){actions.Clear();commands.Clear();selection=0;}
}
