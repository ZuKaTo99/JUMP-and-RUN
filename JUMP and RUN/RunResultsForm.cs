using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class RunResultsForm : GameMenuForm
    {
        internal bool Replay {get;private set;}
        private static readonly CultureInfo De=CultureInfo.GetCultureInfo("de-DE");
        internal RunResultsForm(Form1.RunSummary result,string playerName,bool hardcore,bool preferMenu)
        {
            Text="Dein Run";ClientSize=new Size(820,610);MinimumSize=new Size(700,540);StartPosition=FormStartPosition.CenterParent;MinimizeBox=false;
            var root=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(28,16,28,12)};
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,82));root.RowStyles.Add(new RowStyle(SizeType.Absolute,130));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute,32));root.RowStyles.Add(new RowStyle(SizeType.Absolute,64));
            root.Controls.Add(MenuHeading("RUN BEENDET",playerName+"  ·  "+(hardcore?"Hardcore":"Normal")),0,0);
            var main=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=Padding.Empty};
            foreach(int i in new[]{0,1,2})main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
            main.Controls.Add(ResultTile("SCORE",result.Score.ToString("N0",De),26),0,0);
            main.Controls.Add(ResultTile("DISTANZ",result.Meters>=10000?(result.Meters/1000).ToString("N2",De)+" km":result.Meters.ToString("N1",De)+" m",26),1,0);
            main.Controls.Add(ResultTile("MÜNZEN VERDIENT",result.Coins.ToString("N0",De),26),2,0);root.Controls.Add(main,0,1);
            var details=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=2,Margin=Padding.Empty};
            foreach(int i in new[]{0,1,2})details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/3));
            details.RowStyles.Add(new RowStyle(SizeType.Percent,50));details.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            string[] labels={"TODE","CHECKPOINTS","EVENTS","MISSIONEN","BESTE MÜNZSERIE","SCOREABZUG"};
            string[] values={result.Deaths.ToString(De),result.Checkpoints.ToString(De),result.EventsSurvived.ToString(De),result.MissionsCompleted.ToString(De)+" / 3",result.BestCombo.ToString(De),result.DeathPenaltyTotal==0?"0":"−"+result.DeathPenaltyTotal.ToString("N0",De)};
            for(int i=0;i<labels.Length;i++)details.Controls.Add(ResultTile(labels[i],values[i],19),i%3,i/3);
            root.Controls.Add(details,0,2);root.Controls.Add(MenuLabel("Die Todesabzüge sind bereits im Score berücksichtigt.",9),0,3);
            var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Padding=new Padding(0,12,0,0),Margin=Padding.Empty};
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,180));
            var menu=MenuAction("Zum Hauptmenü","resultMenu",preferMenu);menu.Margin=new Padding(0,0,12,0);menu.Click+=(_,__)=>{Replay=false;DialogResult=DialogResult.OK;};
            var retry=MenuAction("Neuer Run","resultReplay",!preferMenu);retry.Margin=Padding.Empty;retry.Click+=(_,__)=>{Replay=true;DialogResult=DialogResult.OK;};
            footer.Controls.Add(menu,1,0);footer.Controls.Add(retry,2,0);root.Controls.Add(footer,0,4);Controls.Add(root);
            AcceptButton=preferMenu?menu:retry;CancelButton=menu;
            Shown+=(_,__)=>((Control)AcceptButton).Select();
        }
        private Panel ResultTile(string heading,string value,float size)
        {
            var tile=new Panel {Dock=DockStyle.Fill,BackColor=Card,Padding=new Padding(14,12,10,8),Margin=new Padding(0,0,8,8)};
            var title=MenuLabel(heading,9,true);title.Dock=DockStyle.Top;title.AutoSize=false;title.Height=24;
            var number=new ResultValueLabel {Text=value,Tag="resultNumber",AccessibleName=heading+": "+value,Dock=DockStyle.Fill,ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft};
            // Fonts belong to the menu and are prepared once, not allocated on every resize.
            number.Choices=new[]{MenuFont(size,FontStyle.Bold),MenuFont(size*0.85f,FontStyle.Bold),MenuFont(size*0.7f,FontStyle.Bold),MenuFont(12,FontStyle.Bold)};
            number.Font=number.Choices[0];
            tile.Controls.Add(number);tile.Controls.Add(title);return tile;
        }
        private sealed class ResultValueLabel : Label
        {
            internal Font[] Choices;
            internal Font FittedFont
            {
                get
                {
                    foreach(var font in Choices)
                        if(TextRenderer.MeasureText(Text,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width<=ClientSize.Width-8 && font.Height<=ClientSize.Height)return font;
                    return Choices[Choices.Length-1];
                }
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var rect=ClientRectangle;rect.Width=System.Math.Max(1,rect.Width-8);
                TextRenderer.DrawText(e.Graphics,Text,FittedFont,rect,ForeColor,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            }
        }
    }
}
