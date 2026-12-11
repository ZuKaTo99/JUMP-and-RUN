using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed partial class RunResultsForm : GameMenuForm
    {
        internal bool Replay {get;private set;}
        private static readonly CultureInfo De=CultureInfo.GetCultureInfo("de-DE");
        private readonly RunSummary _result;
        private readonly bool _fullscreen;
        private RunRecordResult _record;
        private Task<RunRecordResult> _recordTask;
        private readonly Timer _animation = new Timer { Interval = 16 };
        private readonly Stopwatch _watch = new Stopwatch();
        private readonly List<Honor> _honors = new List<Honor>();
        private readonly ResultButton _menu, _replay, _coinDetails, _allHonors, _retrySave;
        private readonly HonorButton[] _honorButtons = new HonorButton[3];
        private Rectangle _headerRect, _heroRect, _distanceRect, _coinsRect, _statsRect, _honorsRect, _footerRect;
        private float _intro;
        private bool _introFinished;
        private string _scoreText, _coinText, _distanceText, _penaltyText, _statusText = "";
        private readonly string[] _statTexts;
        private Font _scoreFont;
        private readonly Font[] _totalFonts;
        private readonly Font _headingFont, _scoreLarge, _scoreMedium, _scoreSmall, _metricFont, _metricSmall, _statFont, _statSmall, _labelFont, _smallFont, _badgeFont;
        private readonly string _playerModeText;
        private string _distanceRecordText = "";
        internal event EventHandler RetryRecord;

        internal RunResultsForm(RunSummary result, bool preferMenu, bool fullscreen = false, Task<RunRecordResult> recordTask = null)
        {
            _result = result ?? throw new ArgumentNullException(nameof(result)); _recordTask = recordTask; _fullscreen=fullscreen;
            _headingFont = MenuFont(23,FontStyle.Bold); _scoreLarge = MenuFont(77,FontStyle.Bold);
            _scoreMedium = MenuFont(58,FontStyle.Bold); _scoreSmall = MenuFont(39,FontStyle.Bold);
            _metricFont = MenuFont(24,FontStyle.Bold); _metricSmall = MenuFont(20,FontStyle.Bold);
            _statFont = MenuFont(23,FontStyle.Bold); _statSmall = MenuFont(18,FontStyle.Bold);
            _labelFont = MenuFont(10,FontStyle.Bold); _smallFont = MenuFont(9); _badgeFont = MenuFont(11,FontStyle.Bold);
            _totalFonts=new[]{MenuFont(25,FontStyle.Bold),MenuFont(21,FontStyle.Bold),MenuFont(17,FontStyle.Bold),MenuFont(12,FontStyle.Bold)};
            _scoreText = "0"; _coinText = "+0";
            _distanceText = result.Meters >= 10000 ? (result.Meters/1000).ToString("N2",De)+" km" : result.Meters.ToString("N1",De)+" m";
            _penaltyText = result.DeathPenaltyTotal == 0 ? "" : "−"+result.DeathPenaltyTotal.ToString("N0",De)+" Punkte bereits berücksichtigt";
            _playerModeText = result.PlayerName+"  ·  "+(result.Mode==RunMode.Hardcore?"HARDCORE":"NORMAL");
            _statTexts = new[]{result.Checkpoints.ToString(De),result.EventsSurvived.ToString(De),
                result.MissionsCompleted+" / "+result.MissionsTotal,result.BestCombo.ToString(De),result.Deaths.ToString(De)};
            Text = "Dein Run"; ClientSize = new Size(1000,760); MinimumSize = SizeFromClientSize(new Size(700,540));
            StartPosition = FormStartPosition.CenterParent; MinimizeBox = false;
            _menu = ActionButton("Zum Hauptmenü","resultMenu",preferMenu,6);
            _replay = ActionButton("Erneut spielen","resultReplay",!preferMenu,7);
            _coinDetails = ActionButton("Münzdetails","resultCoinDetails",false,8,true);
            _allHonors = ActionButton("Alle Erfolge","resultHonors",false,9,true);
            _retrySave = ActionButton("Erneut speichern","resultRetrySave",false,7,true); _retrySave.Visible = false;
            _menu.Click += (_,__) => Choose(false); _replay.Click += (_,__) => Choose(true);
            _coinDetails.Click += (_,__) => ShowDetails(true,0); _allHonors.Click += (_,__) => ShowDetails(false,0);
            _retrySave.Click += (_,__) => { _retrySave.Enabled=false; RetryRecord?.Invoke(this,EventArgs.Empty); };
            for(int i=0;i<_honorButtons.Length;i++)
            {
                int index=i;
                _honorButtons[i] = new HonorButton {Name="resultHonor"+i,Font=_labelFont,SmallFont=_smallFont};
                _honorButtons[i].Click += (_,__) => ShowDetails(false,index); Controls.Add(_honorButtons[i]);
            }
            AcceptButton = preferMenu ? _menu : _replay; CancelButton = _menu;
            BuildHonors();
            Shown += (_,__) =>
            {
                LayoutResults(); _watch.Start(); _animation.Start(); ObserveRecord(_recordTask);
                ((Control)AcceptButton).Select();
            };
            _animation.Tick += (_,__) =>
            {
                float t = _introFinished?1f:Math.Min(1f,(float)(_watch.Elapsed.TotalMilliseconds/680.0));
                float intro=1f-(float)Math.Pow(1f-t,3);
                if(intro!=_intro){_intro=intro;UpdateNumbers();}
                _animation.Interval = t>=1?33:16;
                _menu.Step(); _replay.Step(); _coinDetails.Step(); _allHonors.Step(); _retrySave.Step();
                for(int i=0;i<_honorButtons.Length;i++)_honorButtons[i].Step(Math.Max(0,Math.Min(1,(_intro-i*.08f)*1.3f)));
                Invalidate();
            };
            Activated += (_,__) => {if(_watch.IsRunning)_animation.Start();};
            Deactivate += (_,__) => _animation.Stop();
            LayoutResults();
        }

        private ResultButton ActionButton(string text,string name,bool primary,int icon,bool small=false)
        {
            var button=new ResultButton {Text=text,Name=name,Primary=primary,Icon=icon,Font=small?_smallFont:_labelFont,AccessibleName=text};
            Controls.Add(button); return button;
        }

        private void FinishIntro(){_introFinished=true;_intro=1f;UpdateNumbers();foreach(var button in _honorButtons)button.Step(1);Invalidate();}
        private void UpdateNumbers()
        {
            _scoreText=((int)Math.Round(_result.Score*(double)_intro)).ToString("N0",De);
            _coinText="+"+((int)Math.Round(_result.Coins*(double)_intro)).ToString("N0",De);
        }
        private void Choose(bool replay){FinishIntro();Replay=replay;DialogResult=DialogResult.OK;}

        internal void ObserveRecord(Task<RunRecordResult> task)
        {
            _recordTask=task;
            if(task==null){SetRecordResult(new RunRecordResult(_result,true,false,0,0,false));return;}
            _statusText="Bestenlisteneintrag wird gespeichert …";
            if(task.Status==TaskStatus.RanToCompletion){SetRecordResult(task.Result);return;}
            if(!IsHandleCreated)return;
            task.ContinueWith(done=>
            {
                if(IsDisposed || Disposing || !IsHandleCreated)return;
                try { BeginInvoke((MethodInvoker)(()=>{if(!IsDisposed && _recordTask==task && done.Status==TaskStatus.RanToCompletion)SetRecordResult(done.Result);})); }
                catch(InvalidOperationException){ }
            },TaskScheduler.Default);
        }

        internal void SetRecordResult(RunRecordResult record)
        {
            _record=record;
            _distanceRecordText=!record.NewDistanceRecord?"":record.HasPreviousRun?"Neue Bestdistanz · +"+(_result.Meters-record.PreviousMeters).ToString("N2",De)+" m":"Erste gewertete Distanz";
            _statusText=!record.Eligible?"":record.Saved?"Bestenlisteneintrag gespeichert":"Bestenlisteneintrag konnte nicht gespeichert werden";
            _retrySave.Visible=record.Eligible&&!record.Saved; _retrySave.Enabled=true;
            BuildHonors(); LayoutResults(); Invalidate();
        }

        private sealed class Honor
        {
            internal string Title,Detail,Kind;
            internal int Icon;
            internal Color Color;
        }

        private void BuildHonors()
        {
            _honors.Clear();
            foreach(var id in _result.NewMilestones)
            {
                var info=AchievementStore.Catalog.FirstOrDefault(entry=>entry.Id==id);
                if(info!=null)_honors.Add(new Honor {Title=info.Title,Detail=info.Description,Kind="MEILENSTEIN",Icon=5,Color=Gold});
            }
            foreach(string title in _result.CompletedMissions)
                _honors.Add(new Honor {Title=title,Detail="Mission in diesem Run abgeschlossen.",Kind="MISSION",Icon=2,Color=Accent});
            if(_record!=null && _record.NewScoreRecord)
                _honors.Add(new Honor {Title=_record.HasPreviousRun?"Neuer Score-Rekord":"Erste Score-Bestleistung",
                    Detail=_record.HasPreviousRun?"+"+(_result.Score-_record.PreviousScore).ToString("N0",De)+" Punkte gegenüber deiner Bestleistung.":"Dein erster gewerteter Score in diesem Spielmodus.",Kind="PERSÖNLICHER REKORD",Icon=5,Color=Gold});
            if(_record!=null && _record.NewDistanceRecord)
                _honors.Add(new Honor {Title=_record.HasPreviousRun?"Neue Bestdistanz":"Erste Distanz-Bestleistung",
                    Detail=_record.HasPreviousRun?"+"+(_result.Meters-_record.PreviousMeters).ToString("N2",De)+" m gegenüber deiner Bestleistung.":"Deine erste gewertete Distanz in diesem Spielmodus.",Kind="PERSÖNLICHER REKORD",Icon=0,Color=Accent});
            if(_result.BonusRoutesFinished>0)
                _honors.Add(new Honor {Title=_result.BonusRoutesFinished+(_result.BonusRoutesFinished==1?" Bonusweg geschafft":" Bonuswege geschafft"),Detail="Abschlussprämien sind bereits in deinen Münzen enthalten.",Kind="BONUSABSCHLUSS",Icon=5,Color=Gold});
            for(int i=0;i<_honorButtons.Length;i++)
            {
                var button=_honorButtons[i]; bool visible=i<_honors.Count;button.Visible=visible;
                if(visible){button.Item=_honors[i];button.AccessibleName=_honors[i].Kind+": "+_honors[i].Title+". "+_honors[i].Detail;}
            }
            _allHonors.Visible=_honors.Count>0;
            _allHonors.Text="Alle Erfolge ("+_honors.Count+")";
        }

        private void ShowDetails(bool coins,int selection)
        {
            FinishIntro();
            using(var details=new DetailsForm(coins?"Deine Münzbilanz":"Deine Erfolge",_result.PlayerName))
            {
                if(coins)
                {
                    var c=_result.CoinBreakdown;
                    details.AddRows(new[]{"Hauptweg","Bonuswege","Abschlussbelohnungen","Event-Belohnungen","Missionsbelohnungen"},
                        new[]{c.MainPath,c.BonusPath,c.BonusCompletion,c.Events,c.Missions}.Select(value=>value.ToString("N0",De)).ToArray(),null);
                    details.SetTotal(ResultTile("INSGESAMT VERDIENT",c.Total.ToString("N0",De)));
                }
                else details.AddRows(_honors.Select(h=>h.Title).ToArray(),_honors.Select(h=>h.Kind).ToArray(),_honors.Select(h=>h.Detail).ToArray());
                details.SelectRow(selection); details.ShowDialog(this);
            }
        }

        private void LayoutResults()
        {
            if(_menu==null || IsDisposed || Disposing || ClientSize.Width<1 || ClientSize.Height<1)return;
            int width=Math.Min(1120,ClientSize.Width-32),height=Math.Min(760,ClientSize.Height-24);
            bool compact=width<800||height<650; int gap=compact?8:12;
            int x=(ClientSize.Width-width)/2,y=(ClientSize.Height-height)/2;
            int header=compact?36:48,metrics=compact?70:90,stats=compact?70:90,honors=_honors.Count>0?(compact?86:104):0,footer=compact?46:50;
            int hero=height-header-metrics-stats-honors-footer-20-gap*(_honors.Count>0?5:4);
            _headerRect=new Rectangle(x,y,width,header);y+=header+gap;
            _heroRect=new Rectangle(x,y,width,Math.Max(84,hero));y+=_heroRect.Height+gap;
            int half=(width-gap)/2;_distanceRect=new Rectangle(x,y,half,metrics);_coinsRect=new Rectangle(x+half+gap,y,width-half-gap,metrics);y+=metrics+gap;
            _statsRect=new Rectangle(x,y,width,stats);y+=stats+gap;
            _honorsRect=new Rectangle(x,y,width,honors);if(honors>0)y+=honors+gap;
            _footerRect=new Rectangle(x,y,width,footer);
            _menu.Bounds=new Rectangle(x,y,half,footer);_replay.Bounds=new Rectangle(x+half+gap,y,width-half-gap,footer);
            _coinDetails.Bounds=new Rectangle(_coinsRect.Right-138,_coinsRect.Y+7,130,25);
            _allHonors.Bounds=new Rectangle(_honorsRect.Right-155,_honorsRect.Y,155,25);
            int cardWidth=(width-gap*2)/3;
            for(int i=0;i<_honorButtons.Length;i++)_honorButtons[i].Bounds=new Rectangle(x+i*(cardWidth+gap),_honorsRect.Y+29,cardWidth,Math.Max(30,honors-29));
            _retrySave.Bounds=new Rectangle(x+width-156,_footerRect.Bottom+2,156,20);
            int scoreWidth=Math.Max(200,(int)(_heroRect.Width*0.68f));
            string final=_result.Score.ToString("N0",De);
            _scoreFont=new[]{_scoreLarge,_scoreMedium,_scoreSmall}.FirstOrDefault(f=>f.Height<hero-83 && TextRenderer.MeasureText(final,f).Width<scoreWidth-20)??_scoreSmall;
            PrepareArt(); Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if(_fullscreen && Owner!=null){FormBorderStyle=FormBorderStyle.None;Bounds=Screen.FromControl(Owner).Bounds;}
            LayoutResults();
        }
        protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);LayoutResults();}
        protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Ink);}
        protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(_menu!=null)DrawResults(e.Graphics);}
        protected override void Dispose(bool disposing)
        {
            if(disposing){_animation.Stop();_animation.Dispose();DisposeArt();}
            base.Dispose(disposing);
        }
        private Panel ResultTile(string heading,string value)
        {
            var tile=new Panel {Dock=DockStyle.Fill,BackColor=Card,Padding=new Padding(14,12,10,8),Margin=new Padding(0,0,8,8)};
            var title=new Label {Text=heading,Font=_labelFont,ForeColor=Accent,Dock=DockStyle.Top,AutoSize=false,Height=24};
            var number=new ResultValueLabel {Text=value,Tag="resultNumber",AccessibleName=heading+": "+value,Dock=DockStyle.Fill,ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft};
            // Fonts belong to the menu and are prepared once, not allocated on every resize.
            number.Choices=_totalFonts;
            number.Font=number.Choices[0];
            tile.Controls.Add(number);tile.Controls.Add(title);return tile;
        }
        private sealed class ResultValueLabel : Label
        {
            internal Font[] Choices;
            internal Font FittedFont
            {
                get
                {
                    foreach(var font in Choices)
                        if(TextRenderer.MeasureText(Text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width<=ClientSize.Width-8 && font.Height<=ClientSize.Height)return font;
                    return Choices[Choices.Length-1];
                }
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var rect=ClientRectangle;rect.Width=System.Math.Max(1,rect.Width-8);
                TextRenderer.DrawText(e.Graphics,Text,FittedFont,rect,ForeColor,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            }
        }
    }
}
