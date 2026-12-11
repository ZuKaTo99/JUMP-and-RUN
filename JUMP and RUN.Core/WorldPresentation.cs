using System;
using System.Drawing;

namespace JUMP_and_RUN
{
    public enum WorldSprite {Platform,BonusPlatform,Fragile,Moving,Ice,Spikes,CeilingSpikes,Saw,Pillar,Laser,Stomper,Pad,Coin,BonusPrize,Magnet,Shield,Multiplier,Checkpoint,Runner,Fireball}
    public interface IWorldRenderer
    {
        void Begin(float camera,int theme,int nextTheme,float blend,float time);
        void Sprite(WorldSprite kind,RectangleF rect,int frame,int color,float amount,bool active);
        void Particle(float x,float y,float size,int color,float opacity);
    }
    public partial class Form1
    {
        public string EventName=>_eventCompleteTimer>0?EventDoneTitle(_eventCompleteKind):!EventIsVisible?"":_activeEvent==RunEventKind.Wind?"WIND-PHASE":_activeEvent==RunEventKind.LaserPhase?"LASER-PHASE":"STOMPER-PHASE";
        public float EventProgress=>RunEventProgress();
        public float DashReady=>1-Math.Min(1,_dashCooldown/DashCooldownTime);
        public void DrawWorld(IWorldRenderer renderer)
        {
            float blend=Clamp((CurrentRunMeters()%MetersPerTheme-(MetersPerTheme-25))/25,0,1);
            renderer.Begin(RenderCameraX,_bgTheme,(_bgTheme+1)%ThemeCount,blend,_bgTime);
            for(int i=1;i<_platforms.Count;i++)renderer.Sprite(IsIcePlatform(_platforms[i])?WorldSprite.Ice:WorldSprite.Platform,_platforms[i],0,0,0,true);
            foreach(var p in _topPlatforms)renderer.Sprite(WorldSprite.BonusPlatform,p,0,0,0,true);
            foreach(var p in _fallingPlatforms)renderer.Sprite(WorldSprite.Fragile,p.Rect,0,0,p.Triggered?p.Timer/p.Delay:0,true);
            foreach(var p in _movingPlatforms)renderer.Sprite(WorldSprite.Moving,p.Rect,0,0,0,true);
            foreach(var h in _hazards)
            {
                var kind=h.Kind==HazardKind.Saw?WorldSprite.Saw:h.Kind==HazardKind.Pillar?WorldSprite.Pillar:h.Kind==HazardKind.CeilingSpikes?WorldSprite.CeilingSpikes:WorldSprite.Spikes;
                renderer.Sprite(kind,h.Rect,0,0,_bgTime,true);
            }
            foreach(var l in _lasers)renderer.Sprite(WorldSprite.Laser,l.Rect,0,0,l.Timer,l.IsOn);
            foreach(var s in _stompers)renderer.Sprite(WorldSprite.Stomper,s.Rect,0,0,s.Timer,s.IsHazardNow());
            foreach(var p in _pads)renderer.Sprite(WorldSprite.Pad,p.Rect,0,0,0,true);
            foreach(var c in _coins)renderer.Sprite(WorldSprite.Coin,c.Rect,(int)(_bgTime*10)%8,0,c.Bonus?1:0,true);
            foreach(var b in _topBonuses)renderer.Sprite(WorldSprite.BonusPrize,b.Rect,0,0,_bgTime,true);
            foreach(var p in _powerups)renderer.Sprite(p.Kind==PowerUpKind.Magnet?WorldSprite.Magnet:p.Kind==PowerUpKind.Shield?WorldSprite.Shield:WorldSprite.Multiplier,p.Rect,0,0,_bgTime,true);
            foreach(var c in _checkpoints)renderer.Sprite(WorldSprite.Checkpoint,c.Rect,0,0,0,c.Id==_activeCheckpointId);
            for(int i=1;i<_trail.Count;i++)
            {
                var t=_trail[i];renderer.Particle(t.X,t.Y,6,_trailA.ToArgb(),t.Life/.55f*.6f);
            }
            int frame=onGround?(Math.Abs(velX)>25?(int)(_bgTime*12)%4:4):(velY<0?6:7);
            renderer.Sprite(WorldSprite.Runner,new RectangleF(RenderPlayerX,RenderPlayerY,playerW,playerH),frame,_skinColor.ToArgb(),_runnerFacesLeft?-1:1,invulnTimer<=0 || (int)(_bgTime*14)%2==0);
            foreach(var p in _particles)renderer.Particle(p.X,p.Y,p.Size,p.Color.ToArgb(),Math.Min(1,p.Life*2));
            foreach(var f in _fireballs)renderer.Sprite(WorldSprite.Fireball,new RectangleF(f.X-f.Size,f.Y-f.Size,f.Size*2,f.Size*2),0,0,Math.Min(1,f.Life),true);
        }
        internal string[] MissionDescriptions()
        {
            var rows=new string[_runMissions.Count];
            for(int i=0;i<rows.Length;i++)
            {
                var m=_runMissions[i];rows[i]=(m.Completed?"✓ ":m.Failed?"× ":"• ")+MissionTitle(m.Kind)+"  "+Math.Min(MissionProgress(m.Kind,Meters),MissionTarget(m.Kind))+"/"+MissionTarget(m.Kind);
            }
            return rows;
        }
    }
}
