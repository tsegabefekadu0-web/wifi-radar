using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Globalization;

partial class Radar {
 readonly Button homeTab=new Button(),spotTab=new Button(),check=new Button();
 readonly CheckBox tones=new CheckBox();
 readonly NotifyIcon tray=new NotifyIcon();
 int connectionVersion,started;
 bool measuring;
 string testMessage="";
 readonly List<Result> results=new List<Result>();
 static string logFile {get{return Path.Combine(folder,"quality.tsv");}}
 sealed class Result {
  public string Network, AccessPoint="", Spot="";
  public DateTime When;
  public Quality Data;
  public string Row(){
   return string.Join("\t",new[]{Network,When.ToString("o")}.Concat(
    Values(Data).Select(n=>n.ToString("R",CultureInfo.InvariantCulture))).Concat(new[]{Data.Advice??"",Data.PartialDownload?"1":"0",AccessPoint,Spot}));
  }
  static double[] Values(Quality q){return new[]{q.Download,q.Upload,q.Latency,q.Jitter,q.LoadedLatency,q.Loss};}
  public static Result Parse(string row){
   var a=row.Split('\t'); DateTime when;
   if((a.Length!=10&&a.Length!=12)||!DateTime.TryParseExact(a[1],"o",CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out when))return null;
   var values=new double[6];
   for(int i=0;i<6;i++)if(!double.TryParse(a[i+2],NumberStyles.Float,CultureInfo.InvariantCulture,out values[i]))return null;
   return new Result{Network=a[0],AccessPoint=a.Length>10?a[10]:"",Spot=a.Length>11?a[11]:"",When=when,Data=new Quality{Download=values[0],Upload=values[1],Latency=values[2],Jitter=values[3],LoadedLatency=values[4],Loss=values[5],Advice=a[8],PartialDownload=a[9]=="1"}};
  }
 }
 void SetupDashboard(){
  ButtonStyle(homeTab,"Home",463,12,96);
  ButtonStyle(toggle,"Radar",567,12,96);
  ButtonStyle(spotTab,"Find Spot",671,12,124);
  ButtonStyle(check,"Test internet",777,85,168);check.BackColor=blue;check.ForeColor=panel;
  ButtonStyle(doctorButton,"Network Doctor",614,85,155);
  ButtonStyle(historyButton,"History",824,411,120);
  foreach(var b in new[]{doctorButton,historyButton}){b.BackColor=line;b.ForeColor=white;}
  doctorButton.Click+=delegate{BlockingDialog(OpenDoctor);};
  historyButton.Click+=delegate{BlockingDialog(OpenHistory);};
  metric.SetBounds(496,108,222,35);metric.FlatStyle=FlatStyle.Flat;
  metric.BackColor=line;metric.ForeColor=white;metric.DrawMode=DrawMode.OwnerDrawFixed;metric.ItemHeight=29;
  metric.DrawItem+=delegate(object sender,DrawItemEventArgs e){
   if(e.Index<0)return;
   Fill(e.Graphics,(e.State&DrawItemState.Selected)!=0?Highlight:line,e.Bounds.X,e.Bounds.Y,e.Bounds.Width,e.Bounds.Height);
   Txt(e.Graphics,metric.Items[e.Index].ToString(),Pixels.Unit(e.Bounds.X)+8,Pixels.Unit(e.Bounds.Y),Pixels.Unit(e.Bounds.Width)-10,15,white,true);
   e.DrawFocusRectangle();
  };metric.DropDownStyle=ComboBoxStyle.DropDownList;
  metric.Font=new Font("Segoe UI",12);metric.AccessibleName="Rank spots by";
  metric.Items.AddRange(new object[]{"Wi-Fi signal","Download speed","Upload speed","Latency","Ping loss"});
  metric.SelectedIndex=0;metric.SelectedIndexChanged+=delegate{spotOffset=0;notice="";SyncControls();};
  Controls.Add(metric);
  homeTab.Click+=delegate{view=View.Home;SyncControls();};
  toggle.Click+=delegate{tick=0;view=View.Radar;SyncControls();};
  spotTab.Click+=delegate{view=View.Spots;SyncControls();};
  check.Click+=async delegate{await RunQuality();};
  tones.SetBounds(43,87,92,38);tones.ForeColor=white;tones.BackColor=panel;tones.Text=" Sound";
  tones.Font=new Font("Segoe UI",10);tones.AccessibleName="Signal tone, higher pitch means stronger";Controls.Add(tones);
  tones.CheckedChanged+=delegate{PlaySignal();};
  MouseClick+=delegate(object sender,MouseEventArgs e){if(view==View.Spots&&e.Button==MouseButtons.Left)RoomClick(Pixels.Logical(e.Location));};
  MouseMove+=delegate(object sender,MouseEventArgs e){Cursor=view==View.Spots&&target==""&&RoomGrid.Contains(Pixels.Logical(e.Location))?Cursors.Cross:Cursors.Default;};
  FormClosed+=delegate{timer.Stop();timer.Dispose();tray.Dispose();};
  if(testing)return;
  try{
   if(File.Exists(logFile)){
    foreach(var row in File.ReadLines(logFile)){
     var item=Result.Parse(row);
     if(item==null){if(!string.IsNullOrWhiteSpace(row))logReadOnly=true;continue;}
     if(results.Count<100)results.Add(item);
    }
   }
  }catch{logReadOnly=true;testMessage="Could not load past tests.";}
  tray.Icon=Icon;
  tray.Text="Wi-Fi Radar";
 }
 void PlaySignal(){
  if(Visible&&!testing&&tones.Checked&&view==View.Home&&current.level>=0&&WindowState!=FormWindowState.Minimized){
   int hz=300+current.level*9;
   Task.Run(delegate{try{Console.Beep(hz,75);}catch(PlatformNotSupportedException){}});
  }
 }
 void UpdateDashboard(){
  bool home=view==View.Home;
  tones.Visible=check.Visible=doctorButton.Visible=historyButton.Visible=home;
  metric.Visible=view==View.Spots;metric.Enabled=target==""&&!measuring;
  bool available=!measuring&&target==""&&!finder.Connecting&&!dialogOpen;
  walkButton.Visible=view==View.Spots;walkButton.Enabled=available;
  doctorButton.Enabled=available&&current.level>=0;
  historyButton.Enabled=available;
  check.Enabled=available&&current.level>=0;
  check.Text=measuring?"Testing  "+Math.Max(0,(Environment.TickCount-started)/1000)+" s":"Test internet";
  spotTab.Enabled=!measuring||target!="";
  save.Enabled=target!=""||(available&&current.level>=0&&current.name!="");
  finderButton.Enabled=!measuring&&target=="";
  foreach(var b in new[]{homeTab,toggle,spotTab,finderButton}){
   bool active=b==homeTab?home:b==toggle?nearby:b==spotTab&&view==View.Spots;
   b.BackColor=active?blue:b==finderButton?panel:bg;b.ForeColor=active?panel:b==finderButton?blue:soft;
   b.FlatAppearance.MouseOverBackColor=active?blue:Highlight;
  }
  if(tray.Visible)tray.Text=current.level<0?"Wi-Fi Radar - disconnected":(current.name.Length>42?current.name.Substring(0,42):current.name)+"  /  "+current.level+"%";
 }
 async Task RunQuality(IProgress<Quality.Reading> progress=null){
  if(measuring||current.level<0||target!="")return;
  var name=current.name;var ap=current.id;var version=connectionVersion;
  testMessage="";started=Environment.TickCount;measuring=true;SyncControls();
  try{
   var quality=await Task.Run(()=>Quality.Measure(progress));
   if(IsDisposed)return;
   if(version!=connectionVersion||name!=current.name||current.level<0){
    testMessage="Wi-Fi or access point changed. Test again.";return;
   }
   RecordResult(name,ap,"",quality);
  }catch{testMessage="Test interrupted. Check your connection and retry.";}
  finally{measuring=false;if(!IsDisposed)SyncControls();}
 }
 static string Value(double n,string suffix){return n<0?"--":n.ToString(suffix==" Mbps"?"0.00":"0")+suffix;}
}

