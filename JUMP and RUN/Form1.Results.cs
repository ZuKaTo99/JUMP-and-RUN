using System;
using System.Threading.Tasks;

namespace JUMP_and_RUN
{
    public partial class Form1
    {
        private bool _runResultPending,_runResultOpen,_resultPreferMenu,_runRecorded;
        private Task<RunRecordResult> _runRecordTask;
        // Isolated UI test hosts may return the same choice without opening a modal window.
        internal Func<bool,bool> RunResultReplayOverride {get;set;}

        private void RequestRunResult(bool preferMenu)
        {
            if(_runResultOpen || _runResultPending)return;
            _resultPreferMenu=preferMenu;_runResultPending=true;
        }
        private void PresentRunResult()
        {
            if(!_runResultPending || _runResultOpen || IsDisposed)return;
            _runResultOpen=true;_runResultPending=false;PauseGameLoop();
            try
            {
                CaptureRunSummary();RecordRunIfMeaningful();
                bool replay;
                if(RunResultReplayOverride!=null)replay=RunResultReplayOverride(_resultPreferMenu);
                else using(var form=new RunResultsForm(_lastSummary,_resultPreferMenu,_isFullscreen,_runRecordTask))
                {
                    var summary=_lastSummary;
                    form.RetryRecord+=(_,__)=>{_runRecordTask=HighscoreStore.RecordRunAsync(summary,true);form.ObserveRecord(_runRecordTask);};
                    form.ShowDialog(this);replay=form.Replay;
                }
                if(replay)CreateLevel();else Close();
            }
            finally
            {
                _runResultOpen=false;_heldKeys.Clear();jumpBufferTimer=0;
                ResumeGameLoop();
            }
        }
    }
}
