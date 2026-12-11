using System;
using System.Collections.Generic;
using System.Drawing;
#if !MOBILE
using System.Drawing.Drawing2D;
#endif
#if !MOBILE
using System.Windows.Forms;
#endif

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private enum RunMissionKind
        {
            Coins100,
            Events2,
            NoDeath1000,
            Checkpoints3,
            PowerUps3,
            BonusFinish1
        }

        private sealed class RunMissionState
        {
            public RunMissionKind Kind;
            public bool Completed;
            public bool Failed;
            public int RewardScore;
            public int RewardCoins;
        }

        private readonly List<RunMissionState> _runMissions = new List<RunMissionState>();
        private int _runMissionsCompletedThisRun = 0;
        private int _bonusRoutesFinished;

        private void StartNewRunMissions()
        {
            _runMissions.Clear();
            _runMissionsCompletedThisRun = 0;
            _bonusRoutesFinished = 0;

            var pool = new List<RunMissionKind>
            {
                RunMissionKind.Coins100,
                RunMissionKind.Events2,
                RunMissionKind.NoDeath1000,
                RunMissionKind.Checkpoints3,
                RunMissionKind.PowerUps3,
                RunMissionKind.BonusFinish1
            };

            int missionCount = Math.Min(3, pool.Count);
            for (int i = 0; i < missionCount; i++)
            {
                int index = _rng.Next(pool.Count);
                RunMissionKind kind = pool[index];
                pool.RemoveAt(index);

                _runMissions.Add(new RunMissionState
                {
                    Kind = kind,
                    RewardScore = MissionRewardScore(kind),
                    RewardCoins = MissionRewardCoins(kind)
                });
            }
        }

        private void UpdateRunMissions(float metersNow)
        {
            if (_runMissions.Count == 0)
                return;

            for (int i = 0; i < _runMissions.Count; i++)
            {
                var mission = _runMissions[i];
                if (mission.Completed || mission.Failed)
                    continue;

                if (mission.Kind == RunMissionKind.NoDeath1000 && (deaths > 0 || pendingGameOver))
                {
                    mission.Failed = true;
                    continue;
                }

                if (MissionProgress(mission.Kind, metersNow) >= MissionTarget(mission.Kind))
                    CompleteRunMission(mission);
            }
        }

        private void CompleteRunMission(RunMissionState mission)
        {
            if (mission.Completed || mission.Failed)
                return;

            mission.Completed = true;
            _runMissionsCompletedThisRun++;
            GameAudio.Play(GameSound.Success);

            _bonusScore += mission.RewardScore;
            coinsCollected += mission.RewardCoins;
            _missionCoins += mission.RewardCoins;

            if (mission.RewardCoins > 0)
            {
                AppSettings.AddCoins(mission.RewardCoins);
                PlayerStatsStore.AddCoins(AppSettings.PlayerName, mission.RewardCoins);
            }

            RecomputeScoreNow();

            ShowRunMissionCompletePopup(mission);
            SpawnBurst(playerX + playerW * 0.5f, playerY + playerH * 0.5f, 26, 75f, 240f, Color.LimeGreen);
        }

        private void ShowRunMissionCompletePopup(RunMissionState mission)
        {
            string subtitle = "+" + mission.RewardScore + " Score   +" + mission.RewardCoins + " Coins";
            PushCenterPopup("MISSION GESCHAFFT", MissionTitle(mission.Kind), subtitle, 2, PopupKind.Mission);
        }

        private int MissionRewardScore(RunMissionKind kind)
        {
            if (kind == RunMissionKind.NoDeath1000) return 1500;
            if (kind == RunMissionKind.Events2) return 900;
            return 500;
        }

        private int MissionRewardCoins(RunMissionKind kind)
        {
            if (kind == RunMissionKind.NoDeath1000) return 50;
            if (kind == RunMissionKind.Events2) return 30;
            if (kind == RunMissionKind.Checkpoints3) return 20;
            return 15;
        }

        private int MissionTarget(RunMissionKind kind)
        {
            if (kind == RunMissionKind.Coins100) return 100;
            if (kind == RunMissionKind.Events2) return 2;
            if (kind == RunMissionKind.NoDeath1000) return 1000;
            if (kind == RunMissionKind.Checkpoints3) return 3;
            if (kind == RunMissionKind.BonusFinish1) return 1;
            if (kind == RunMissionKind.PowerUps3) return 3;
            return 1;
        }

        private int MissionProgress(RunMissionKind kind, float metersNow)
        {
            if (kind == RunMissionKind.Coins100) return _coinsPickedUpThisRun;
            if (kind == RunMissionKind.Events2) return _eventsSurvivedThisRun;
            if (kind == RunMissionKind.NoDeath1000) return deaths == 0 ? (int)metersNow : 0;
            if (kind == RunMissionKind.Checkpoints3) return _checkpointStreak;
            if (kind == RunMissionKind.BonusFinish1) return _bonusRoutesFinished;
            if (kind == RunMissionKind.PowerUps3) return _magnetPickups + _shieldPickups + _scoreX2Pickups;
            return 0;
        }

        private string MissionTitle(RunMissionKind kind)
        {
            if (kind == RunMissionKind.Coins100) return "Sammle 100 Coins";
            if (kind == RunMissionKind.Events2) return "Überlebe 2 Events";
            if (kind == RunMissionKind.NoDeath1000) return "Erreiche 1000m ohne Tod";
            if (kind == RunMissionKind.Checkpoints3) return "Erreiche 3 Checkpoints in Folge";
            if (kind == RunMissionKind.BonusFinish1) return "Schließe einen Bonusweg ab";
            if (kind == RunMissionKind.PowerUps3) return "Sammle 3 PowerUps";
            return "Mission";
        }

        private string MissionShortTitle(RunMissionKind kind)
        {
            if (kind == RunMissionKind.Coins100) return "100 Coins";
            if (kind == RunMissionKind.Events2) return "2 Events überleben";
            if (kind == RunMissionKind.NoDeath1000) return "1000m ohne Tod";
            if (kind == RunMissionKind.Checkpoints3) return "3 Checkpoints in Folge";
            if (kind == RunMissionKind.BonusFinish1) return "1 Bonusabschluss";
            if (kind == RunMissionKind.PowerUps3) return "3 PowerUps";
            return "Mission";
        }

#if !MOBILE
        private void DrawMissionStatusWidget(Graphics g)
        {
            if (_runMissions.Count == 0)
                return;

            float w = 360f;
            float rowH = 24f;
            float h = 38f + _runMissions.Count * rowH + 12f;
            float x = HudViewport.Width - w - HudEdgeSafeMargin;
            float y = HudEdgeSafeMargin;

            if (EventBannerVisible)
                y += EventBannerRect().Height + 14f;

            if (_topPlatforms.Count > 0 && RenderPlayerY < ClientSize.Height * 0.45f)
            {
                g.FillRectangle(_hudBoxBrush, x, y, w, 30f);
                g.DrawString("MISSIONEN: " + _runMissionsCompletedThisRun + "/" + _runMissions.Count,
                    _dashUiKeyFont, Brushes.Gold, x + 12f, y + 7f);
                return;
            }

            if (x < HudEdgeSafeMargin)
                x = HudEdgeSafeMargin;

            RectangleF rect = new RectangleF(x, y, w, h);

            var oldSmooth = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = CreateRoundedRectPath(rect, 14f))
            using (var fill = new SolidBrush(Color.FromArgb(138, 12, 14, 4)))
            using (var border = new Pen(Color.FromArgb(220, 255, 210, 70), 1.8f))
            using (var glow = new Pen(Color.FromArgb(55, 255, 190, 40), 6f))
            using (var gold = new SolidBrush(Color.FromArgb(255, 255, 210, 70)))
            {
                g.DrawPath(glow, path);
                g.FillPath(fill, path);
                g.DrawPath(border, path);

                g.DrawString("MISSIONEN", _dashUiKeyFont, gold, rect.X + 14f, rect.Y + 8f);

                string done = _runMissionsCompletedThisRun + "/" + _runMissions.Count;
                SizeF doneSize = g.MeasureString(done, _dashUiKeyFont);
                g.DrawString(done, _dashUiKeyFont, gold, rect.Right - doneSize.Width - 14f, rect.Y + 8f);
            }

            float yy = rect.Y + 34f;
            float metersNow = CurrentRunMeters();

            for (int i = 0; i < _runMissions.Count; i++)
            {
                var mission = _runMissions[i];
                DrawMissionRow(g, mission, rect.X + 14f, yy, rect.Width - 28f, metersNow);
                yy += rowH;
            }

            g.SmoothingMode = oldSmooth;
        }

        private void DrawMissionRow(Graphics g, RunMissionState mission, float x, float y, float w, float metersNow)
        {
            int target = MissionTarget(mission.Kind);
            int progress = Math.Min(target, MissionProgress(mission.Kind, metersNow));

            string marker = mission.Completed ? "OK" : mission.Failed ? "X" : "•";
            string text = marker + " " + MissionShortTitle(mission.Kind);
            string value = mission.Completed ? "fertig" : mission.Failed ? "verfehlt" : progress + "/" + target;

            Color markerColor = mission.Completed
                ? Color.FromArgb(255, 120, 255, 120)
                : mission.Failed
                    ? Color.FromArgb(255, 255, 90, 90)
                    : Color.FromArgb(255, 255, 210, 70);

            using (var markerBrush = new SolidBrush(markerColor))
            {
                g.DrawString(text, _dashUiCdFont, markerBrush, x, y);

                SizeF valueSize = g.MeasureString(value, _dashUiCdFont);
                g.DrawString(value, _dashUiCdFont, markerBrush, x + w - valueSize.Width, y);
            }
        }
#endif
    }
}
