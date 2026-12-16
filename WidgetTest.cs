using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
partial class Radar {
 static void Require(bool b,string msg){ if(!b)throw new Exception(msg);Console.WriteLine("PASS "+msg); }
 static void Shot(Form f,string file){
  Application.DoEvents();
  using(var b=new Bitmap(f.Width,f.Height)){
   f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(file+".png");
  }
 }
 public static void WidgetTestRun(){
  using(var a=new Radar(true))
  using(var w=new Widget(a,null)){
   w.Show();Application.DoEvents();
   Require(!a.Visible&&w.Visible&&w.Height==Pixels.Px(312),"widget only at launch");
   Shot(w,"offline");
   Guid id;Signal live;bool offline;
   Require(TryNative(out id,out live,out offline)&&!offline,"native signal");
   a.traffic.Sample(id);
   for(int i=0;i<44;i++)a.UpdateReading(new Signal{name=live.name,id=live.id,level=60+(int)(12*Math.Sin(i*.5)),band=live.band});
   a.UpdateReading(live);
   System.Threading.Thread.Sleep(1100);a.traffic.Sample(id);a.SyncControls();
   Require(a.traffic.Down>=0&&a.traffic.Up>=0,"live adapter counters");
   Shot(w,"widget");
   Button tab=w.Controls.OfType<Button>().First(x=>x.Text=="Tools");
   tab.PerformClick();Shot(w,"toolpicker");
   w.Controls.OfType<Button>().First(x=>x.Text=="Dark theme").PerformClick();
   Require(!light,"theme switch");
   w.Controls.OfType<Button>().First(x=>x.Text=="Live").PerformClick();Shot(w,"dark");
   tab.PerformClick();w.Controls.OfType<Button>().First(x=>x.Text=="Light theme").PerformClick();
   Require(light,"return to daylight");
   a.RecordResult(live.name,live.id,"",new Quality{Download=4.78,Upload=2.3,Latency=38,Loss=0,Jitter=8,Advice="Steady replies during this short test."});
   w.Controls.OfType<Button>().First(x=>x.Text=="Last test").PerformClick();Shot(w,"last");
   w.Controls.OfType<Button>().First(x=>x.Text=="Live").PerformClick();
   w.LayoutWidget(true);Shot(w,"mini");
   var orig=a.current.name;a.current.name="Library wireless network on floor four";
   Shot(w,"long-name");a.current.name=orig;
   Require(w.Height==Pixels.Px(62),"compact mode");
   w.LayoutWidget(false);w.Open(View.Home);Shot(a,"tools");
   a.Close();Application.DoEvents();
   Require(w.Visible&&!a.Visible&&!a.IsDisposed,"closing tools returns to widget");
   a.scanResults=NativeNearby(id);w.Open(View.Radar);Shot(a,"signals");
   w.Open(View.Spots);
   var point=RoomPoint(540,620);
   a.OnMouseClick(new MouseEventArgs(MouseButtons.Left,1,Pixels.Px(point.X),Pixels.Px(point.Y),0));
   Require(RoomPoint(a.mapX,a.mapY)==point,"map click returns the intended screen location");
   Shot(a,"spots");
   Require(w.Width==Pixels.Px(370)&&a.ClientSize.Width==Pixels.Px(990),"native pixel widths");
   a.Close();w.Close();
  }
 }
}
class WidgetTest {
 [STAThread]static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Radar.WidgetTestRun();}
}

