using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
partial class Radar : Form {
 [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(uint version,IntPtr p,out uint v,out IntPtr h);
 [DllImport("wlanapi.dll")] static extern int WlanScan(IntPtr h,ref Guid g,IntPtr a,IntPtr b,IntPtr c);
 [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h,IntPtr p);
 class Signal { public string name="",band="",ch="",id=""; public int level=-1,X=-1,Y=-1; public Quality Test; public ulong Seen; }
 static string Read(string command){
 var p=new ProcessStartInfo("netsh.exe","wlan show "+command){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,StandardOutputEncoding=Encoding.GetEncoding(System.Globalization.CultureInfo.CurrentCulture.TextInfo.OEMCodePage)};
 using(var proc=Process.Start(p)){var result=proc.StandardOutput.ReadToEnd();proc.WaitForExit();return result;}
 }
 static string Field(string s,string key){return Regex.Match(s,@"(?m)^[ \t]*"+key+@"[ \t]*:[ \t]*(.*)$").Groups[1].Value.Trim();}
 static Signal Parse(string s,string name){
 int v;return new Signal{name=name,level=int.TryParse(Field(s,"Signal").TrimEnd('%',' '),out v)?Math.Min(v,100):-1,band=Field(s,"Band"),ch=Field(s,"Channel"),id=Field(s,"AP BSSID")};
 }
 static List<Signal> Nearby(string raw){
 var all=new List<Signal>();
 foreach(var ss in Regex.Split(raw,@"(?m)^SSID \d+\s*: *").Skip(1)){
 var name=ss.Split('\n')[0].Trim();
 foreach(var part in Regex.Split(ss,@"(?m)^[ \t]+BSSID \d+[ \t]*: *").Skip(1)){
 var item=Parse(part,name.Length==0?"Hidden network":name);item.id=part.Split('\n')[0].Trim();
 if(item.level>=0)all.Add(item);
 }}
 return all;
 }
 static bool Scan(string raw){
 Guid guid;
 if(!Guid.TryParse(Field(raw,"GUID"),out guid))return false;
 return RequestScan(guid);
 }
 static bool RequestScan(Guid guid){
 uint version;IntPtr h;
 if(WlanOpenHandle(2,IntPtr.Zero,out version,out h)!=0)return false;
 try{return WlanScan(h,ref guid,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)==0;}finally{WlanCloseHandle(h,IntPtr.Zero);}
 }
 static Color C(string hex){return ColorTranslator.FromHtml("#"+hex);}
 static Color bg=C("101419"),panel=C("1B222C"),mint=C("61E6B4"),soft=C("A7B6C8"),white=C("F4F7FB"),blue=C("85B9FF"),line=C("303B49");
 static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WiFiSpotRadar");
 string file=Path.Combine(folder,"spots.tsv");
 List<Signal> scanResults=new List<Signal>(),spots=new List<Signal>();
 List<int> history=new List<int>(),samples=new List<int>();
 Signal current=new Signal();
 TextBox box=new TextBox();Button save=new Button(),remove=new Button();
 string notice="Connecting to Windows Wi-Fi...",target="",spotName="",scanNote="Waiting for scan";
 int tick=0,offset=0,spotOffset=0;
 bool busy=false,testing=false;
 Button toggle=new Button(),back=new Button(),forward=new Button();
 enum View { Home, Radar, Spots }
 View view;
 bool nearby {get{return view==View.Radar;}}
 int mapX=-1,mapY=-1;
 List<Signal> Scores(){
  return spots.Where(s=>s.band==current.name&&RawScore(s)>=0).OrderByDescending(Preference).ThenByDescending(s=>s.level).ToList();
 }
 void Page(int delta){
  if(nearby)offset=Math.Max(0,Math.Min(Math.Max(0,(RankedSignals().Count-1)/6*6),offset+delta*6));
  else spotOffset=Math.Max(0,Math.Min(Math.Max(0,(Scores().Count-1)/4*4),spotOffset+delta*4));
  SyncControls();
 }
 void SyncControls(){
  bool running=target!="";
  box.Visible=save.Visible=view==View.Spots;
  UpdateDashboard();
  save.Text=running?"Cancel test":"Test this spot";
 
  box.Enabled=!running;
  var scores=Scores();
  remove.Visible=view==View.Spots && scores.Count>0 && !running;
  int count=nearby?RankedSignals().Count:scores.Count;
  int step=nearby?6:4;
  int start=nearby?offset:spotOffset;
  back.Visible=forward.Visible=view!=View.Home && count>step;
  back.Enabled=start>0;forward.Enabled=start+step<count;
  AcceptButton=view==View.Spots&&!running?save:null;
  if(widget!=null)widget.RefreshWidget();
  AccessibleDescription=current.name+" "+current.level+" percent. "+notice;
  Invalidate();
 }
 Timer timer=new Timer();
 Radar(bool test){
 testing=test;
 AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(990,610);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
 StartPosition=FormStartPosition.CenterScreen;BackColor=bg;DoubleBuffered=true;Text="Wi-Fi Radar  /  Tools";
 Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
 box.SetBounds(496,196,222,34);box.Font=new Font("Segoe UI",14);box.BackColor=line;box.ForeColor=white;box.BorderStyle=BorderStyle.FixedSingle;box.MaxLength=28;
 box.AccessibleName="Spot name, optional";Controls.Add(box);
 ButtonStyle(save,"Test this spot",735,189,203);save.BackColor=blue;save.ForeColor=panel;
 SetupFinder();SetupDashboard();
 ButtonStyle(walkButton,"Spot radar",186,81,125);walkButton.Click+=delegate{Guide();};
 ButtonStyle(remove,"Undo last",818,318,120);
 ButtonStyle(back,"Previous",716,542,106);ButtonStyle(forward,"Next",832,542,106);
 foreach(var b in new[]{remove,back,forward}){b.BackColor=line;b.ForeColor=white;}

 back.Click+=delegate{Page(-1);};forward.Click+=delegate{Page(1);};
 save.Click+=delegate{
  if(target=="")StartSpot();
  else{target="";samples.Clear();notice=measuring?"Canceled. Waiting for the active check to finish.":"Test canceled. No spot saved.";}
  SyncControls();
 };
 remove.Click+=delegate{
  var last=spots.LastOrDefault(s=>s.band==current.name&&RawScore(s)>=0);
  if(last!=null){spots.Remove(last);spotOffset=0;notice="Last test removed.";Persist();SyncControls();}
 };
 if(!test)LoadSpots();
 Pixels.Apply(this);
 foreach(Control c in Controls)if(c is Button)Soften(c,Pixels.Px(10));
 SyncControls();timer.Interval=1000;timer.Tick+=delegate{RefreshData();};

 }
 void ButtonStyle(Button b,string text,int x,int y,int w){b.SetBounds(x,y,w,44);b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Font=new Font("Segoe UI Semibold",14,GraphicsUnit.Pixel);b.BackColor=mint;b.ForeColor=bg;b.Cursor=Cursors.Hand;Controls.Add(b);Soften(b,10);}
 static Signal ParseSpot(string row){
  var a=row.Split('\t');int v,x,y;
  if((a.Length!=4 && a.Length!=6 && a.Length!=8)||!int.TryParse(a[2],out v)||v<0||v>100)return null;
  var spot=new Signal{name=a[0],band=a[1],level=v,ch=a[3]};
  if(a.Length>=6 && int.TryParse(a[4],out x)&&int.TryParse(a[5],out y)&&x>=0&&x<=1000&&y>=0&&y<=1000){spot.X=x;spot.Y=y;}
  if(a.Length==8){
   spot.id=a[6];
   if(a[7]!=""){
    try{
     var r=Result.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(a[7])));
     if(r==null)return null;
     spot.Test=r.Data;
    }catch(FormatException){return null;}
   }
  }
  return spot;
 }
 static string SpotRow(Signal s){return string.Join("\t",s.name,s.band,s.level.ToString(),s.ch,s.X.ToString(),s.Y.ToString(),s.id,
  s.Test==null?"":Convert.ToBase64String(Encoding.UTF8.GetBytes(new Result{Network=s.band,Data=s.Test,Spot=s.name,AccessPoint=s.id}.Row())));}
 bool readOnlySpots;
 void LoadSpots(){
  try{
   if(File.Exists(file))foreach(var row in File.ReadAllLines(file)){
    var spot=ParseSpot(row);
    if(spot!=null)spots.Add(spot);else if(!string.IsNullOrWhiteSpace(row))readOnlySpots=true;
   }
  }catch{readOnlySpots=true;}
 }
 static void WriteRows(string path,IEnumerable<string> rows){
  Directory.CreateDirectory(folder);
  string temp=path+"."+Guid.NewGuid()+".tmp";
  File.WriteAllLines(temp,rows);
  if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
 }
 void Persist(){
  if(testing)return;
  if(readOnlySpots){notice="Storage unavailable. Changes are temporary.";return;}
  try{WriteRows(file,spots.Select(SpotRow));}catch{notice="Could not save to disk.";}
 }
 void StartSpot(){
 if(target!="")return;
 if(current.level<0||current.name==""){notice="Connect to Wi-Fi before testing.";Invalidate();return;}
 spotName=box.Text.Trim().Replace('\t',' ');
 if(spotName==""){
  int number=1;
  do{spotName="Spot "+number++;}while(spots.Any(s=>s.name==spotName && s.band==current.name));
 }
 samples.Clear();target=current.name;notice="Hold still for 10 readings...";Invalidate();
 spotQuality=null;
 if(metric.SelectedIndex>0)BeginSpotQuality();
 }
 void UpdateReading(Signal next){
 if(current.name!=next.name){testMessage="";history.Clear();lastRoam=DateTime.MinValue;spotOffset=0;mapX=mapY=-1;notice="";connectionVersion++;}
 else if(!string.Equals(current.id,next.id,StringComparison.OrdinalIgnoreCase)){
  history.Clear();connectionVersion++;lastRoam=DateTime.Now;
  if(target!=""){target="";notice="Access point changed. Test again.";}
 }
 current=next;
 if(walk!=null)walk.Tick(next);
 search.Sample(next);
 if(locator!=null){
  locator.AccessibleDescription=search.Title+" · "+search.nearby;
  locator.Invalidate();
 }
 PlaySignal();
 if(next.level>=0){history.Add(next.level);if(history.Count>44)history.RemoveAt(0);}
 if(target!=""){
 if(next.name!=target||next.level<0){notice="Network changed. Test again.";target="";}
 else{
  if(samples.Count<10)samples.Add(next.level);
  notice=samples.Count<10?"Hold still   /   "+samples.Count+" of 10 readings":"Checking internet quality...";
  CompleteSpot();
 }
 }
 }
 async void RefreshData(){
 if(busy)return;busy=true;
 try{
 int phase=tick++%15;
 Guid adapter=Guid.Empty;Signal reading=null;bool disconnected=false;
 await System.Threading.Tasks.Task.Run(delegate{
  if(!TryNative(out adapter,out reading,out disconnected)){
   var raw=Read("interfaces");
   Guid.TryParse(Field(raw,"GUID"),out adapter);
   reading=Parse(raw,Field(raw,"SSID"));disconnected=Field(raw,"State")=="disconnected";
  }
  traffic.Sample(reading.level>=0?adapter:Guid.Empty);
 });
 if(IsDisposed)return;
 UpdateReading(reading);
 if(!testing&&reading.level>=0&&!measuring&&target==""&&!finder.Connecting&&
    (locator!=null||(!dialogOpen&&!(Visible&&nearby))))search.Scan(adapter);
 if(!measuring&&!dialogOpen&&target=="")finder.AutoTick(adapter,disconnected,reading.level>=0);
 if(phase==0&&Visible&&nearby&&!measuring&&!dialogOpen&&target=="")scanNote=RequestScan(adapter)?"Scanning...":"Cached results";
 if(!dialogOpen&&Visible&&nearby&&(phase==0||phase==4)){
  try{
   scanResults=await System.Threading.Tasks.Task.Run(()=>NativeNearby(adapter)??Nearby(Read("networks mode=bssid")));
   if(phase==4&&scanNote=="Scanning...")scanNote="Updated "+DateTime.Now.ToString("HH:mm:ss");
  }catch{scanNote="Scan unavailable";}
 }
 if(offset>=RankedSignals().Count)offset=0;
 }catch{scanNote="Scan unavailable";UpdateReading(new Signal());}
 finally{busy=false;if(!IsDisposed)SyncControls();}
 }
 static void Txt(Graphics g,string t,int x,int y,int w,int size,Color color,bool bold=false){
 using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
 Pixels.Text(g,t,f,new Rectangle(x,y,w,size+12),color,TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
 }
 static void Fill(Graphics g,Color c,int x,int y,int w,int h){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
 static void Dot(Graphics g,Color c,int x,int y,int r){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
 static void Card(Graphics g,int x,int y,int w,int h){
 using(var p=new GraphicsPath())using(var b=new SolidBrush(panel)){
 p.AddArc(x,y,28,28,180,90);p.AddArc(x+w-28,y,28,28,270,90);p.AddArc(x+w-28,y+h-28,28,28,0,90);p.AddArc(x,y+h-28,28,28,90,90);p.CloseFigure();g.FillPath(b,p);}
 }
 List<Signal> RankedSignals(){
  var signals = new List<Signal>(scanResults);
  if(current.level >= 0 && current.id.Length > 0){
   signals.RemoveAll(a => string.Equals(a.id,current.id,StringComparison.OrdinalIgnoreCase));
   signals.Add(current);
  }
  return signals.OrderByDescending(a=>a.level).ThenBy(a=>a.id).ToList();
 }
 protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);
 var aps=RankedSignals();
 if(offset>=aps.Count)offset=0;
 var g=e.Graphics;Pixels.Begin(g);g.SmoothingMode=SmoothingMode.AntiAlias;
 Dot(g,blue,42,34,18);
 using(var p=new Pen(panel,2.1f)){
  p.StartCap=p.EndCap=LineCap.Round;
  for(int r=6;r<=11;r+=5)g.DrawArc(p,42-r,40-r,2*r,2*r,224,92);
  Dot(g,panel,42,40,2);
 }
 Txt(g,"Wi-Fi Radar",71,7,280,20,white,true);
 bool ok=current.level>=0;
 Dot(g,ok?mint:soft,76,49,4);
 Txt(g,ok?current.name+"    /    "+current.band:"Waiting for Wi-Fi",86,36,357,13,soft,false);
 if(view==View.Home){DrawHome(g,ok);return;}
 if(!nearby){DrawFinder(g,ok);return;}
 DrawRadar(g,ok,aps);
 }
 static void Center(Graphics g,string text,int y,int size,Color color,bool bold){
  using(var f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
   Pixels.Text(g,text,f,new Rectangle(32,y,410,size+18),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
 }
 void DrawFinder(Graphics g,bool ok){
  DrawRoom(g);Card(g,466,68,502,226);Card(g,466,308,502,287);
  bool running=target!="";
  Txt(g,"Compare spots by",496,77,435,14,soft,true);
  Txt(g,running?"Hold still":metric.SelectedIndex==0?"Higher is better":metric.SelectedIndex<3?"Faster is better":"Lower is better",744,102,204,16,mint,true);
  Txt(g,"Spot name (optional)",496,156,430,14,white,true);
  if(running){Fill(g,line,496,245,442,5);Fill(g,mint,496,245,44*samples.Count,5);}
  Txt(g,notice==""?(metric.SelectedIndex==0?"Each test averages 10 signal readings.":"Tests speed and delay using about 530 KB."):notice,496,255,447,15,mint,true);
  var scores=Scores();
  Txt(g,"Your spots",496,324,315,20,white,true);
  if(scores.Count==0){
   Txt(g,"No readings yet for this metric",496,397,440,19,white,true);
   Txt(g,"Try a spot near a window or by your desk.",496,435,440,16,soft);
   Txt(g,"The best measured result will appear first.",496,467,440,16,soft);
  }else{
   int i=spotOffset;
   foreach(var spot in scores.Skip(spotOffset).Take(4)){
    int y=369+(i-spotOffset)*41;
    bool best=RawScore(spot)==RawScore(scores[0]);
    Txt(g,best?"BEST":(i+1).ToString(),496,y,54,14,best?mint:soft,true);
    Txt(g,spot.name,554,y-2,160,16,white,true);
    Txt(g,ApTag(spot.id),715,y,106,13,soft);
    Txt(g,ScoreText(spot),822,y-2,132,16,best?mint:white,true);i++;
   }
  }
  Txt(g,scores.Count>4?(spotOffset+1)+"-"+Math.Min(scores.Count,spotOffset+4)+" of "+scores.Count+" spots":"Only spots with a reading for this metric appear here.",496,552,scores.Count>4?207:449,14,soft);
 }
 [STAThread] static void Main(string[] args){
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 if(args.Length==1&&args[0]=="--test"){
 using(var r=new Radar(true)){
 var raw=Read("interfaces");var a=Parse(raw,Field(raw,"SSID"));
 r.scanResults=Nearby(Read("networks mode=bssid"));r.view=View.Spots;r.UpdateReading(a);r.box.Text="Desk";r.StartSpot();
 for(int i=0;i<10;i++)r.UpdateReading(a);
 if(r.spots.Count!=1||r.spots[0].level!=a.level||r.scanResults.Count==0)Environment.Exit(2);
 r.SyncControls();r.Show();Application.DoEvents();
 using(var bm=new Bitmap(r.Width,r.Height)){
  r.DrawToBitmap(bm,new Rectangle(Point.Empty,r.Size));bm.Save("check.png");
  r.toggle.PerformClick();r.DrawToBitmap(bm,new Rectangle(Point.Empty,r.Size));bm.Save("nearby.png");
 }
 }return;}
 LaunchWidget();
 }
}



