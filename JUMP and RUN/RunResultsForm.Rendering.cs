using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed partial class RunResultsForm
    {
        private static readonly Color Gold=Color.FromArgb(255,204,102);
        private Bitmap _backdrop,_portrait;
        private Size _artSize;
        private int _artHeroHeight;
        private Rectangle _characterRect, _robotRect;
        private RectangleF _characterOrbit, _platformSurface;
        private Color _characterAccent;
        private readonly SolidBrush _fill=new SolidBrush(Color.White);
        private readonly Pen _line=new Pen(Color.White,1.5f);
        private GraphicsPath[] _statIcons;
        private GraphicsPath _distanceIcon,_coinIcon,_recordIcon,_recordBadge;
        private static readonly string[] StatLabels={"Checkpoints","Events","Missionen","Münzserie","Tode"};

        private static GraphicsPath Rounded(RectangleF r,float radius)
        {
            var path=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
            if(d<=0)return path;
            path.AddArc(r.X,r.Y,d,d,180,90);path.AddArc(r.Right-d,r.Y,d,d,270,90);
            path.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);path.AddArc(r.X,r.Bottom-d,d,d,90,90);path.CloseFigure();
            return path;
        }

        private static GraphicsPath Symbol(int kind,RectangleF destination)
        {
            var p=new GraphicsPath();
            switch(kind)
            {
                case 0:
                    p.AddEllipse(2,15,5,5);p.StartFigure();p.AddBezier(5,15,5,8,19,17,19,7);p.StartFigure();p.AddEllipse(16,2,5,5);break;
                case 1:
                    p.AddPolygon(new[]{new PointF(13,1),new PointF(5,13),new PointF(11,13),new PointF(9,23),new PointF(20,9),new PointF(13,9)});break;
                case 2:
                    p.AddEllipse(2,2,20,20);p.StartFigure();p.AddEllipse(7,7,10,10);p.StartFigure();p.AddEllipse(11,11,2,2);break;
                case 3:
                    p.AddArc(2,3,11,14,55,270);p.StartFigure();p.AddArc(11,7,11,14,235,270);p.StartFigure();p.AddLine(8,15,16,9);break;
                case 4:
                    p.AddArc(3,2,18,17,180,180);p.AddLine(21,10,20,16);p.AddLine(20,16,17,16);p.AddLine(17,16,17,22);
                    p.AddLine(17,22,7,22);p.AddLine(7,22,7,16);p.AddLine(7,16,4,16);p.CloseFigure();
                    p.StartFigure();p.AddEllipse(7,9,3,4);p.StartFigure();p.AddEllipse(14,9,3,4);break;
                case 5:
                    p.AddLine(6,2,18,2);p.AddLine(18,2,17,12);p.AddBezier(17,12,16,18,8,18,7,12);p.CloseFigure();
                    p.StartFigure();p.AddBezier(6,5,-1,3,0,14,8,12);p.StartFigure();p.AddBezier(18,5,25,3,24,14,16,12);
                    p.StartFigure();p.AddLine(12,17,12,22);p.AddLine(6,22,18,22);break;
                case 6:
                    p.AddLines(new[]{new PointF(2,11),new PointF(12,3),new PointF(22,11)});p.StartFigure();
                    p.AddLines(new[]{new PointF(5,10),new PointF(5,22),new PointF(10,22),new PointF(10,15),new PointF(15,15),new PointF(15,22),new PointF(20,22),new PointF(20,10)});break;
                case 7:
                    p.AddArc(3,4,18,18,215,295);p.StartFigure();p.AddLines(new[]{new PointF(2,2),new PointF(3,10),new PointF(11,8)});break;
                case 8:
                    p.AddEllipse(2,2,13,16);p.StartFigure();p.AddArc(7,7,14,15,270,270);p.StartFigure();p.AddLine(8,6,8,14);break;
                default:
                    p.AddRectangle(new Rectangle(3,3,6,6));p.StartFigure();p.AddRectangle(new Rectangle(15,3,6,6));
                    p.StartFigure();p.AddRectangle(new Rectangle(3,15,6,6));p.StartFigure();p.AddRectangle(new Rectangle(15,15,6,6));break;
            }
            using(var m=new Matrix(destination.Width/24f,0,0,destination.Height/24f,destination.X,destination.Y))p.Transform(m);
            return p;
        }

        private Rectangle StatRect(int index)
        {
            int gap=8,width=(_statsRect.Width-gap*4)/5;
            return new Rectangle(_statsRect.X+index*(width+gap),_statsRect.Y,width,_statsRect.Height);
        }

        private void PrepareArt()
        {
            if(_artSize==ClientSize && _artHeroHeight==_heroRect.Height)return;
            _backdrop?.Dispose();_portrait?.Dispose();_distanceIcon?.Dispose();_coinIcon?.Dispose();_recordIcon?.Dispose();_recordBadge?.Dispose();
            if(_statIcons!=null)foreach(var icon in _statIcons)icon.Dispose();
            _artSize=ClientSize;_artHeroHeight=_heroRect.Height;
            if(ClientSize.Width<1 || ClientSize.Height<1)return;
            PrepareCharacter();
            _backdrop=new Bitmap(ClientSize.Width,ClientSize.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(_backdrop))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Ink);
                var art=GameArt.EnvironmentPanorama(_result.Theme);
                using(var tint=new ImageAttributes())
                {
                    tint.SetColorMatrix(new ColorMatrix {Matrix00=.72f,Matrix11=.84f,Matrix22=1f,Matrix33=.9f,Matrix44=1});
                    float scale=Math.Max(ClientSize.Width/(float)art.Width,ClientSize.Height/(float)art.Height);
                    int horizon=_heroRect.Bottom+_distanceRect.Height/2;
                    var target=new Rectangle((int)((ClientSize.Width-art.Width*scale)/2),horizon-(int)(art.Height*scale),(int)(art.Width*scale),(int)(art.Height*scale));
                    g.DrawImage(art,target,0,0,art.Width,art.Height,GraphicsUnit.Pixel,tint);
                }
                using(var shade=new LinearGradientBrush(ClientRectangle,Color.FromArgb(75,Ink),Color.FromArgb(240,Ink),90f))g.FillRectangle(shade,ClientRectangle);
                using(var shade=new LinearGradientBrush(_heroRect,Color.FromArgb(210,Ink),Color.FromArgb(12,Ink),0f))g.FillRectangle(shade,_heroRect);
                using(var grid=new Pen(Color.FromArgb(16,Accent)))
                    for(int x=-ClientSize.Height;x<ClientSize.Width;x+=76)g.DrawLine(grid,x,0,x+ClientSize.Height/2,ClientSize.Height);
                using(var plate=new SolidBrush(Color.FromArgb(220,16,29,44)))
                using(var edge=new Pen(Color.FromArgb(45,Accent)))
                {
                    foreach(var rect in new[]{_distanceRect,_coinsRect})using(var path=Rounded(rect,9)){g.FillPath(plate,path);g.DrawPath(edge,path);}
                    for(int i=0;i<5;i++)using(var path=Rounded(StatRect(i),8)){g.FillPath(plate,path);}
                }
                using(var beam=new Pen(Color.FromArgb(92,Accent),1.5f))
                {
                    g.DrawLine(beam,_heroRect.X+10,_heroRect.Y+7,_heroRect.X+_heroRect.Width/3,_heroRect.Y+7);
                }
                DrawCharacterStage(g);
            }
            _statIcons=new GraphicsPath[5];
            for(int i=0;i<5;i++){var r=StatRect(i);int size=r.Height<80?18:22;_statIcons[i]=Symbol(i,new RectangleF(r.X+13,r.Y+10,size,size));}
            _distanceIcon=Symbol(0,new RectangleF(_distanceRect.X+15,_distanceRect.Y+12,19,19));
            _coinIcon=Symbol(8,new RectangleF(_coinsRect.X+15,_coinsRect.Y+12,19,19));
            var badge=new RectangleF(_heroRect.X+22,_heroRect.Bottom-36,Math.Min(310,_heroRect.Width*.58f),28);
            _recordIcon=Symbol(5,new RectangleF(badge.X+10,badge.Y+5,18,18));_recordBadge=Rounded(badge,6);
        }

        private void PrepareCharacter()
        {
            int left=_heroRect.X+(int)(_heroRect.Width*.68f),width=_heroRect.Right-left;
            int footMargin=_heroRect.Height<180?18:25;
            int height=Math.Min(330,Math.Max(1,_heroRect.Height-footMargin-6));
            int footY=_heroRect.Top+(_heroRect.Height-height-footMargin)/2+height;
            _characterRect=new Rectangle(left+12,footY-height,Math.Max(1,width-24),height);
            _characterAccent=Blend(Accent,Color.FromArgb(_result.SkinArgb),.42f);
            // Render at display resolution with no transparent atlas padding.
            _portrait=new Bitmap(_characterRect.Width,_characterRect.Height,PixelFormat.Format32bppPArgb);
            using(var g=Graphics.FromImage(_portrait))
            using(var tint=GameArt.CreateTint(Color.FromArgb(_result.SkinArgb)))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                _robotRect=GameArt.DrawRunnerPortrait(g,new Rectangle(Point.Empty,_portrait.Size),4,tint);
                _robotRect.Offset(_characterRect.Location);
            }
            float center=_robotRect.X+_robotRect.Width*.5f;
            float diameter=Math.Min(width-26,_robotRect.Height*.98f);
            _characterOrbit=new RectangleF(center-diameter*.5f,_robotRect.Y+_robotRect.Height*.49f-diameter*.5f,diameter,diameter);
            float platformWidth=Math.Min(width-16,Math.Max(_robotRect.Width*1.32f,width*.7f));
            float platformHeight=_heroRect.Height<180?12:19;
            _platformSurface=new RectangleF(center-platformWidth*.5f,_robotRect.Bottom-platformHeight*.38f,platformWidth,platformHeight);
        }

        private void DrawCharacterStage(Graphics g)
        {
            using(var halo=new GraphicsPath())
            {
                var area=_characterOrbit;area.Inflate(14,14);halo.AddEllipse(area);
                using(var glow=new PathGradientBrush(halo))
                {glow.CenterColor=Color.FromArgb(62,_characterAccent);glow.SurroundColors=new[]{Color.Transparent};g.FillPath(glow,halo);}
            }
            using(var ring=new Pen(Color.FromArgb(95,_characterAccent),1.2f))
            {
                g.DrawArc(ring,_characterOrbit,204,120);g.DrawArc(ring,_characterOrbit,24,120);
                var inner=_characterOrbit;inner.Inflate(-6,-6);ring.Color=Color.FromArgb(28,_characterAccent);g.DrawEllipse(ring,inner);
            }
            var surface=_platformSurface;
            using(var halo=new GraphicsPath())
            {
                halo.AddEllipse(surface.X-12,surface.Y-8,surface.Width+24,surface.Height+24);
                using(var glow=new PathGradientBrush(halo))
                {glow.CenterColor=Color.FromArgb(85,_characterAccent);glow.SurroundColors=new[]{Color.Transparent};g.FillPath(glow,halo);}
            }
            var lower=surface;lower.Y+=6;
            using(var wall=new GraphicsPath())
            using(var fill=new LinearGradientBrush(new RectangleF(surface.X,surface.Y,surface.Width,surface.Height+7),Color.FromArgb(29,55,72),Color.FromArgb(8,18,30),90f))
            using(var rim=new Pen(Color.FromArgb(135,_characterAccent),1.3f))
            {
                wall.AddArc(surface,0,180);wall.AddArc(lower,180,-180);wall.CloseFigure();
                g.FillPath(fill,wall);g.DrawArc(rim,lower,5,170);
            }
            using(var top=new LinearGradientBrush(surface,Color.FromArgb(49,77,92),Color.FromArgb(14,28,40),90f))g.FillEllipse(top,surface);
            using(var rim=new Pen(Color.FromArgb(180,_characterAccent),1.4f))
            {
                g.DrawEllipse(rim,surface);
                var inner=surface;inner.Inflate(-surface.Width*.08f,-surface.Height*.2f);
                rim.Color=Color.FromArgb(65,_characterAccent);g.DrawEllipse(rim,inner);
                for(int i=1;i<=3;i++)
                {
                    float x=surface.X+surface.Width*(.2f+i*.15f);
                    g.DrawLine(rim,x,lower.Bottom-2,x+surface.Width*.065f,lower.Bottom-2);
                }
            }
        }

        private void DrawCharacter(Graphics g)
        {
            // Keep the feet anchored while the platform light moves.
            g.DrawImageUnscaled(_portrait,_characterRect.Location);
            float pulse=.68f+.18f*(float)Math.Sin(_watch.Elapsed.TotalSeconds*1.9);
            _line.Color=Color.FromArgb((int)(170*pulse),_characterAccent);
            g.DrawArc(_line,_platformSurface,15,150);
            double angle=_watch.Elapsed.TotalSeconds*.3-1.1;
            float x=_characterOrbit.X+_characterOrbit.Width*(.5f+.5f*(float)Math.Cos(angle));
            float y=_characterOrbit.Y+_characterOrbit.Height*(.5f+.5f*(float)Math.Sin(angle));
            _fill.Color=Color.FromArgb((int)(38*pulse),_characterAccent);g.FillEllipse(_fill,x-5,y-5,10,10);
            _fill.Color=Color.FromArgb((int)(210*pulse),_characterAccent);g.FillEllipse(_fill,x-1.5f,y-1.5f,3,3);
        }

        private static Color Blend(Color a,Color b,float t)
        {t=Math.Max(0,Math.Min(1,t));return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}

        private void DrawLabel(Graphics g,string value,Font font,Color color,Rectangle rect,TextFormatFlags flags=TextFormatFlags.Left)
        {TextRenderer.DrawText(g,value??"",font,rect,color,flags|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);}

        private void DrawResults(Graphics g)
        {
            if(_backdrop==null)return;
            g.DrawImageUnscaled(_backdrop,0,0);g.SmoothingMode=SmoothingMode.AntiAlias;
            bool compact=_headerRect.Height<45;
            DrawLabel(g,"RUN ABGESCHLOSSEN",_headingFont,Color.FromArgb(220,245,250),new Rectangle(_headerRect.X,_headerRect.Y,_headerRect.Width*2/3,_headerRect.Height));
            DrawLabel(g,_playerModeText,_smallFont,Muted,
                new Rectangle(_headerRect.X+_headerRect.Width*2/3,_headerRect.Y,_headerRect.Width/3,_headerRect.Height),TextFormatFlags.Right);
            int scoreWidth=(int)(_heroRect.Width*.68f),numberHeight=_scoreFont.Height+4;
            DrawLabel(g,"RUN-SCORE",_smallFont,Accent,new Rectangle(_heroRect.X+20,_heroRect.Y+12,scoreWidth-20,18),TextFormatFlags.HorizontalCenter);
            var scoreRect=new Rectangle(_heroRect.X+20,_heroRect.Y+30,scoreWidth-20,Math.Min(numberHeight,_heroRect.Height-83));
            DrawLabel(g,_scoreText,_scoreFont,Blend(Ink,Color.FromArgb(235,249,255),_intro),scoreRect,TextFormatFlags.HorizontalCenter);
            if(_penaltyText.Length>0)DrawLabel(g,_penaltyText,_smallFont,Muted,new Rectangle(scoreRect.X,scoreRect.Bottom-2,scoreRect.Width,19),TextFormatFlags.HorizontalCenter);
            DrawCharacter(g);
            if(_record!=null && _record.NewScoreRecord)
            {
                float pulse=.65f+.2f*(float)Math.Sin(_watch.Elapsed.TotalSeconds*2.7);
                _fill.Color=Color.FromArgb((int)(85*pulse),Accent);g.FillPath(_fill,_recordBadge);
                _line.Color=Color.FromArgb((int)(225*pulse),Accent);g.DrawPath(_line,_recordBadge);g.DrawPath(_line,_recordIcon);
                DrawLabel(g,_record.HasPreviousRun?"NEUER SCORE-REKORD":"ERSTE BESTLEISTUNG",_badgeFont,Accent,
                    new Rectangle(_heroRect.X+58,_heroRect.Bottom-36,Math.Min(268,scoreWidth-50),28));
            }
            _line.Color=Accent;g.DrawPath(_line,_distanceIcon);_line.Color=Gold;g.DrawPath(_line,_coinIcon);
            DrawLabel(g,"DISTANZ",_smallFont,Muted,new Rectangle(_distanceRect.X+42,_distanceRect.Y+8,_distanceRect.Width-54,24));
            DrawLabel(g,"VERDIENT",_smallFont,Gold,new Rectangle(_coinsRect.X+42,_coinsRect.Y+8,_coinsRect.Width-186,24));
            int metricTop=compact?29:30,metricHeight=compact?31:36;
            DrawLabel(g,_distanceText,compact?_metricSmall:_metricFont,Color.White,new Rectangle(_distanceRect.X+15,_distanceRect.Y+metricTop,_distanceRect.Width-30,metricHeight));
            DrawLabel(g,_coinText,compact?_metricSmall:_metricFont,Gold,new Rectangle(_coinsRect.X+15,_coinsRect.Y+metricTop,_coinsRect.Width-30,metricHeight));
            if(!compact && _record!=null && _record.NewDistanceRecord)
                DrawLabel(g,_distanceRecordText,_smallFont,Accent,
                    new Rectangle(_distanceRect.X+16,_distanceRect.Bottom-23,_distanceRect.Width-28,19));
            for(int i=0;i<5;i++)
            {
                var r=StatRect(i);_line.Color=i==2?Accent:Color.FromArgb(120,186,211);g.DrawPath(_line,_statIcons[i]);
                DrawLabel(g,_statTexts[i],compact?_statSmall:_statFont,Color.White,new Rectangle(r.X+38,r.Y+5,r.Width-47,compact?32:40),TextFormatFlags.HorizontalCenter);
                DrawLabel(g,StatLabels[i],_smallFont,Muted,new Rectangle(r.X+8,r.Bottom-28,r.Width-16,20),TextFormatFlags.HorizontalCenter);
                if(i==2)
                {
                    _fill.Color=Color.FromArgb(38,57,76);g.FillRectangle(_fill,r.X+10,r.Bottom-6,r.Width-20,3);
                    _fill.Color=Accent;float progress=_result.MissionsTotal==0?0:Math.Min(1,_result.MissionsCompleted/(float)_result.MissionsTotal)*_intro;
                    g.FillRectangle(_fill,r.X+10,r.Bottom-6,(r.Width-20)*progress,3);
                }
            }
            if(_honors.Count>0)DrawLabel(g,"DEINE ERFOLGE",_labelFont,Gold,new Rectangle(_honorsRect.X,_honorsRect.Y,_honorsRect.Width-170,25));
            DrawLabel(g,_statusText,_smallFont,_record!=null && _record.Eligible&&!_record.Saved?Gold:Muted,
                new Rectangle(_footerRect.X,_footerRect.Bottom+2,_footerRect.Width-(_retrySave.Visible?170:0),18));
        }

        private void DisposeArt()
        {
            _backdrop?.Dispose();_portrait?.Dispose();_distanceIcon?.Dispose();_coinIcon?.Dispose();_recordIcon?.Dispose();_recordBadge?.Dispose();
            if(_statIcons!=null)foreach(var icon in _statIcons)icon.Dispose();
            _fill.Dispose();_line.Dispose();
        }

        private sealed class ResultButton : Button
        {
            internal bool Primary;
            private int icon;
            internal int Icon {get=>icon;set{icon=value;Rebuild();}}
            private bool hover,pressed;
            private float mix;
            private GraphicsPath shape,symbol;
            private readonly SolidBrush fill=new SolidBrush(Color.White);
            private readonly Pen edge=new Pen(Color.White,1.2f);
            internal ResultButton()
            {SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;BackColor=Ink;ForeColor=Color.White;}
            private void Rebuild()
            {
                shape?.Dispose();symbol?.Dispose();if(Width<2||Height<2)return;
                shape=new GraphicsPath();float cut=Math.Min(9,Height/4f);
                shape.AddPolygon(new[]{new PointF(cut,1),new PointF(Width-1,1),new PointF(Width-1,Height-cut),new PointF(Width-cut,Height-1),new PointF(1,Height-1),new PointF(1,cut)});
                int size=Height<30?13:19;symbol=Symbol(icon,new RectangleF(Height<30?9:20,(Height-size)/2f,size,size));
            }
            internal void Step(){float target=hover||Focused?1:0;float next=mix+(target-mix)*.35f;if(Math.Abs(next-mix)>.002f){mix=next;Invalidate();}}
            protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Rebuild();}
            protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
            protected override void OnMouseLeave(EventArgs e){hover=pressed=false;base.OnMouseLeave(e);Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){pressed=e.Button==MouseButtons.Left;base.OnMouseDown(e);Invalidate();}
            protected override void OnMouseUp(MouseEventArgs e){pressed=false;base.OnMouseUp(e);Invalidate();}
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);mix=1;Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
            protected override void OnPaint(PaintEventArgs e)
            {
                if(shape==null)return;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                Color start=Primary?Color.FromArgb(15,118,137):Color.FromArgb(15,28,44);
                fill.Color=Blend(start,pressed?Color.FromArgb(17,91,111):Color.FromArgb(30,151,167),mix*(Primary ? .8f : .5f));g.FillPath(fill,shape);
                edge.Color=Primary||Focused?Accent:Blend(Color.FromArgb(53,78,100),Accent,mix);g.DrawPath(edge,shape);
                if(symbol!=null){edge.Color=Enabled?Color.FromArgb(215,244,249):Muted;g.DrawPath(edge,symbol);}
                var rect=new Rectangle(Height<30?29:45,1,Math.Max(1,Width-(Height<30?34:53)),Height-2);
                TextRenderer.DrawText(g,Text,Font,rect,Enabled?Color.White:Muted,TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis);
                if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(8,6,Math.Max(1,Width-16),Math.Max(1,Height-12)),Accent,fill.Color);
            }
            protected override void Dispose(bool disposing){if(disposing){shape?.Dispose();symbol?.Dispose();fill.Dispose();edge.Dispose();}base.Dispose(disposing);}
        }

        private sealed class HonorButton : Button
        {
            private Honor item;
            private float intro=1;
            private bool hover;
            internal Font SmallFont;
            private GraphicsPath shape,symbol;
            private readonly SolidBrush fill=new SolidBrush(Color.White);
            private readonly Pen edge=new Pen(Color.White,1.2f);
            internal Honor Item {get=>item;set{item=value;Rebuild();Invalidate();}}
            internal HonorButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);FlatStyle=FlatStyle.Flat;BackColor=Ink;}
            internal void Step(float value){if(Math.Abs(intro-value)>.002f){intro=value;Invalidate();}}
            private void Rebuild(){shape?.Dispose();symbol?.Dispose();if(Width<2||Height<2)return;shape=Rounded(new Rectangle(1,1,Width-2,Height-2),7);symbol=Symbol(item?.Icon??5,new RectangleF(12,(Height-24)/2f,24,24));}
            protected override void OnSizeChanged(EventArgs e){base.OnSizeChanged(e);Rebuild();}
            protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
            protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
            protected override void OnMouseEnter(EventArgs e){hover=true;base.OnMouseEnter(e);Invalidate();}
            protected override void OnMouseLeave(EventArgs e){hover=false;base.OnMouseLeave(e);Invalidate();}
            protected override void OnPaint(PaintEventArgs e)
            {
                if(shape==null||item==null)return;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
                fill.Color=Blend(Ink,Focused||hover?Color.FromArgb(34,54,67):Color.FromArgb(24,30,39),intro);g.FillPath(fill,shape);
                edge.Color=Color.FromArgb((int)((Focused||hover?230:125)*intro),item.Color);g.DrawPath(edge,shape);
                fill.Color=Color.FromArgb((int)(28*intro),item.Color);g.FillEllipse(fill,7,(Height-34)/2f,34,34);
                edge.Color=Color.FromArgb((int)(240*intro),item.Color);g.DrawPath(edge,symbol);
                var title=new Rectangle(47,Height<65?4:9,Math.Max(1,Width-55),23);
                TextRenderer.DrawText(g,item.Title,Font,title,Color.Gainsboro,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                title.Y+=22;title.Height=16;TextRenderer.DrawText(g,item.Kind,SmallFont??Font,title,item.Color,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
                if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Math.Max(1,Width-10),Math.Max(1,Height-10)),item.Color,fill.Color);
            }
            protected override void Dispose(bool disposing){if(disposing){shape?.Dispose();symbol?.Dispose();fill.Dispose();edge.Dispose();}base.Dispose(disposing);}
        }

        internal sealed class DetailsForm : GameMenuForm
        {
            private readonly MenuListView list=new MenuListView();
            private readonly Label detail=new Label();
            private readonly Panel total=new Panel {Dock=DockStyle.Fill};
            private string[] descriptions;
            internal DetailsForm(string title,string player)
            {
                Text=title;ClientSize=new Size(650,490);MinimumSize=new Size(500,380);StartPosition=FormStartPosition.CenterParent;
                var root=new TableLayoutPanel {Dock=DockStyle.Fill,Padding=new Padding(24,16,24,16),ColumnCount=1,RowCount=5};
                foreach(int h in new[]{76})root.RowStyles.Add(new RowStyle(SizeType.Absolute,h));
                root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.Absolute,48));root.RowStyles.Add(new RowStyle(SizeType.Absolute,64));root.RowStyles.Add(new RowStyle(SizeType.Absolute,46));
                root.Controls.Add(MenuHeading(title,player),0,0);list.Dock=DockStyle.Fill;list.Font=MenuFont(11);list.AccessibleName=title;
                list.Columns.Add("Erfolg");list.Columns.Add("Kategorie",170);list.SizeChanged+=(_,__)=>Fit();root.Controls.Add(list,0,1);
                detail.Dock=DockStyle.Fill;detail.ForeColor=Muted;detail.TextAlign=ContentAlignment.MiddleLeft;root.Controls.Add(detail,0,2);root.Controls.Add(total,0,3);
                var back=MenuAction("Zurück","resultDetailsBack",true);back.Dock=DockStyle.Right;back.Width=150;back.Click+=(_,__)=>Close();root.Controls.Add(back,0,4);
                Controls.Add(root);AcceptButton=CancelButton=back;
                list.SelectedIndexChanged+=(_,__)=>{int i=list.SelectedIndices.Count==0?-1:list.SelectedIndices[0];detail.Text=descriptions!=null&&i>=0?descriptions[i]:"";};
                Shown+=(_,__)=>{Fit();list.Focus();};
            }
            private void Fit(){if(list.Columns.Count==2){list.Columns[1].Width=Math.Min(190,list.ClientSize.Width/3);list.Columns[0].Width=Math.Max(100,list.ClientSize.Width-list.Columns[1].Width-24);}}
            internal void AddRows(string[] titles,string[] values,string[] details)
            {
                descriptions=details;list.BeginUpdate();list.Items.Clear();
                for(int i=0;i<titles.Length;i++){var row=new ListViewItem(titles[i]);row.SubItems.Add(values[i]);list.Items.Add(row);}list.EndUpdate();
                if(details==null){list.Columns[0].Text="Münzquelle";list.Columns[1].Text="Münzen";list.Columns[1].TextAlign=HorizontalAlignment.Right;detail.Text="Alle Münzquellen dieses Runs.";}
                else {total.Visible=false;((TableLayoutPanel)Controls[0]).RowStyles[3].Height=0;}
            }
            internal void SetTotal(Control value){total.Controls.Add(value);}
            internal void SelectRow(int index){if(list.Items.Count>0){index=Math.Max(0,Math.Min(list.Items.Count-1,index));list.Items[index].Selected=true;list.Items[index].Focused=true;}}
            protected override bool ProcessCmdKey(ref Message message,Keys keyData)
            {if((keyData & Keys.KeyCode)==Keys.Enter && list.ContainsFocus)return true;return base.ProcessCmdKey(ref message,keyData);}
        }
    }
}
