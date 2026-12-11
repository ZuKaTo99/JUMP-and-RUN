using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;

namespace JUMP_and_RUN
{
    // The linked partials are the Windows simulation, compiled without WinForms or GDI.
    public partial class Form1 : IDisposable
    {
        private bool leftHeld,rightHeld,jumpHeld;
        private bool _runRecorded,_runResultPending,_runResultOpen;
        private Task<RunRecordResult> _runRecordTask;
        private float _themeTransition;
        public Form1(int? seed=null)
        {
            _rng=seed.HasValue?new Random(seed.Value):new Random();
            _gameStarted=true;ApplyCosmeticsFromSettings();CreateLevel();InitBackground();
        }
        public void Step(float seconds){if(!IsDisposed)AdvanceGameFrame(seconds);}
        public void Move(bool left,bool right){leftHeld=left;rightHeld=right;}
        public void Jump(bool held){if(held&&!jumpHeld)jumpBufferTimer=JumpBufferTime;jumpHeld=held;}
        public void Dash(){TryStartDash();}
        public void ClearInput(){leftHeld=rightHeld=jumpHeld=false;jumpBufferTimer=0;_accum=0;ResetRenderInterpolation();}
        public void NewRun(){ClearInput();_runResultOpen=false;ApplyCosmeticsFromSettings();CreateLevel();}
        public void Resize(float width){ClientSize=new Size(Math.Max(900,(int)width),500);}
        internal Task<RunRecordResult> RecordTask=>_runRecordTask;
        internal RunSummary Finish()
        {
            CaptureRunSummary();RecordRunIfMeaningful();_runResultOpen=true;ClearInput();return _lastSummary;
        }
        public bool Ended=>_runResultPending;
        public int Score=>score;
        public int Coins=>coinsCollected;
        public int Deaths=>deaths;
        public float Meters=>CurrentRunMeters();
        public int Theme=>_bgTheme;
        public int SkinArgb=>_skinColor.ToArgb();
        public int MissionsDone=>_runMissionsCompletedThisRun;
        public int MissionsTotal=>_runMissions.Count;
        public void Dispose(){if(IsDisposed)return;ClearInput();RecordRunIfMeaningful();IsDisposed=true;}
        private void RequestRunResult(bool preferMenu){_runResultPending=true;}
        private void Invalidate(){ }
        private void InitBackground()
        {
            _stars.Clear();_neonBlocks.Clear();
            for(int i=0;i<80;i++)_stars.Add(new Star {X=VisualRand(0,2400),Y=VisualRand(0,400),Parallax=VisualRand(.08f,.3f),Size=VisualRand(1,2),Alpha=120});
            for(int i=0;i<24;i++)_neonBlocks.Add(new NeonBlock {X=VisualRand(0,2400),Y=VisualRand(20,360),Size=VisualRand(2,5),Parallax=.25f,Type=(byte)(i%3)});
        }
        private void PrepareBackgroundForRun(){ }
        private void UpdateBackground(float dt){_bgTheme=(int)(CurrentRunMeters()/MetersPerTheme)%ThemeCount;_themeTransition+=dt;}
        private void UpdateAchievementPopups(float dt){NotificationTime=Math.Max(0,NotificationTime-dt);}
        internal string Notification {get;private set;}="";
        internal float NotificationTime {get;private set;}
        private void PushAchievementPopup(string title,string subtitle){Notification=subtitle;NotificationTime=2.2f;}
        private void ShowRunEventCompletePopup(RunEventKind kind,int scoreBonus,int coinBonus){Notification=EventDoneTitle(kind);NotificationTime=2.2f;}
        private enum PopupKind {Mission,Event,EventComplete,Achievement}
        private void PushCenterPopup(string kind,string title,string subtitle,int icon,PopupKind type){Notification=title;NotificationTime=2.2f;}
    }
}
