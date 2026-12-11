namespace JUMP_and_RUN
{
    internal sealed class RunRecordResult
    {
        internal bool HistoryAvailable { get; }
        internal bool HasPreviousRun { get; }
        internal bool Saved { get; }
        internal bool Eligible { get; }
        internal int PreviousScore { get; }
        internal float PreviousMeters { get; }
        internal bool NewScoreRecord { get; }
        internal bool NewDistanceRecord { get; }

        internal RunRecordResult(RunSummary run, bool historyAvailable, bool hasPreviousRun,
            int previousScore, float previousMeters, bool saved)
        {
            Eligible = run.Meters >= 1f; HistoryAvailable = historyAvailable;
            HasPreviousRun = hasPreviousRun; PreviousScore = previousScore; PreviousMeters = previousMeters; Saved = saved;
            NewScoreRecord = Eligible && historyAvailable && run.Score > previousScore;
            NewDistanceRecord = Eligible && historyAvailable && run.Meters > previousMeters;
        }
    }
}
