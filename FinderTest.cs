using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using Network=WifiApi.Network;
partial class Radar {
 sealed partial class Finder {
  void VerifyRoaming(){
   var weak=new Network{Name="Weak",Key="weak",Connected=true,Level=40,Saved=true,CanJoin=true,AutoEligible=true};
   var strong=new Network{Name="Strong",Key="strong",Level=75,Saved=true,CanJoin=true,AutoEligible=true};
   var rows=new List<Network>{weak,strong,
    new Network{Name="Public",Key="public",Open=true,CanJoin=true,Level=100},
    new Network{Name="Manual",Key="manual",Saved=true,CanJoin=true,Level=98}};
   var id=Guid.NewGuid();
   var start=DateTime.UtcNow;
   Func<int,Network> check=seconds=>Observe(id,rows,start.AddSeconds(seconds));
   if(roaming.Checked||Connecting)throw new Exception("Roaming must be opt-in");
   for(int i=0;i<=20;i+=5)if(check(i)!=null)throw new Exception("Switched without consent");
   if(!RoamHint.Contains("Strong"))throw new Exception("Missing recommendation");
   roaming.Checked=true;
   for(int i=25;i<45;i+=5)if(check(i)!=null)throw new Exception("Early switch");
   if(check(45)!=strong)throw new Exception("No sustained switch");
   weak.Level=60;
   if(check(50)!=null||RoamHint!="")throw new Exception("Recovered signal");
   weak.Level=40;
   if(check(55)!=null||check(80)!=null)throw new Exception("Stale samples");
   weak.AutoEligible=false;
   for(int i=85;i<=110;i+=5)if(check(i)!=null)throw new Exception("Manual source");
   weak.AutoEligible=true;strong.AutoEligible=false;
   if(WifiApi.Stronger(rows,weak)!=null)throw new Exception("Manual destination");
   strong.AutoEligible=true;strong.Level=60;weak.Level=45;
   if(WifiApi.Stronger(rows,weak)!=null)throw new Exception("Insufficient gain");
   strong.Level=90;cooldown=start.AddMinutes(5);
   for(int i=120;i<=145;i+=5)if(check(i)!=null)throw new Exception("Cooldown");
   cooldown=DateTime.MinValue;manualKey=weak.Key;
   for(int i=150;i<=175;i+=5)if(check(i)!=null)throw new Exception("Manual choice");
   manualKey=null;roaming.Checked=false;
   Console.WriteLine("PASS sustained roaming, recommendations, consent, manual exclusions and cooldown");
  }
  public void Verify(){
   VerifyRoaming();
   var known=new Network{Name="Home",Key="home",Saved=true,CanJoin=true,AutoEligible=true,Level=62};
   var cafe=new Network{Name="Cafe",Key="cafe",Open=true,CanJoin=true,Level=99};
   var locked=new Network{Name="Office",Key="office",Level=95};
   var manual=new Network{Name="Library",Key="library",Saved=true,CanJoin=true,Level=89};
   var weaker=new Network{Name="Other",Key="other",Saved=true,AutoEligible=true,CanJoin=true,Level=28};
   var rows=new List<Network>{known,locked,manual,cafe,weaker};
   if(automatic.Checked||Pick(rows,attempted)!=known||Pick(rows,new HashSet<string>{"home"})!=weaker||Pick(rows,new HashSet<string>{"home","other"})!=null)throw new Exception("Consent or ranking");
   Populate(rows);list.SelectedItem=cafe;
   if(action.Text!="Join public Wi-Fi"||list.Items[0]!=cafe)throw new Exception("Open");
   list.SelectedItem=locked;
   if(action.Text!="Set up in Windows")throw new Exception("Locked");
   readings[known.Key]=4;readings[cafe.Key]=1;Populate(rows);
   if(!summary.Text.Contains("Home"))throw new Exception("Speed");
   readings.Clear();
   RecordQuality("Home",new Quality{Loss=0,Latency=30,Jitter=5,Download=3});
   RecordQuality("Cafe",new Quality{Loss=0,Latency=20,Jitter=3,Download=7});
   if(!Recommendation(rows).Contains("Home"))throw new Exception("Saved recommendation");
   RecordQuality("Home",new Quality{Loss=30,Latency=30,Jitter=5,Download=10});
   if(Recommendation(rows)!=null)throw new Exception("Unstable recommendation");
   samplesByName.Clear();
   Console.WriteLine("PASS consent, eligibility, fallback, public and protected actions, speed ranking");
   Show();
   var end=DateTime.UtcNow.AddSeconds(30);
   do{Application.DoEvents();System.Threading.Thread.Sleep(40);}while(working&&DateTime.UtcNow<end);
   Console.WriteLine(status.Text);
   using(var b=new Bitmap(Width,Height)){DrawToBitmap(b,new Rectangle(Point.Empty,Size));b.Save("finder-check.png");}
   if(working||!list.Items.Cast<Network>().Any(n=>n.Connected)||!action.Enabled||automatic.Checked)throw new Exception("Live check");
  }
 }
 public static void VerifyFinder(){using(var f=new Finder())f.Verify();}
}
class FinderTest{
 [STAThread]static void Main(){Application.EnableVisualStyles();Radar.VerifyFinder();}
}
