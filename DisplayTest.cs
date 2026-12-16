using System.Linq;
using System;
using System.Drawing;
using System.Windows.Forms;
partial class Radar {
 internal static void ExerciseFinder(){
  using(var app=new Radar(true)){
   var wifi=new Signal{name="Campus",level=72,id="a"};
   app.Show();app.spotTab.PerformClick();app.UpdateReading(wifi);app.SyncControls();
   app.save.PerformClick();app.UpdateReading(wifi);app.SyncControls();
   if(app.save.Text!="Cancel test")throw new Exception("No cancel");
   app.save.PerformClick();
   if(app.spots.Count!=0)throw new Exception("Saved canceled test");
   app.save.PerformClick();
   for(int i=0;i<10;i++)app.UpdateReading(wifi);
   app.SyncControls();
   if(app.Scores().Single().name!="Spot 1")throw new Exception("Auto name");
   app.box.Text="Window";app.save.PerformClick();
   for(int i=0;i<10;i++)app.UpdateReading(new Signal{name="Campus",level=85,id="a"});
   app.SyncControls();
   if(app.Scores().First().name!="Window")throw new Exception("Ranking");
   app.toggle.PerformClick();
   if(app.save.Visible)throw new Exception("Radar view");
   app.spotTab.PerformClick();app.remove.PerformClick();
   if(app.Scores().Count!=1)throw new Exception("Undo");
   app.save.PerformClick();app.UpdateReading(new Signal{name="Other",level=95});app.SyncControls();
   if(app.Scores().Count!=0||app.spots.Count!=1||app.save.Text!="Test this spot")throw new Exception("Network change");
   Console.WriteLine("PASS cancel, naming, ranking, tabs, undo and network change");
  }
 }
 internal static Bitmap RenderSample(int cached) {
  using(var app=new Radar(true)){
   app.view=View.Radar;app.scanResults.Add(new Signal{name="Campus",id="aa",level=65});
   if(cached>=0) app.scanResults.Add(new Signal{name="Campus",id="bb",level=cached});
   app.scanResults.Sort((a,b)=>b.level.CompareTo(a.level));
   app.UpdateReading(new Signal{name="Campus",id="bb",level=85});
   var result=new Bitmap(Pixels.Px(990),Pixels.Px(704));
   using(var g=Graphics.FromImage(result))app.OnPaint(new PaintEventArgs(g,app.ClientRectangle));
   return result;
  }
 }
}
class DisplayTest {
 [STAThread] static int Main(){
  Application.EnableVisualStyles();Radar.ExerciseFinder();
  using(var expected=Radar.RenderSample(85)){
   foreach(int old in new[]{40,-1}){
    using(var actual=Radar.RenderSample(old)){
     for(int y=Pixels.Px(68);y<Pixels.Px(461);y++)for(int x=Pixels.Px(22);x<Pixels.Px(968);x++)
      if(actual.GetPixel(x,y)!=expected.GetPixel(x,y)){
       Console.WriteLine("FAIL live 85%, cached "+old+"%");return 1;
      }
    }
   }
  }
  Console.WriteLine("PASS live 85%, stale and missing scan entries");return 0;
 }
}
