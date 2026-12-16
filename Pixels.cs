using System;
using System.Drawing;
using System.Windows.Forms;

// The layout uses 96-DPI units. Controls and GDI text use whole device pixels.
// Only vector artwork uses a graphics transform, never an enlarged bitmap.
internal static class Pixels {
 internal static readonly float Scale=SystemScale();
 static float SystemScale(){
  using(var g=Graphics.FromHwnd(IntPtr.Zero))return g.DpiX/96f;
 }
 internal static int Px(float n){return (int)Math.Round(n*Scale,MidpointRounding.AwayFromZero);}
 internal static int Unit(int n){return (int)Math.Round(n/Scale);}
 internal static Point Logical(Point p){return new Point(Unit(p.X),Unit(p.Y));}
 internal static Rectangle Bounds(int x,int y,int w,int h){
  return Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));
 }
 internal static void Begin(Graphics g){
  g.ScaleTransform(Scale,Scale);
 }
 internal static void Text(Graphics g,string value,Font font,Rectangle rect,Color color,TextFormatFlags flags){
  using(var f=new Font(font.FontFamily,Px(font.Size),font.Style,GraphicsUnit.Pixel))
   TextRenderer.DrawText(g,value,f,Bounds(rect.X,rect.Y,rect.Width,rect.Height),color,flags);
 }
 internal static void Apply(Form form){
  if(Scale==1)return;
  form.SuspendLayout();
  form.ClientSize=new Size(Px(form.ClientSize.Width),Px(form.ClientSize.Height));
  foreach(Control c in form.Controls){
   var r=c.Bounds;
   var font=c.Font;
   if(font.Unit==GraphicsUnit.Pixel)c.Font=new Font(font.FontFamily,Px(font.Size),font.Style,GraphicsUnit.Pixel);
   var list=c as ListBox;
   if(list!=null)list.ItemHeight=Px(list.ItemHeight);
   var select=c as ComboBox;
   if(select!=null&&select.DrawMode==DrawMode.OwnerDrawFixed)select.ItemHeight=Px(select.ItemHeight);
   if(c is Label){
    var p=c.Padding;
    c.Padding=new Padding(Px(p.Left),Px(p.Top),Px(p.Right),Px(p.Bottom));
   }
   c.Bounds=Bounds(r.X,r.Y,r.Width,r.Height);
  }
  form.ResumeLayout(false);
 }
}
