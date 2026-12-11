using System;
using System.Drawing;

namespace JUMP_and_RUN
{
    public partial class Form1
    {
        // Eine kurze Aufgabe, dann ein sicherer Abschluss. Zufall variiert die Aufgabe,
        // nicht die grundsätzliche Reihenfolge von Anlauf, Gefahr und Erholung.
        private enum EncounterKind { Intro, Recovery, JumpRhythm, Stairs, CrumbleBridge, MovingCrossing, Gauntlet, TimingGates, PrecisionSteps, MixedCrossing }
        private EncounterKind _encounterKind, _lastEncounterKind;
        private bool _encounterActive;
        private int _encounterStep, _encounterSerial, _sectionsSinceRecovery;
        private int _directorStage=-1;
        private static readonly EncounterKind[][] BiomeSignatures = {
            new[]{EncounterKind.JumpRhythm,EncounterKind.Stairs,EncounterKind.Gauntlet},
            new[]{EncounterKind.TimingGates,EncounterKind.MovingCrossing,EncounterKind.Gauntlet},
            new[]{EncounterKind.CrumbleBridge,EncounterKind.PrecisionSteps,EncounterKind.Stairs},
            new[]{EncounterKind.MovingCrossing,EncounterKind.MixedCrossing,EncounterKind.Stairs},
            new[]{EncounterKind.PrecisionSteps,EncounterKind.JumpRhythm,EncounterKind.MovingCrossing},
            new[]{EncounterKind.MovingCrossing,EncounterKind.MixedCrossing,EncounterKind.JumpRhythm},
            new[]{EncounterKind.TimingGates,EncounterKind.Gauntlet,EncounterKind.CrumbleBridge},
            new[]{EncounterKind.MixedCrossing,EncounterKind.PrecisionSteps,EncounterKind.TimingGates}
        };
        private int BiomeAt(float worldX)
            => ((int)Math.Max(0f,(worldX-runStartX)/PxPerMeter/MetersPerTheme))%ThemeCount;

        private int BeginEncounter(float meters)
        {
            int tier = DifficultyTierAtMeters(meters);
            int stage=(int)Math.Max(0f,meters/MetersPerTheme);
            bool newEnvironment=_directorStage>=0 && stage!=_directorStage;
            _directorStage=stage;
            if (meters < 16f) _encounterKind = EncounterKind.Intro;
            else if(newEnvironment)_encounterKind=EncounterKind.Recovery;
            else if (_sectionsSinceRecovery >= (tier < 2 ? 3 : 4)) _encounterKind = EncounterKind.Recovery;
            else if ((_activeEvent == RunEventKind.LaserPhase || _activeEvent == RunEventKind.StomperPhase)
                && (_eventSection == null || _lastPlatform.Right < _eventSection.GenerationEndX))
                _encounterKind = EncounterKind.TimingGates;
            else
            {
                var choices = meters < 60f
                    ? new[] { EncounterKind.JumpRhythm, EncounterKind.Stairs, EncounterKind.Gauntlet }
                    : meters < 120f
                    ? new[] { EncounterKind.JumpRhythm, EncounterKind.Stairs, EncounterKind.Gauntlet, EncounterKind.CrumbleBridge }
                    : meters < 600f
                    ? new[] { EncounterKind.JumpRhythm, EncounterKind.Stairs, EncounterKind.Gauntlet, EncounterKind.CrumbleBridge, EncounterKind.MovingCrossing, EncounterKind.TimingGates }
                    : meters < 900f
                    ? new[] { EncounterKind.JumpRhythm, EncounterKind.Stairs, EncounterKind.Gauntlet, EncounterKind.CrumbleBridge, EncounterKind.MovingCrossing, EncounterKind.TimingGates, EncounterKind.PrecisionSteps }
                    : new[] { EncounterKind.JumpRhythm, EncounterKind.Stairs, EncounterKind.Gauntlet, EncounterKind.CrumbleBridge, EncounterKind.MovingCrossing, EncounterKind.TimingGates, EncounterKind.PrecisionSteps, EncounterKind.MixedCrossing };
                int choice = _rng.Next(choices.Length);
                // Zwei von drei Aufgaben folgen dem Charakter der Umgebung;
                // die freie Auswahl hält bekannte Aufgaben im späteren Run lebendig.
                var signature=BiomeSignatures[stage%ThemeCount];
                EncounterKind preferred=signature[(_encounterSerial+_rng.Next(signature.Length))%signature.Length];
                if(_encounterSerial%3!=2)
                    for(int i=0;i<choices.Length;i++)if(choices[i]==preferred){choice=i;break;}
                if (choices[choice] == _lastEncounterKind) choice = (choice + 1) % choices.Length;
                _encounterKind = choices[choice];
            }
            if (_encounterKind == EncounterKind.Intro || _encounterKind == EncounterKind.Recovery) _sectionsSinceRecovery = 0;
            else _sectionsSinceRecovery++;
            _lastEncounterKind = _encounterKind;
            _encounterSerial++;
            _encounterStep = 0;
            _encounterActive = true;
            return _encounterKind == EncounterKind.Recovery ? 2 : _encounterKind == EncounterKind.Intro ? 3 : 4 + Math.Min(2, tier);
        }

        private bool EncounterPressureStep(bool isEnd)
        {
            if (!_encounterActive || isEnd) return false;
            int tier = DifficultyTierAtMeters((_lastPlatform.Right - runStartX) / PxPerMeter);
            if (_activeEvent == RunEventKind.LaserPhase || _activeEvent == RunEventKind.StomperPhase) return true;
            if(tier>=1 && _encounterStep==0 && _encounterKind!=EncounterKind.Intro && _encounterKind!=EncounterKind.Recovery)return true;
            switch (_encounterKind)
            {
                case EncounterKind.JumpRhythm: return _encounterStep == 1 || (tier >= 1 && _encounterStep == 3);
                case EncounterKind.Stairs: return _encounterStep == 2 || (tier >= 1 && _encounterStep == 0) || (tier >= 3 && _encounterStep == 4);
                case EncounterKind.Gauntlet: return tier >= 2 || _encounterStep % 2 == 0;
                case EncounterKind.TimingGates: return _encounterStep % 2 == 0 || (tier >= 2 && _encounterStep == 3);
                case EncounterKind.PrecisionSteps: return _encounterStep == 1 || _encounterStep == 4;
                case EncounterKind.MixedCrossing: return _encounterStep == 0 || _encounterStep == 4;
                case EncounterKind.CrumbleBridge:
                case EncounterKind.MovingCrossing:
                    // Unter einer Bonusspur bleiben Bewegungsbereiche frei. Dort
                    // übernimmt eine Sprunggefahr die sonst dynamische Aufgabe.
                    return _encounterStep % 2 == 1 || (tier >= 2 && _encounterStep == 0);
                default: return false;
            }
        }

        private float EncounterHeightDelta(float fallback)
        {
            if (!_encounterActive) return fallback;
            switch (_encounterKind)
            {
                case EncounterKind.Intro: return _encounterStep == 1 ? -20f : 12f;
                case EncounterKind.Recovery: return 18f;
                case EncounterKind.JumpRhythm: return _encounterStep % 2 == 0 ? -12f : 12f;
                case EncounterKind.Stairs: return _encounterStep % 4 < 2 ? -42f : 34f;
                case EncounterKind.CrumbleBridge: return _encounterStep % 2 == 0 ? 12f : -12f;
                case EncounterKind.MovingCrossing: return _encounterStep % 2 == 0 ? 24f : -24f;
                case EncounterKind.PrecisionSteps: return _encounterStep % 2 == 0 ? -52f : 48f;
                case EncounterKind.MixedCrossing: return _encounterStep % 3 == 0 ? -36f : 24f;
                default: return _encounterStep % 3 == 0 ? -34f : 22f;
            }
        }

        private float EncounterGapWeight(float fallback)
        {
            if (!_encounterActive) return fallback;
            if (_encounterKind == EncounterKind.Intro || _encounterKind == EncounterKind.Recovery) return 0.42f;
            if (_encounterKind == EncounterKind.PrecisionSteps) return _encounterStep % 2 == 0 ? 0.68f : 0.98f;
            float weight = _encounterKind == EncounterKind.MovingCrossing ? 0.67f : _encounterStep % 2 == 0 ? 0.76f : 0.90f;
            return Math.Min(0.98f, weight + Math.Min(0.08f, DifficultyTierAtMeters((_lastPlatform.Right - runStartX) / PxPerMeter) * 0.02f));
        }

        private void SpawnEncounterObstacle(RectangleF platform, float diff, SectionKind kind)
        {
            int before = _hazards.Count + _lasers.Count + _stompers.Count;
            switch (_encounterKind)
            {
                case EncounterKind.TimingGates:
                    int biome=BiomeAt(platform.Left);
                    if (biome==1 || biome==7 || (biome!=6 && (_encounterStep / 2) % 2 == 0)) SpawnLaser(platform, diff, kind);
                    else SpawnStomper(platform, diff, kind);
                    break;
                case EncounterKind.JumpRhythm: SpawnSpikes(platform, diff, kind); break;
                case EncounterKind.Stairs: SpawnPillar(platform, diff, kind); break;
                case EncounterKind.PrecisionSteps: SpawnSpikes(platform, diff, kind); break;
                case EncounterKind.MixedCrossing: SpawnSaw(platform, diff, kind); break;
                case EncounterKind.CrumbleBridge:
                case EncounterKind.MovingCrossing: SpawnSaw(platform, diff, kind); break;
                default:
                    switch ((_encounterSerial + _encounterStep) % 3)
                    {
                        case 0: SpawnSpikes(platform, diff, kind); break;
                        case 1: SpawnPillar(platform, diff, kind); break;
                        default: SpawnSaw(platform, diff, kind); break;
                    }
                    break;
            }
            if (before == _hazards.Count + _lasers.Count + _stompers.Count) SpawnSpikes(platform, diff, kind);
        }
    }
}
