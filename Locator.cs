using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Radar {
 Locator locator;
 readonly Search search=new Search();
 sealed class Search {
  internal enum Cue { Wait, Explore, Continue, Reverse, Strong }
  internal Cue cue;
  internal bool active=true;
  internal int level=-1,peak=-1,delta;
  internal string nearby="Waiting for nearby Wi-Fi";
  readonly List<int> recent=new List<int>();
  string network,ap;
  int version,delay,last;
  bool scanning;
  internal void Reset(){
   recent.Clear();level=peak=-1;delta=delay=0;version++;cue=Cue.Wait;
   nearby="Waiting for nearby Wi-Fi";
  }
  internal void Sample(Signal s){
   if(!active)return;
   int now=Environment.TickCount;
   if(network!=s.name||ap!=s.id||s.level<0||now-last>5500)Reset();
   last=now;network=s.name;ap=s.id;
   if(s.level<0)return;
   recent.Add(s.level);
   if(recent.Count>8)recent.RemoveAt(0);
   if(recent.Count<3)return;
   level=recent.Skip(recent.Count-3).OrderBy(n=>n).ElementAt(1);
   peak=Math.Max(level,peak);
   delta=recent.Count<6?0:level-recent.Take(3).OrderBy(n=>n).ElementAt(1);
   cue=delta<=-4?Cue.Reverse:level>=90?Cue.Strong:delta>=4?Cue.Continue:Cue.Explore;
  }
  internal string Title {
   get{
    if(!active)return "Search paused";
    switch(cue){
     case Cue.Continue:return "Keep going";
     case Cue.Reverse:return "Try turning back";
     case Cue.Strong:return "Excellent signal";
     case Cue.Explore:return "Try a new direction";
     default:return "Reading signal…";
    }
   }
  }
  internal async void Scan(Guid adapter){
   if(!active||scanning||adapter==Guid.Empty||delay-->0)return;
   scanning=true;int token=version;delay=14;
   try{
    ulong start=(ulong)DateTime.UtcNow.ToFileTimeUtc();
    bool ok=await Task.Run(()=>RequestScan(adapter));
    if(ok)await Task.Delay(3700);
    if(token!=version)return;
    var rows=await Task.Run(()=>NativeNearby(adapter));
    if(token!=version)return;
    var fresh=(rows??new List<Signal>()).Where(r=>r.Seen>=start).OrderByDescending(r=>r.level).ToList();
    var best=fresh.FirstOrDefault();
    nearby=best==null?"No fresh scan · using live signal":fresh.Count+" APs here   ·   Strongest   "+best.name+"   "+best.level+"%";
   }catch{if(token==version)nearby="Scan unavailable · using live signal";}
   finally{scanning=false;}
  }
 }
 sealed class Locator:Form {
  readonly Search data;
  readonly Radar owner;
  internal Locator(Radar app){
   owner=app;data=app.search;
   Text="Wi-Fi Radar  /  Spot radar";ClientSize=new Size(480,554);
   AutoScaleMode=AutoScaleMode.None;BackColor=bg;ForeColor=white;DoubleBuffered=true;
   FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterScreen;
   MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=false;Icon=app.Icon;
   var toggle=ButtonAt(data.active?"Pause":"Resume",20,112,DialogResult.None);
   toggle.Click+=delegate{
    data.active=!data.active;data.Reset();toggle.Text=data.active?"Pause":"Resume";
    app.SyncControls();Invalidate();
   };
   ButtonAt("Timed walk",142,134,DialogResult.Retry);
   CancelButton=ButtonAt("Back to widget",286,174,DialogResult.Cancel);
   Pixels.Apply(this);
   foreach(Control c in Controls)Soften(c,Pixels.Px(10));
  }
  Button ButtonAt(string label,int x,int width,DialogResult result){
   var b=new Button{Text=label,ForeColor=white,BackColor=line,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
     Font=new Font("Segoe UI Semibold",15,GraphicsUnit.Pixel),DialogResult=result};
   b.SetBounds(x,494,width,40);b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
  }
  static void Label(Graphics g,string value,int x,int y,int width,int size,Color ink,bool bold=false){
   using(var f=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,GraphicsUnit.Pixel))
    Pixels.Text(g,value,f,new Rectangle(x-width/2,y,width,size+10),ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;Pixels.Begin(g);g.SmoothingMode=SmoothingMode.AntiAlias;
   bool online=owner.current.level>=0;
   Txt(g,online?owner.current.name:"Disconnected",20,14,290,19,white,true);
   Label(g,!data.active?"Paused":online?"Auto scan":"Offline",399,16,137,15,mint,true);
   var cue=data.cue;
   Color ink=cue==Search.Cue.Reverse?Warning:cue==Search.Cue.Strong||cue==Search.Cue.Continue?mint:blue;
   Label(g,online?data.Title:"Connect to Wi-Fi",240,54,460,25,white,true);
   Dot(g,panel,240,237,134);
   using(var ring=new Pen(Color.FromArgb(60,soft))){
    for(int r=44;r<=132;r+=44)g.DrawEllipse(ring,240-r,237-r,r*2,r*2);
    for(int i=0;i<60;i++){
     double a=i*Math.PI/30;int inner=i%5==0?118:125;
     g.DrawLine(ring,240+(float)Math.Cos(a)*inner,237+(float)Math.Sin(a)*inner,240+(float)Math.Cos(a)*132,237+(float)Math.Sin(a)*132);
    }
   }
   if(data.level>=0)using(var arc=new Pen(ink,6)){
    arc.StartCap=arc.EndCap=LineCap.Round;g.DrawArc(arc,106,103,268,268,-90,data.level*3.6f);
   }
   if(cue==Search.Cue.Continue||cue==Search.Cue.Reverse){
    int d=cue==Search.Cue.Continue?-1:1;
    using(var p=new Pen(ink,6)){
     p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
     g.DrawLine(p,240,171-18*d,240,171+18*d);
     g.DrawLines(p,new[]{new Point(224,171+2*d),new Point(240,171+18*d),new Point(256,171+2*d)});
    }
   }else Label(g,"Signal",240,158,150,17,soft,true);
   Label(g,data.level<0?"—":data.level+"%",240,200,225,50,ink,true);
   Label(g,data.peak<0?"":("Peak  "+data.peak+"%"),240,282,175,16,soft,true);
   string hint=!data.active?"Resume to search in the background.":!online?"Waiting for a connection.":cue==Search.Cue.Strong?"Signal is at least 90%. Try staying here.":
    cue==Search.Cue.Reverse||cue==Search.Cue.Continue?"Signal "+(data.delta>0?"up ":"down ")+Math.Abs(data.delta)+" points in the last few seconds.":
    "Walk slowly in any clear direction.";
   Label(g,hint,240,386,460,16,white,true);
   Label(g,"Arrows reflect changes as you move. No location tracking.",240,414,464,14,soft);
   Card(g,18,449,444,34);Label(g,data.active?data.nearby:"Background search paused",240,455,425,14,soft);
  }
 }
}
