using System.Drawing;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    internal sealed class MenuListView : ListView
    {
        internal MenuListView()
        {
            DoubleBuffered=true;View=View.Details;FullRowSelect=true;HideSelection=false;MultiSelect=false;
            BackColor=GameMenuForm.Ink;ForeColor=Color.Gainsboro;BorderStyle=BorderStyle.None;
            HeaderStyle=ColumnHeaderStyle.Nonclickable;OwnerDraw=true;
            DrawColumnHeader+=(_,e)=>
            {
                using(var brush=new SolidBrush(GameMenuForm.Card))e.Graphics.FillRectangle(brush,e.Bounds);
                e.Graphics.DrawLine(Pens.DarkCyan,e.Bounds.Left,e.Bounds.Bottom-1,e.Bounds.Right,e.Bounds.Bottom-1);
                DrawCell(e.Graphics,e.Header.Text,e.Bounds,GameMenuForm.Accent,e.Header.TextAlign);
            };
            DrawItem+=(_,e)=>e.DrawDefault=false;
            DrawSubItem+=(_,e)=>
            {
                Color background=e.Item.Selected?Color.FromArgb(25,62,78):e.ItemIndex%2==0?GameMenuForm.Ink:GameMenuForm.Card;
                using(var brush=new SolidBrush(background))e.Graphics.FillRectangle(brush,e.Bounds);
                DrawCell(e.Graphics,e.SubItem.Text,e.Bounds,e.Item.Selected?Color.White:e.SubItem.ForeColor,Columns[e.ColumnIndex].TextAlign);
            };
        }
        private void DrawCell(Graphics g,string text,Rectangle rect,Color color,HorizontalAlignment alignment)
        {
            rect.Inflate(-8,0);
            var flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine;
            flags|=alignment==HorizontalAlignment.Right?TextFormatFlags.Right:alignment==HorizontalAlignment.Center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left;
            TextRenderer.DrawText(g,text??"",Font,rect,color,flags);
        }
    }
}
