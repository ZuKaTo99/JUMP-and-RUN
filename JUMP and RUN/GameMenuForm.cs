using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public class GameMenuForm : Form
    {
        internal static readonly Color Ink=Color.FromArgb(8,12,22), Card=Color.FromArgb(15,23,37), Accent=Color.FromArgb(70,225,235), Muted=Color.FromArgb(159,178,197);
        private readonly List<Font> _menuFonts=new List<Font>();
        private readonly MenuGamepadNavigation gamepadNavigation;
        protected Font MenuFont(float size, FontStyle style=FontStyle.Regular)
        {var font=new Font("Segoe UI",size,style);_menuFonts.Add(font);return font;}
        public GameMenuForm()
        {
            BackColor=Ink;ForeColor=Color.Gainsboro;Font=MenuFont(10);DoubleBuffered=true;
            AutoScaleMode=AutoScaleMode.Font;KeyPreview=true;
            gamepadNavigation=new MenuGamepadNavigation(this);
            GameWindowHooks.BeforeShow?.Invoke(this);
        }
        protected override bool ProcessCmdKey(ref Message message,Keys keyData)
        {
            Keys key=keyData & Keys.KeyCode;
            if((key==Keys.Enter || key==Keys.Escape) && GameWindowHooks.IsRepeatedKey(message))return true;
            return base.ProcessCmdKey(ref message,keyData);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            var area=Screen.FromControl(Owner??this).WorkingArea;
            var limit=new Size(Math.Max(320,area.Width-16),Math.Max(260,area.Height-16));
            if(MinimumSize.Width>limit.Width || MinimumSize.Height>limit.Height)
                MinimumSize=new Size(Math.Min(MinimumSize.Width,limit.Width),Math.Min(MinimumSize.Height,limit.Height));
            Size=new Size(Math.Min(Width,limit.Width),Math.Min(Height,limit.Height));
            Location=new Point(Math.Max(area.Left,Math.Min(Left,area.Right-Width)),Math.Max(area.Top,Math.Min(Top,area.Bottom-Height)));
        }
        protected MenuButton MenuAction(string text, string name, bool primary=false)
        {
            return new MenuButton {Text=text,Name=name,AccessibleName=text.Replace("&",""),Dock=DockStyle.Fill,
                Font=MenuFont(11,FontStyle.Bold),Primary=primary,Margin=new Padding(0,0,0,8),MinimumSize=new Size(0,38)};
        }
        protected Label MenuLabel(string text, float size=10, bool heading=false)
        {return new Label {Text=text,AutoSize=true,ForeColor=heading?Accent:Muted,Font=MenuFont(size,heading?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(0,6,0,6)};}
        protected Panel MenuSearch(TextBox input,string title)
        {
            var panel=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0,4,14,4)};
            panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,104));panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            var label=new Label {Text=title,Name="searchCaption",Dock=DockStyle.Fill,AutoSize=false,ForeColor=Muted,Font=MenuFont(10),TextAlign=ContentAlignment.MiddleLeft,Margin=Padding.Empty};
            input.Dock=DockStyle.Fill;input.Font=MenuFont(11);input.BackColor=Card;input.ForeColor=Color.Gainsboro;input.AccessibleName=title;
            input.Margin=new Padding(0,3,0,0);panel.Controls.Add(label,0,0);panel.Controls.Add(input,1,0);return panel;
        }
        protected Panel MenuHeading(string title,string subtitle)
        {
            var panel=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute,48));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            var heading=MenuLabel(title,22,true);var detail=MenuLabel(subtitle);
            foreach(var label in new[]{heading,detail}){label.AutoSize=false;label.Dock=DockStyle.Fill;label.Margin=Padding.Empty;label.TextAlign=ContentAlignment.MiddleLeft;}
            panel.Controls.Add(heading,0,0);panel.Controls.Add(detail,0,1);return panel;
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing)gamepadNavigation?.Dispose();
            base.Dispose(disposing);
            if(disposing){foreach(var font in _menuFonts)font.Dispose();_menuFonts.Clear();}
        }
    }

    public sealed class MenuButton : Button
    {
        public bool Primary {get;set;}
        private bool _hover,_pressed;
        public MenuButton()
        {
            FlatStyle=FlatStyle.Flat;UseVisualStyleBackColor=false;BackColor=GameMenuForm.Card;ForeColor=Color.Gainsboro;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnMouseEnter(EventArgs e){_hover=true;base.OnMouseEnter(e);Invalidate();}
        protected override void OnMouseLeave(EventArgs e){_hover=_pressed=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){_pressed=e.Button==MouseButtons.Left;base.OnMouseDown(e);Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){_pressed=false;base.OnMouseUp(e);Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
        protected override void OnLostFocus(EventArgs e){_pressed=false;base.OnLostFocus(e);Invalidate();}
        protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            Color fill=!Enabled?Color.FromArgb(18,23,32):_pressed?Color.FromArgb(29,72,86):_hover?Color.FromArgb(26,49,66):Primary?Color.FromArgb(21,62,75):BackColor;
            using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,ClientRectangle);
            using(var pen=new Pen(Primary || Focused?GameMenuForm.Accent:Color.FromArgb(52,70,89)))e.Graphics.DrawRectangle(pen,0,0,Width-1,Height-1);
            var rect=ClientRectangle;rect.Inflate(-12,-4);
            TextRenderer.DrawText(e.Graphics,Text,Font,rect,Enabled?ForeColor:Color.FromArgb(102,116,132),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|(ShowKeyboardCues?0:TextFormatFlags.HidePrefix));
            if(Focused && Enabled){rect.Inflate(-3,-3);ControlPaint.DrawFocusRectangle(e.Graphics,rect,GameMenuForm.Accent,fill);}
        }
    }

    internal sealed class RunnerMenuHero : Panel
    {
        private readonly Font _title=new Font("Segoe UI",31,FontStyle.Bold),_small=new Font("Segoe UI",10,FontStyle.Bold);
        private ImageAttributes _tint;
        internal RunnerMenuHero()
        {DoubleBuffered=true;BackColor=GameMenuForm.Card;GameArt.Prepare();RefreshAppearance();}
        internal void RefreshAppearance()
        {
            if(IsDisposed || Disposing)return;
            _tint?.Dispose();var skin=ShopCatalog.Get(AppSettings.EquippedSkinId)??ShopCatalog.Get("skin_default");
            _tint=GameArt.CreateTint(skin.Primary);Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);if(Width<2 || Height<2)return;
            using(var gradient=new LinearGradientBrush(ClientRectangle,Color.FromArgb(14,32,49),GameMenuForm.Ink,LinearGradientMode.Vertical))e.Graphics.FillRectangle(gradient,ClientRectangle);
            var panorama=GameArt.CityPanorama;int artHeight=Height/2,artWidth=artHeight*panorama.Width/panorama.Height;
            e.Graphics.DrawImage(panorama,new Rectangle((Width-artWidth)/2,Height-artHeight,artWidth,artHeight));
            e.Graphics.DrawString("JUMP\n& RUN",_title,Brushes.White,new PointF(24,22));
            using(var accent=new SolidBrush(GameMenuForm.Accent))e.Graphics.DrawString("ACHT WELTEN. EIN RUN.",_small,accent,26,142);
            float height=Math.Min(220,Math.Max(100,Height-235));
            GameArt.DrawRunnerPreview(e.Graphics,new RectangleF(Width*0.22f,Height-height-54,Width*0.56f,height),0,_tint);
            e.Graphics.DrawLine(Pens.DarkCyan,24,Height-44,Width-24,Height-44);
            e.Graphics.DrawString(AppSettings.AutoRun?"HARDCORE · AUTO-RUN":"NORMAL · FREIE BEWEGUNG",_small,Brushes.Silver,24,Height-32);
        }
        protected override void Dispose(bool disposing)
        {if(disposing){_title.Dispose();_small.Dispose();_tint?.Dispose();}base.Dispose(disposing);}
    }
}
