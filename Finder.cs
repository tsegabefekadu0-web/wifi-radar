using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.IO;
using System.Globalization;
using Network=WifiApi.Network;

partial class Radar {
 readonly Button finderButton=new Button();
 readonly Finder finder=new Finder();

 void SetupFinder(){
  finder.CanSwitch=delegate{return !IsDisposed&&!measuring&&target==""&&!dialogOpen;};
  ButtonStyle(finderButton,"Smart Connect",803,12,165);
  finderButton.Click+=delegate{
   if(target!=""){MessageBox.Show(this,"Finish or cancel the spot test first.");return;}
   finder.ShowDialog(this);
  };
  FormClosed+=delegate{finder.Dispose();};
 }

 sealed partial class Finder:Form {
  readonly Label status=new Label(),summary=new Label();
  readonly ListBox list=new ListBox();
  readonly Button refresh=new Button(),action=new Button(),login=new Button(),settings=new Button();
  readonly CheckBox automatic=new CheckBox(),roaming=new CheckBox();
  readonly Label roamLabel=new Label();
  internal Func<bool> CanSwitch;
  internal bool Connecting {get{return working;}}
  internal string RoamHint {get;private set;}
  bool evaluating;
  string sourceKey,candidateKey,manualKey;
  Guid sampleAdapter;
  DateTime nextCheck,firstWeak,previousCheck,cooldown;
  void RoamMessage(string hint){
   RoamHint=hint;
   roamLabel.Text=hint!=""?hint:roaming.Checked?"Close this panel to allow switching. Calls may briefly disconnect.":"You choose when to switch. Stronger saved networks appear as suggestions.";
  }
  void ResetWatch(){
   sourceKey=candidateKey=null;
   RoamMessage("");
  }
  readonly Dictionary<string,Quality> samplesByName=new Dictionary<string,Quality>();
  internal void RecordQuality(string name,Quality q){samplesByName[name]=q;}
  internal static string Stability(Quality q){
   if(q==null)return "Untested";
   if(q.Loss>=20)return "Unsteady";
   if(q.Loss<0||q.Latency<0||q.Jitter<0)return "Limited ping data";
   if(q.Loss>=20||q.Latency>=150||q.Jitter>=35||q.LoadedLatency-q.Latency>=150)return "Unsteady";
   if(q.Loss>0||q.Latency>=90||q.Jitter>=20||q.LoadedLatency-q.Latency>=80)return "Variable";
   return "Steady";
  }
  string Recommendation(List<Network> rows){
   var stable=rows.Where(n=>n.Saved&&!n.Open&&(n.CanJoin||n.Connected)&&samplesByName.ContainsKey(n.Name)
    &&Stability(samplesByName[n.Name])=="Steady"&&samplesByName[n.Name].Download>0
    &&n.Level>=45&&rows.Count(r=>r.Name==n.Name)==1)
    .OrderByDescending(n=>samplesByName[n.Name].Download).FirstOrDefault();
   return stable==null?null:"Suggested for calls   /   "+stable.Name+"   /   Steady replies in your Home test";
  }
  readonly Dictionary<string,double> readings=new Dictionary<string,double>();
  readonly HashSet<string> attempted=new HashSet<string>();
  Guid adapter;
  bool working;
  DateTime nextAuto, retryAt;
  const string portalUrl="http://www.msftconnecttest.com/connecttest.txt";
  internal Finder(){
   Text="Smart Connect";BackColor=bg;ForeColor=white;ClientSize=new Size(724,636);
   AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedDialog;
   StartPosition=FormStartPosition.CenterParent;MaximizeBox=MinimizeBox=false;
   Font=new Font("Segoe UI",15,GraphicsUnit.Pixel);ShowInTaskbar=false;
   Add(new Label{Text="Smart Connect",Font=new Font("Segoe UI",25,FontStyle.Bold,GraphicsUnit.Pixel)},24,14,430,36);
   Add(new Label{Text="Choose a network to connect or test your current Wi-Fi.",ForeColor=soft},26,53,505,24);
   AddButton(refresh,"Refresh",562,19,138);
   Caption("NETWORK   /   STRONGEST FIRST",40,86,345);
   Caption("DOWNLOAD",412,86,112);
   Caption("SIGNAL",564,86,102);
   Add(list,24,111,676,208);list.BorderStyle=BorderStyle.None;list.DrawMode=DrawMode.OwnerDrawFixed;
   list.ItemHeight=52;list.IntegralHeight=false;list.BackColor=panel;list.ForeColor=white;
   list.AccessibleName="Nearby Wi-Fi networks, strongest signal first";
   list.DrawItem+=DrawRow;list.SelectedIndexChanged+=delegate{Buttons();SelectionHint();};
   list.Format+=delegate(object sender,ListControlConvertEventArgs e){
    var n=(Network)e.ListItem;e.Value=n.Name+" "+Kind(n)+" "+n.Level+"%";
   };list.FormattingEnabled=true;
   Add(status,25,327,672,26);status.ForeColor=white;status.AutoEllipsis=true;
   status.Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
   Add(summary,25,354,672,24);summary.ForeColor=soft;summary.AutoEllipsis=true;
   AddButton(action,"Test internet",24,388,252);action.BackColor=mint;action.ForeColor=bg;
   AddButton(login,"Open sign-in",288,388,194);
   AddButton(settings,"Wi-Fi settings",494,388,206);
   Add(new Label{BackColor=line},24,450,676,1);
   Caption("AUTOMATIC CONNECTIONS    /    WHILE RADAR IS OPEN",24,465,550);
   Add(automatic,25,489,295,33);automatic.Text="Reconnect if disconnected";
   Add(roaming,354,489,348,33);roaming.Text="Switch when the signal stays weak";
   foreach(var option in new[]{automatic,roaming}){
    option.Cursor=Cursors.Hand;option.Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
   }
   Add(new Label{ForeColor=soft,Text="Only secured Windows auto-connect profiles qualify. Switching needs 20 seconds at 45% or less and another network at least 20 points stronger. Calls may briefly disconnect.",Font=new Font("Segoe UI",14,GraphicsUnit.Pixel)},25,529,674,48);
   Add(roamLabel,24,580,676,40);roamLabel.ForeColor=mint;roamLabel.AutoEllipsis=true;
   roamLabel.BackColor=panel;roamLabel.Padding=new Padding(12,0,12,0);
   roamLabel.TextAlign=ContentAlignment.MiddleLeft;
   foreach(var label in new[]{status,summary,roamLabel})label.UseMnemonic=false;
   roaming.CheckedChanged+=delegate{ResetWatch();};
   ResetWatch();
   automatic.CheckedChanged+=delegate{attempted.Clear();nextAuto=DateTime.UtcNow.AddSeconds(3);};
   settings.Click+=delegate{Launch("ms-settings:network-wifi");};
   login.Click+=delegate{Launch(portalUrl);};
   refresh.Click+=async delegate{await LoadNetworks(false);};
   action.Click+=async delegate{await Choose();};

   Pixels.Apply(this);
   VisibleChanged+=async delegate{if(Visible&&!working)await LoadNetworks(true);};
   FormClosing+=delegate(object sender,FormClosingEventArgs e){
    if(working&&e.CloseReason==CloseReason.UserClosing)Hide();
   };
  }
  void Launch(string url){
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch{status.Text="Open Windows Wi-Fi settings to continue.";}
  }
  void Add(Control c,int x,int y,int w,int h){c.SetBounds(x,y,w,h);Controls.Add(c);}
  void Caption(string text,int x,int y,int w){
   Add(new Label{Text=text,ForeColor=soft,Font=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel)},x,y,w,22);
  }
  void AddButton(Button b,string text,int x,int y,int w){
   Add(b,x,y,w,44);b.Text=text;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;
   b.BackColor=line;b.ForeColor=white;b.Cursor=Cursors.Hand;
   b.Font=new Font("Segoe UI",15,FontStyle.Bold,GraphicsUnit.Pixel);
  }
  static string Kind(Network n){
   if(n.Connected)return "Connected";
   if(!n.CanJoin&&(n.Saved||n.Open))return "Unavailable";
   if(n.Open)return "Open Wi-Fi";
   if(n.Saved)return n.AutoEligible?"Saved  /  Auto":"Saved";
   return "Sign-in required";
  }
  void DrawRow(object sender,DrawItemEventArgs e){
   if(e.Index<0)return;
   var n=(Network)list.Items[e.Index];var g=e.Graphics;var state=g.Save();Pixels.Begin(g);int y=Pixels.Unit(e.Bounds.Y);
   bool selected=(e.State&DrawItemState.Selected)!=0;
   Fill(g,selected?Highlight:panel,0,y,Pixels.Unit(e.Bounds.Width),52);
   if(selected)Fill(g,mint,0,y,4,52);
   if(e.Index>0&&!selected)Fill(g,line,15,y,Pixels.Unit(e.Bounds.Width)-30,1);
   Txt(g,n.Name,16,y+3,365,16,white,true);
   Txt(g,Kind(n)+(n.Open?(n.Connected?"   /   Open Wi-Fi":""):"   /   "+n.Security),16,y+25,365,13,n.Connected?mint:soft);
   double rate;
   bool tested=readings.TryGetValue(n.Key,out rate);
   Txt(g,tested?rate.ToString("0.00")+" Mbps":"Untested",388,y+12,143,14,tested?mint:soft,tested);
   for(int i=0;i<4;i++){
    int height=5+4*i;
    Fill(g,n.Level>25*i?(n.Connected?mint:blue):line,540+9*i,y+34-height,6,height);
   }
   Txt(g,n.Level+"%",588,y+12,64,16,white,true);
   g.Restore(state);
   if((e.State&DrawItemState.Focus)!=0)e.DrawFocusRectangle();
  }
  void Buttons(){
   var n=list.SelectedItem as Network;
   action.Text=n==null?"Select a network":n.Connected?"Test internet":n.Open?"Join public Wi-Fi":n.Saved?"Connect saved Wi-Fi":"Set up in Windows";
   action.Enabled=!working&&n!=null&&(n.Connected||n.CanJoin||(!n.Saved&&!n.Open));
   refresh.Text=working?"Working...":"Refresh";
   refresh.Enabled=!working;login.Enabled=!working&&list.Items.Cast<Network>().Any(nw=>nw.Connected);
   list.Enabled=!working;
  }
  void SelectionHint(){
   var n=list.SelectedItem as Network;
   if(n!=null&&!working){
    if(n.Connected){status.Text="Connected to "+n.Name+". Select Test internet for a new reading.";return;}
    if(n.Open)status.Text="Open Wi-Fi. Confirm the network name with the venue before joining.";
    else if(!n.Saved)status.Text="Use Windows to enter the password or sign in.";
    else status.Text=n.CanJoin?"Saved network. Switching may briefly interrupt your connection.":"Windows cannot join this network right now.";
   }
  }
  static List<Network> Ranked(IEnumerable<Network> all){
   return all.GroupBy(n=>new{n.Name,n.Security,n.Open})
    .Select(group=>group.OrderByDescending(n=>n.Connected).ThenByDescending(n=>n.AutoEligible)
     .ThenByDescending(n=>n.CanJoin).ThenByDescending(n=>n.Level).First())
    .OrderByDescending(n=>n.Level).ThenBy(n=>n.Name).ToList();
  }
  internal static Network Pick(IEnumerable<Network> all,HashSet<string> tried){
   return all.OrderByDescending(n=>n.Level).FirstOrDefault(n=>n.Saved&&n.AutoEligible&&!n.Open&&n.CanJoin&&!tried.Contains(n.Key));
  }
  Network Populate(List<Network> all){
   var rows=Ranked(all);
   list.BeginUpdate();list.Items.Clear();list.Items.AddRange(rows.ToArray());list.EndUpdate();
   var current=rows.FirstOrDefault(n=>n.Connected);
   list.SelectedItem=current??rows.FirstOrDefault(n=>n.Saved&&n.CanJoin)??rows.FirstOrDefault(n=>n.Open&&n.CanJoin)??rows.FirstOrDefault();
   var best=rows.Where(n=>readings.ContainsKey(n.Key)).OrderByDescending(n=>readings[n.Key]).FirstOrDefault();
   string comparison=best==null?"A speed check downloads 300 KB from Cloudflare.":rows.Count(n=>readings.ContainsKey(n.Key))>1?"Fastest this session    /    "+best.Name+"   /   "+readings[best.Key].ToString("0.00")+" Mbps":"Only "+best.Name+" tested. Connect to another network to compare speeds.";
   summary.Text=Recommendation(rows)??comparison;
   return current;
  }
  async Task LoadNetworks(bool check){
   if(working)return;
   working=true;Buttons();status.Text="Looking for nearby Wi-Fi...";summary.Text="A speed check downloads 300 KB from Cloudflare.";
   try{
    adapter=await Task.Run(delegate{
     Guid id;Signal signal;bool disconnected;
     if(!TryNative(out id,out signal,out disconnected)&&!Guid.TryParse(Field(Read("interfaces"),"GUID"),out id))throw new InvalidOperationException();
     return id;
    });
    if(RequestScan(adapter))await Task.Delay(3500);
    var all=await Task.Run(()=>WifiApi.List(adapter));
    if(IsDisposed)return;
    var connected=Populate(all);
    if(connected!=null&&check)await Test(connected);
    else status.Text=all.Count==0?"No networks found. Check Wi-Fi and Windows location access.":connected==null?"Choose a network to connect.":"Connected to "+connected.Name+". Select Test internet to check speed.";
   }catch{status.Text="Wi-Fi scan unavailable. Check Wi-Fi and Windows location access.";summary.Text="";list.Items.Clear();}
   finally{working=false;if(!IsDisposed)Buttons();}
  }
  static double Probe(){
   var psi=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"curl.exe"),
    "-q -s --max-time 12 -o NUL -w \"%{http_code} %{size_download} %{speed_download}\" \"https://speed.cloudflare.com/__down?bytes=300000&x="+Guid.NewGuid()+"\""){
    CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true};
   using(var p=Process.Start(psi)){
    string[] parts=p.StandardOutput.ReadToEnd().Split(' ');p.WaitForExit();double bytes;
    if(p.ExitCode==0&&parts.Length==3&&parts[0]=="200"&&parts[1]=="300000"&&
       double.TryParse(parts[2],NumberStyles.Number,CultureInfo.InvariantCulture,out bytes))return bytes*8/1000000;
   }
   try{
    var req=(HttpWebRequest)WebRequest.Create(portalUrl);
    req.AllowAutoRedirect=false;req.Timeout=5000;req.ReadWriteTimeout=5000;
    using(var response=(HttpWebResponse)req.GetResponse())
    using(var reader=new StreamReader(response.GetResponseStream())){
     char[] buf=new char[64];
     if(response.StatusCode!=HttpStatusCode.OK||new string(buf,0,reader.ReadBlock(buf,0,64)).Trim()!="Microsoft Connect Test")return -1;
    }
    return 0;
   }catch{return -2;}
  }
  async Task Test(Network n){
   status.Text="Testing internet on "+n.Name+"...";
   var rate=await Task.Run(()=>Probe());
   var rows=await Task.Run(()=>WifiApi.List(adapter));
   if(IsDisposed)return;
   var current=rows.FirstOrDefault(x=>x.Connected);
   if(current==null||current.Key!=n.Key){Populate(rows);status.Text="Connection changed. Test again.";return;}
   readings.Remove(n.Key);
   if(rate>0)readings[n.Key]=rate;
   Populate(rows);
   status.Text=rate>0?"Internet available on "+n.Name+"   /   "+rate.ToString("0.00")+" Mbps download":
    rate==0?"Internet reachable. Speed check unavailable.":rate==-1?"This network may need a sign-in. Select Open sign-in.":"Internet unconfirmed. Try Open sign-in or test again.";
  }
  async Task Choose(){
   Network n=list.SelectedItem as Network;
   if(working||n==null)return;
   if(!n.Connected&&!n.Saved&&!n.Open){Launch("ms-settings:network-wifi");return;}
   working=true;Buttons();
   try{
    if(!n.Connected){
     var question="Connect to \""+n.Name+"\"? This may interrupt your current connection.";
     if(n.Open)question+="\n\nThis network is unencrypted. Only continue if you recognize it and have permission to use it.";
     if(MessageBox.Show(this,question,"Switch Wi-Fi",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     ResetWatch();manualKey=n.Key;
     await Connect(adapter,n,false);
    }else await Test(n);
   }catch(Exception ex){status.Text="Could not complete the request. "+ex.Message;}
   finally{working=false;if(!IsDisposed)Buttons();}
  }
  async Task<bool> Connect(Guid id,Network n,bool auto,string from=null){
   status.Text="Connecting to "+n.Name+"...";
   if(auto&&!(from==null?automatic.Checked:roaming.Checked))return false;
   await Task.Run(()=>WifiApi.Join(id,n,auto,from));
   for(int i=0;i<15&&!IsDisposed;i++){
    await Task.Delay(1000);
    var rows=await Task.Run(()=>WifiApi.List(id));
    if(IsDisposed)return false;
    var joined=rows.FirstOrDefault(x=>x.Connected&&x.Name==n.Name&&(x.Key==n.Key||(n.Open&&x.Open)));
    if(joined!=null){
     attempted.Clear();adapter=id;Populate(rows);
     if(from==null)await Test(joined);
     else status.Text="Connected to "+joined.Name+". Select Test internet to check speed.";
     return true;
    }
   }
   status.Text="Connection not confirmed. Refresh or check Windows Wi-Fi settings.";
   return false;
  }
  Network Observe(Guid id,List<Network> rows,DateTime now){
   var source=rows.FirstOrDefault(n=>n.Connected);
   if(source==null||source.Key!=manualKey)manualKey=null;
   var better=WifiApi.Stronger(rows,source);
   if(now<cooldown)return null;
   if(better==null||source.Key==manualKey){ResetWatch();return null;}
   if(sampleAdapter!=id||source.Key!=sourceKey||candidateKey!=better.Key||
      now-previousCheck>TimeSpan.FromSeconds(9)){
    ResetWatch();sampleAdapter=id;sourceKey=source.Key;candidateKey=better.Key;firstWeak=now;
   }
   previousCheck=now;
   if(now-firstWeak<TimeSpan.FromSeconds(20))return null;
   RoamMessage("Stronger saved Wi-Fi: "+better.Name+" ("+better.Level+"% vs "+source.Level+"%).");
   return roaming.Checked?better:null;
  }
  async Task CheckRoaming(Guid id){
   evaluating=true;
   bool switching=false;
   nextCheck=DateTime.UtcNow.AddSeconds(5);
   try{
    var rows=await Task.Run(()=>WifiApi.List(id));
    if(IsDisposed||working)return;
    var candidate=Observe(id,rows,DateTime.UtcNow);
    if(candidate==null||Visible||CanSwitch==null||!CanSwitch())return;
    switching=true;working=true;Buttons();
    var from=sourceKey;
    ResetWatch();
    cooldown=DateTime.UtcNow.AddMinutes(5);
    RoamMessage("Switching to "+candidate.Name+"...");
    bool joined=await Connect(id,candidate,true,from);
    if(!IsDisposed)RoamMessage(joined?"Switched to "+candidate.Name+". Roaming paused for 5 minutes.":"Switch not confirmed. Roaming paused for 5 minutes.");
   }catch{
    if(!IsDisposed){
     ResetWatch();
     if(switching)RoamMessage("Switch stopped. Roaming paused for 5 minutes.");
    }
   }finally{
    evaluating=false;
    if(switching){working=false;if(!IsDisposed)Buttons();}
   }
  }
  internal async void AutoTick(Guid id,bool disconnected,bool connected){
   if(IsDisposed||working||evaluating||id==Guid.Empty)return;
   if(connected&&!disconnected){
    attempted.Clear();
    if(DateTime.UtcNow>=nextCheck&&DateTime.UtcNow>=cooldown)await CheckRoaming(id);
    return;
   }
   manualKey=null;
   if(sourceKey!=null||DateTime.UtcNow>=cooldown&&RoamHint!="")ResetWatch();
   if(!disconnected||!automatic.Checked||DateTime.UtcNow<nextAuto)return;
   if(DateTime.UtcNow>=retryAt){attempted.Clear();retryAt=DateTime.UtcNow.AddMinutes(5);}
   nextAuto=DateTime.UtcNow.AddSeconds(30);working=true;Buttons();
   try{
    var rows=await Task.Run(()=>WifiApi.List(id));
    if(IsDisposed||!automatic.Checked||rows.Any(n=>n.Connected))return;
    adapter=id;Populate(rows);
    var candidate=Pick(rows,attempted);
    if(candidate==null){status.Text="No eligible saved networks. Choose one manually or refresh.";return;}
    attempted.Add(candidate.Key);
    await Connect(id,candidate,true);
   }catch{status.Text="Auto-connect failed. Check Windows Wi-Fi settings.";}
   finally{working=false;if(!IsDisposed)Buttons();}
  }
 }
}




