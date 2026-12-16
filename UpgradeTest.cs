using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
partial class Radar {
 static void Assert(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 void Screenshot(string name){
  Application.DoEvents();
  using(var bmp=new Bitmap(Width,Height)){
   DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));bmp.Save(name+".png");
  }
 }
 public static void UpgradeCheck(){
  Guid id;Signal s;bool off;
  Assert(TryNative(out id,out s,out off)&&!off&&s.level>=0,"native connected reading");
  using(var a=new Radar(true)){
   a.Show();a.UpdateReading(s);a.SyncControls();
   Assert(a.check.Visible&&!a.save.Visible,"Home");
   var task=a.RunQuality();
   while(!task.IsCompleted){Application.DoEvents();System.Threading.Thread.Sleep(40);}
   Assert(a.results.Count==1 && Result.Parse(a.results[0].Row()).Network==s.name,"connection test and history roundtrip");
   a.Screenshot("home-v3");
   using(var h=new HistoryWindow(a.results.ToList(),s.name)){
    h.Show();Application.DoEvents();
    using(var b=new Bitmap(h.Width,h.Height)){h.DrawToBitmap(b,new Rectangle(Point.Empty,h.Size));b.Save("history-v3.png");}
    h.Close();
   }
   a.spotTab.PerformClick();a.metric.SelectedIndex=1;
   a.RoomClick(new Point(100,240));a.box.Text="Live check";a.save.PerformClick();
   var began=DateTime.UtcNow;
   int ticks=0;
   while(a.target!=""&&(DateTime.UtcNow-began).TotalSeconds<35){
    Application.DoEvents();System.Threading.Thread.Sleep(50);
    if((DateTime.UtcNow-began).TotalSeconds>ticks+1){
     Signal next;Guid adapter;bool lost;
     if(TryNative(out adapter,out next,out lost))a.UpdateReading(next);
     ticks++;
    }
   }
   Assert(a.spots.Count==1&&a.spots[0].Test!=null&&a.results[0].Spot=="Live check"&&a.results[0].AccessPoint==s.id,"live quality spot associated with AP and history");
   a.spots.Clear();a.metric.SelectedIndex=0;a.homeTab.PerformClick();
   a.spotTab.PerformClick();
   Assert(ParseSpot("Old\tCampus\t55\tYesterday").X==-1,"legacy spots");
   int[] x={82,232,368};int[] y={229,365,248};int[] level={42,78,63};
   for(int i=0;i<3;i++){
    a.RoomClick(new Point(x[i],y[i]));a.box.Text=new[]{"Door","Window","Desk"}[i];a.save.PerformClick();
    for(int t=0;t<10;t++)a.UpdateReading(new Signal{name=s.name,band=s.band,level=level[i],id=s.id});
    a.SyncControls();
   }
   Assert(a.Scores().First().name=="Window"&&a.spots.All(p=>p.X>=0&&ParseSpot(SpotRow(p)).Y==p.Y),"map positions, ranking and storage");
   a.Screenshot("room-v3");
   Assert(a.results[0].AccessPoint==s.id,"history tied to access point");
   a.spots[0].Test=new Quality{Download=12.1,Upload=3,Latency=150,Loss=30};
   a.spots[1].Test=new Quality{Download=2.3,Upload=8,Latency=27,Loss=0};
   a.metric.SelectedIndex=1;
   Assert(a.Scores().Count==2&&a.Scores().First().name=="Door","rank by speed and omit missing data");
   Assert(ParseSpot(SpotRow(a.spots[0])).Test.Download==12.1,"speed roundtrip");
   a.Screenshot("speed-v3");
   a.metric.SelectedIndex=3;
   Assert(a.Scores().First().name=="Window","lower latency wins");
   a.metric.SelectedIndex=4;
   Assert(a.Scores().First().name=="Window","lower loss wins");
   a.metric.SelectedIndex=0;
   a.save.PerformClick();
   a.UpdateReading(new Signal{name=s.name,id="other",level=70});
   Assert(a.target==""&&a.spots.Count==3,"same-name access point change stops mixed test");
   a.UpdateReading(s);a.scanResults=NativeNearby(id);a.toggle.PerformClick();a.Screenshot("radar-v3");
   a.homeTab.PerformClick();Assert(a.check.Visible&&!a.save.Visible,"return to Home");
  }
 }
}
class UpgradeTest{[STAThread]static void Main(){Application.EnableVisualStyles();Radar.UpgradeCheck();}}
