using System;
using System.Drawing;
using System.Windows.Forms;
partial class Radar {
 static void Snap(Form f,string file){
  Application.DoEvents();
  using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save(file+".png");}
 }
 internal static void VerifyWalk(){
  var q=new Quality{Loss=90,Latency=135};
  double first,end;
  if(Finder.Stability(q)!="Unsteady"||
     q.Rate("200 4000000 2.5 1 0\n200 4000000 3 1.5 0",false,out first,out end)!=32||q.PartialDownload||
     q.Rate("200 500000 6 2 28",false,out first,out end)!=1||!q.PartialDownload||
     q.Rate("403 500000 6 2 28",false,out first,out end)>=0||
     q.Rate("200 1000000 2 1 0",true,out first,out end)!=8)throw new Exception("Speed timing");
  Console.WriteLine("PASS parallel timing, partial results, upload and ping status");
  if(q.Rate("200 250000 1.5 1 0\n200 250000 1.5 1 0",false,out first,out end,250000)!=8||q.PartialDownload||
     q.Rate("200 125000 1.5 1 28",true,out first,out end,125000)>=0||
     Widget.Rate(125000)!=1.0.ToString("0.00")+" Mbps"||Widget.Rate(-1)!="--")
   throw new Exception("Preview timing or live conversion");
  Console.WriteLine("PASS preview timing, failed uploads and live Mbps units");
  using(var a=new Radar(true)){
   var s=new Signal{name="Demo",id="a",level=50};a.UpdateReading(s);
   using(var radar=new Locator(a)){
    radar.Show();
    Action<int> sample=n=>a.UpdateReading(new Signal{name="Demo",id="a",level=n});
    foreach(int v in new[]{50,99,50,50,50,50})sample(v);
    if(a.search.cue!=Search.Cue.Explore||a.search.peak!=50)throw new Exception("Noise");
    sample(65);sample(65);
    if(a.search.cue!=Search.Cue.Continue)throw new Exception("Improvement");
    Snap(radar,"spot-radar");
    for(int i=0;i<6;i++)sample(65);
    sample(55);sample(55);
    if(a.search.cue!=Search.Cue.Reverse)throw new Exception("Decline");
    radar.Close();
    sample(95);sample(95);
    if(a.search.cue!=Search.Cue.Strong)throw new Exception("Background");
    a.UpdateReading(new Signal{name="Demo",id="other",level=71});
    if(a.search.peak!=-1)throw new Exception("Access point changed");
    a.UpdateReading(s);
    Console.WriteLine("PASS noise rejection, guidance, background search and network reset");
   }   using(var f=new Walk(a)){
    f.Show();Snap(f,"ready-guide");f.StartWalk();
    for(int i=0;i<89;i++){
     s.level=f.position==2?82:50;f.Tick(s);
     if(i==6)Snap(f,"move-guide");
    }
    if(f.stage!=Walk.Stage.Done||f.winner!=2)throw new Exception("Direction");
    Snap(f,"done-guide");
    f.StartWalk();s.id="b";f.Tick(s);
    if(f.stage!=Walk.Stage.Lost)throw new Exception("AP change");
    if(Walk.Best(new double[]{65,67,-1,-1,-1},false)!=0||Walk.Best(new double[]{1,1.5,5,2,0},true)!=2||Walk.Best(new double[]{1,-1,-1,-1,-1},true)!=-1)throw new Exception("Comparison");
    Console.WriteLine("PASS automatic walk, return, winner, missing measurements, noise and AP change");
   }
  }
 }
}
class WalkTest{
 [STAThread]static void Main(){Application.EnableVisualStyles();Radar.VerifyWalk();}
}
