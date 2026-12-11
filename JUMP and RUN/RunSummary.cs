using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace JUMP_and_RUN
{
    internal sealed class RunCoinBreakdown
    {
        internal int MainPath { get; }
        internal int BonusPath { get; }
        internal int BonusCompletion { get; }
        internal int Events { get; }
        internal int Missions { get; }
        internal int Total { get; }

        internal RunCoinBreakdown(int mainPath, int bonusPath, int bonusCompletion, int events, int missions)
        {
            if (mainPath < 0 || bonusPath < 0 || bonusCompletion < 0 || events < 0 || missions < 0)
                throw new ArgumentOutOfRangeException(nameof(mainPath));
            long total = (long)mainPath + bonusPath + bonusCompletion + events + missions;
            if (total > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(mainPath));
            MainPath = mainPath; BonusPath = bonusPath; BonusCompletion = bonusCompletion;
            Events = events; Missions = missions; Total = (int)total;
        }
    }

    // Frozen once at run end; rendering never changes rewards or live game state.
    internal sealed class RunSummary
    {
        private static long lastTicks;
        internal long TimeUtcTicks { get; }
        internal string PlayerName { get; }
        internal RunMode Mode { get; }
        internal int Theme { get; }
        internal int SkinArgb { get; }
        internal float Meters { get; }
        internal int Score { get; }
        internal RunCoinBreakdown CoinBreakdown { get; }
        internal int Coins => CoinBreakdown.Total;
        internal int Deaths { get; }
        internal long DeathPenaltyTotal { get; }
        internal int BestCombo { get; }
        internal int Checkpoints { get; }
        internal int EventsSurvived { get; }
        internal int MissionsCompleted => CompletedMissions.Count;
        internal int MissionsTotal { get; }
        internal int BonusRoutesFinished { get; }
        internal ReadOnlyCollection<AchievementId> NewMilestones { get; }
        internal ReadOnlyCollection<string> CompletedMissions { get; }

        internal RunSummary(string playerName, RunMode mode, float meters, int score,
            RunCoinBreakdown coins, int deaths, long penalty, int combo, int checkpoints, int events,
            int missionsTotal, IEnumerable<string> completedMissions, IEnumerable<AchievementId> milestones,
            int theme, int skinArgb, int bonusRoutesFinished)
        {
            if (float.IsNaN(meters) || float.IsInfinity(meters)) throw new ArgumentOutOfRangeException(nameof(meters));
            long ticks, next;
            do { ticks = System.Threading.Interlocked.Read(ref lastTicks); next = Math.Max(DateTime.UtcNow.Ticks, ticks + 1); }
            while (System.Threading.Interlocked.CompareExchange(ref lastTicks, next, ticks) != ticks);
            TimeUtcTicks = next;
            PlayerName = PlayerProfiles.CleanName(playerName); Mode = mode;
            Meters = Math.Max(0, meters); Score = Math.Max(0, score);
            CoinBreakdown = coins ?? throw new ArgumentNullException(nameof(coins));
            Deaths = deaths; DeathPenaltyTotal = penalty; BestCombo = combo;
            Checkpoints = checkpoints; EventsSurvived = events; MissionsTotal = missionsTotal;
            CompletedMissions = Array.AsReadOnly((completedMissions ?? Enumerable.Empty<string>()).ToArray());
            NewMilestones = Array.AsReadOnly((milestones ?? Enumerable.Empty<AchievementId>()).Distinct().ToArray());
            Theme = theme; SkinArgb = skinArgb; BonusRoutesFinished = bonusRoutesFinished;
        }
    }
}
