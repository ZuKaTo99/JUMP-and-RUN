using System;
using System.Collections.Generic;
using System.Drawing;

namespace JUMP_and_RUN
{
    public partial class Form1
    {
        private void PopulateBonusCoins(RectangleF basis,int firstUpper,bool coinRush)
        {
            // Erst den ganzen Weg samt Gefahren bauen, dann sichere Flugbahnen und
            // Laufreihen füllen. Lange Aufstiege bekommen proportional mehr Münzen.
            int firstCoin=_coins.Count;
            RectangleF previous=basis;
            for(int i=firstUpper;i<_topPlatforms.Count;i++)
            {
                RectangleF platform=_topPlatforms[i];
                SpawnJumpCoinRoute(previous,platform,i==firstUpper,coinRush?7:6);
                int count=Math.Max(0,(int)((platform.Width-68f)/28f)+1);
                SpawnCoinLine(platform,count,platform.Left+26f);
                previous=platform;
            }
            for(int i=firstCoin;i<_coins.Count;i++)
            {var coin=_coins[i];coin.Bonus=true;_coins[i]=coin;}
        }

        private bool PlayerInBonusLane()
        {
            var actor=PlayerRect();
            foreach(var platform in _topPlatforms)
                if(actor.Right>platform.Left-playerW && actor.Left<platform.Right+playerW && actor.Bottom<=platform.Top+16f)
                    return true;
            return false;
        }

        private void SpawnMainCoinRoute(RectangleF from, RectangleF to, bool moving, bool falling, bool isEnd)
        {
            if (to.Left - runStartX < 420f) return;
            // Keine statischen Münzen über einer Fläche, die inzwischen wegfährt/einbricht.
            if (!moving && !falling && !_lastPlatformIsDynamic
                && (_encounterKind == EncounterKind.JumpRhythm || _encounterKind == EncounterKind.Stairs
                    || _encounterKind == EncounterKind.Intro || _encounterKind == EncounterKind.Recovery))
                SpawnJumpCoinRoute(from, to, false, 4);

            if (!moving && !falling && (isEnd || EncounterPressureStep(false) || _encounterKind == EncounterKind.Recovery))
            {
                if(!_lastPlatformIsDynamic)SpawnLandingCoins(from,to,isEnd?3:2);
                else SpawnStandingCoins(to,isEnd?3:2);
            }
        }

        private bool CoinBodySpaceClear(RectangleF coin)
        {
            var body = new RectangleF(coin.Left + coin.Width * 0.5f - playerW * 0.5f,
                coin.Top + coin.Height * 0.5f - playerH * 0.5f, playerW, playerH);
            body.Inflate(4f, 4f);
            foreach (var obstacle in ObstacleBounds())
                if (body.IntersectsWith(obstacle)) return false;
            return PickupSpaceClear(coin);
        }

        private void SpawnStandingCoins(RectangleF platform, int count)
        {
            SpawnCoinLine(platform,count,platform.Left+26f);
        }

        private void SpawnLandingCoins(RectangleF from,RectangleF platform,int count)
        {
            float landingCenter=JumpLandingCenter(from,platform);
            if(float.IsNaN(landingCenter))return;
            float maxStart=platform.Right-24f-18f-Math.Max(0,count-1)*28f;
            if(maxStart<platform.Left+26f)return;
            SpawnCoinLine(platform,count,Clamp(landingCenter-3f,platform.Left+26f,maxStart));
        }

        private float JumpLandingCenter(RectangleF from,RectangleF to)
        {
            var trajectory=CoinJumpTrajectory(from,to,false);
            if(trajectory.Count==0)return float.NaN;
            float speed=SpeedAtMeters((from.Right-runStartX)/PxPerMeter);
            return from.Right-playerW*0.5f-12f+speed*trajectory[trajectory.Count-1].X;
        }

        private void SpawnCoinLine(RectangleF platform,int count,float start)
        {
            for (int i = 0; i < count; i++)
            {
                var coin = new RectangleF(start + i * 28f, platform.Top - 31f, 18f, 18f);
                if (coin.Right <= platform.Right - 24f && CoinBodySpaceClear(coin)) SpawnCoin(coin.X, coin.Y, coin.Width);
            }
        }

        // Gleiche diskrete Schwerkraft wie im Spiel; die Münzen liegen am Körperzentrum
        // einer gehaltenen Sprungtaste, statt auf einer frei erfundenen Sinuskurve.
        private List<PointF> CoinJumpTrajectory(RectangleF from, RectangleF to, bool doubleJump)
        {
            var samples = new List<PointF>(180);
            float feet = from.Top, velocity = -JumpImpulse;
            for (int step = 0; step < 270; step++)
            {
                if (doubleJump && step == 50) velocity = -DoubleJumpImpulse;
                velocity += Gravity * (velocity > 0f ? FallGravityMultiplier : 1f) * FixedDt;
                feet += velocity * FixedDt;
                samples.Add(new PointF((step + 1) * FixedDt, feet - playerH * 0.5f));
                if (velocity > 0f && feet >= to.Top && (!doubleJump || step > 50)) return samples;
            }
            return new List<PointF>();
        }

        private void SpawnJumpCoinRoute(RectangleF from, RectangleF to, bool doubleJump, int count)
        {
            var samples = CoinJumpTrajectory(from, to, doubleJump);
            if (samples.Count < 20) return;
            float speed = SpeedAtMeters((from.Right - runStartX) / PxPerMeter);
            float flight = samples[samples.Count - 1].X;
            float takeoff = Clamp(to.Left + 46f - speed * flight, from.Left + 22f, from.Right - 18f);
            float landing = takeoff + speed * flight;
            if (landing < to.Left + 8f || landing > to.Right - 8f) return;

            // Eine Münzkette darf keine Gefahr überspielen. Zeitgesteuerte Gefahren
            // werden konservativ in ihrem gesamten Bewegungsbereich berücksichtigt.
            foreach (var obstacle in ObstacleBounds())
                for (int i = 0; i < samples.Count; i++)
                {
                    var point = samples[i];
                    var body = new RectangleF(takeoff + speed * point.X - playerW * 0.5f,
                        point.Y - playerH * 0.5f, playerW, playerH);
                    if (body.IntersectsWith(obstacle)) return;
                }

            for (int i = 0; i < count; i++)
            {
                float fraction = 0.22f + i * 0.56f / Math.Max(1, count - 1);
                var point = samples[Math.Min(samples.Count - 1, (int)(samples.Count * fraction))];
                var coin = new RectangleF(takeoff + speed * point.X - 9f, point.Y - 9f, 18f, 18f);
                if (CoinBodySpaceClear(coin)) SpawnCoin(coin.X, coin.Y, coin.Width);
            }
        }
    }
}
