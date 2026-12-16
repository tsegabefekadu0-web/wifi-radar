using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Radar {
 readonly Button walkButton=new Button();
 Walk walk;
 void Guide(){
  BlockingDialog(delegate{
   using(var radar=new Locator(this)){
    locator=radar;
    try{if(radar.ShowDialog(Visible||widget==null?(Form)this:widget)!=DialogResult.Retry)return;}
    finally{locator=null;}
   }
   using(var window=new Walk(this)){
    walk=window;
    try{window.ShowDialog(Visible||widget==null?(Form)this:widget);}
    finally{walk=null;}
   }
  });
 }
 sealed class Walk:Form {
  readonly Radar app;
  internal enum Stage { Ready, Sample, Move, Return, Done, Lost }
  internal Stage stage;
  internal int position,remaining,winner=-1;
  readonly int[] dx={0,0,1,0,-1},dy={0,-1,0,1,0};
  readonly string[] names={"Start","Ahead","Right","Behind","Left"};
  readonly double[] values=new double[5];
  readonly List<int> readings=new List<int>();
  readonly Button main=new Button(),skip=new Button(),stop=new Button();
  internal readonly CheckBox speed=new CheckBox();
  string network,ap;
  Task<Quality> probe;
  bool paused,pausedForWindow;
  int lastTick;
  const int Seconds=8;
  internal Walk(Radar owner){
   app=owner;Text="Wi-Fi Radar  /  Guide me";ClientSize=new Size(480,560);
   AutoScaleMode=AutoScaleMode.None;BackColor=bg;ForeColor=white;DoubleBuffered=true;
   FormBorderStyle=FormBorderStyle.FixedDialog;StartPosition=FormStartPosition.CenterScreen;
   MaximizeBox=false;ShowInTaskbar=false;Icon=owner.Icon;
   speed.SetBounds(30,448,425,36);speed.Text="Rank by download speed instead  (about 2.7 MB)";
   speed.Font=new Font("Segoe UI",14,GraphicsUnit.Pixel);Controls.Add(speed);
   ButtonAt(main,24,196);ButtonAt(skip,230,112);ButtonAt(stop,352,104);
   main.BackColor=blue;main.ForeColor=panel;
   main.Click+=delegate{
    if(!Running)StartWalk();
    else{paused=!paused;pausedForWindow=false;lastTick=Environment.TickCount;UpdateButtons();}
   };
   skip.Click+=delegate{if(stage==Stage.Move){BeginReturn();UpdateButtons();}};
   stop.Click+=delegate{Close();};
   Resize+=delegate{if(WindowState==FormWindowState.Minimized&&Running){paused=true;pausedForWindow=true;UpdateButtons();}};
   Pixels.Apply(this);
   foreach(var b in new[]{main,skip,stop})Soften(b,Pixels.Px(10));
   speed.CheckedChanged+=delegate{if(!Running){stage=Stage.Ready;Reset();UpdateButtons();}};
   CancelButton=stop;Reset();UpdateButtons();
  }
  void ButtonAt(Button b,int x,int width){
   b.SetBounds(x,491,width,45);b.ForeColor=white;b.BackColor=line;b.FlatStyle=FlatStyle.Flat;
   b.FlatAppearance.BorderSize=0;b.Font=new Font("Segoe UI Semibold",15,GraphicsUnit.Pixel);
   b.Cursor=Cursors.Hand;Controls.Add(b);
  }
  bool Running{get{return stage==Stage.Sample||stage==Stage.Move||stage==Stage.Return;}}
  void Reset(){
   for(int i=0;i<5;i++)values[i]=-1;
   winner=-1;position=0;paused=false;pausedForWindow=false;
  }
  internal void StartWalk(){
   if(app.current.level<0||app.measuring)return;
   Reset();probe=null;network=app.current.name;lastTick=Environment.TickCount;
   BeginSample();UpdateButtons();
  }
  void BeginSample(){
   stage=Stage.Sample;readings.Clear();ap=app.current.id;
   if(speed.Checked){
    app.measuring=true;app.started=Environment.TickCount;
    probe=Task.Run(()=>Quality.Measure());
    ReleaseProbe(probe);
   }
  }
  async void ReleaseProbe(Task<Quality> task){
   try{await task;}catch(Exception){ /* Failed readings are omitted. */ }
   finally{if(!app.IsDisposed){app.measuring=false;app.SyncControls();}}
  }
  void BeginReturn(){stage=Stage.Return;remaining=Seconds;}
  void Next(){
   if(position==4){
    stage=Stage.Done;winner=Best(values,speed.Checked);return;
   }
   position++;stage=Stage.Move;remaining=Seconds;
  }
  internal static int Best(double[] scores,bool internet){
   var valid=Enumerable.Range(0,scores.Length).Where(i=>scores[i]>=0).OrderByDescending(i=>scores[i]).ToArray();
   if(valid.Length<2)return -1;
   int first=valid[0];
   if(first!=0 && scores[0]>=0 && (internet?scores[first]<=scores[0]*1.10:scores[first]-scores[0]<4))return 0;
   return first;
  }
  internal void Tick(Signal s){
   if(!Running){UpdateButtons();return;}
   if(s.level<0||s.name!=network){
    stage=Stage.Lost;UpdateButtons();return;
   }
   int now=Environment.TickCount;
   if(now-lastTick>4500){paused=true;pausedForWindow=true;}
   lastTick=now;
   if(!paused){
    if(stage==Stage.Move){if(--remaining<=0)BeginSample();}
    else if(stage==Stage.Return){if(--remaining<=0)Next();}
    else if(!string.Equals(s.id,ap,StringComparison.OrdinalIgnoreCase)){
     stage=Stage.Lost;
    }else{
     if(readings.Count<5)readings.Add(s.level);
     if(readings.Count==5&&(probe==null||probe.IsCompleted)){
      if(probe==null)values[position]=readings.OrderBy(v=>v).ElementAt(2);
      else if(probe.Status==TaskStatus.RanToCompletion){
       var q=probe.Result;values[position]=q.Download;
       app.RecordResult(network,ap,"Walk / "+names[position],q);
      }
      probe=null;
      if(position==0)Next();else BeginReturn();
     }
    }
   }
   UpdateButtons();
  }
  void UpdateButtons(){
   if(IsDisposed)return;
   main.Text=!Running?(stage==Stage.Ready?"Start walk":"Start again"):paused?"Resume":"Pause";
   main.Enabled=Running?stage!=Stage.Sample||!speed.Checked||paused:app.current.level>=0&&!app.measuring;
   speed.Visible=!Running;skip.Text="Skip";skip.Visible=stage==Stage.Move;skip.Enabled=!paused;
   stop.Text=Running?"Stop":"Close";
   Invalidate();
  }
  string Score(int i){
   if(values[i]<0)return "—";
   return speed.Checked?values[i].ToString("0.00"):values[i].ToString("0")+"%";
  }
  void Centered(Graphics g,string text,int y,int size,Color color,bool heavy=false){
   using(var f=new Font(heavy?"Segoe UI Semibold":"Segoe UI",size,GraphicsUnit.Pixel))
   Pixels.Text(g,text,f,new Rectangle(12,y,456,size+13),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);var g=e.Graphics;Pixels.Begin(g);g.SmoothingMode=SmoothingMode.AntiAlias;
   Txt(g,"Guided walk",24,14,270,24,white,true);
   Txt(g,app.current.level<0?"Offline":"Live   "+app.current.level+"%",341,19,127,17,mint,true);
   string title="Choose a starting point",help="Pick a landmark straight ahead. Keep it as your reference.";
   string footer="Walk two steps, then return. Skip blocked paths.";
   int arrow=0;
   if(stage==Stage.Sample){
    title="Hold still   ·   "+names[position];
    help=speed.Checked?"Checking download speed and delay…":"Measuring signal   ·   "+readings.Count+" of 5 readings";
    footer="The next move appears automatically.";
   }else if(stage==Stage.Move){
    arrow=position;
    title=new[]{"","Go two steps ahead","Go two steps right","Turn and walk two steps back","Go two steps left"}[position];
    help="From the start point   ·   "+remaining+" s until measurement";
    footer=values[0]<0?"Stop at the new spot and hold still.":"Start   "+Score(0)+(speed.Checked?" Mbps":"")+"     /     Stop at the new spot and hold still.";
   }else if(stage==Stage.Return){
    arrow=(position+1)%4+1;
    title="Return to your starting point";
    help="Face your original landmark again   ·   "+remaining+" s";
    footer=values[position]<0?"No reading here. Continuing the walk.":names[position]+"   "+Score(position)+(speed.Checked?" Mbps":"")+
     (values[0]<0?"":values[position]>values[0]?"   ·   Better than the start":values[position]<values[0]?"   ·   Worse than the start":"   ·   Same as the start");
   }else if(stage==Stage.Lost){
    title="Connection changed";help="Restart to avoid mixing readings from different connections.";
   }else if(stage==Stage.Done){
    arrow=Math.Max(0,winner);
    title=winner<0?"Not enough readings":winner==0?"Stay at your starting point":"Best measured spot: "+names[winner].ToLowerInvariant();
    help=winner<0?"Try again with at least two available spots.":winner==0?"No clear improvement elsewhere.": "From your start, follow the arrow two steps.";
   }
   if(paused&&Running){title="Walk paused";help=pausedForWindow?"Resume from the same position.":"Resume when you are ready.";arrow=0;}
   Centered(g,title,57,22,white,true);Centered(g,help,95,15,soft);
   Card(g,24,139,432,278);
   Txt(g,speed.Checked?"Mbps":"Signal",41,149,90,13,soft,true);
   const int cx=240,cy=275;
   using(var p=new Pen(line,2)){g.DrawLine(p,cx-136,cy,cx+136,cy);g.DrawLine(p,cx,cy-90,cx,cy+90);}
   for(int i=0;i<5;i++){
    int x=cx+dx[i]*136,y=cy+dy[i]*90;
    bool best=stage==Stage.Done&&winner==i;
    bool active=Running&&position==i;
    using(var shape=RoundRect(new Rectangle(x-49,y-30,98,60),14))
    using(var brush=new SolidBrush(best?mint:active?blue:line))g.FillPath(brush,shape);
    Color ink=best||active?panel:white;
    using(var f=new Font("Segoe UI Semibold",14,GraphicsUnit.Pixel)){
     Pixels.Text(g,names[i],f,new Rectangle(x-49,y-25,98,23),ink,TextFormatFlags.HorizontalCenter);
     Pixels.Text(g,Score(i),f,new Rectangle(x-49,y-2,98,24),ink,TextFormatFlags.HorizontalCenter);
    }
   }
   if(arrow>0){
    int x=cx,y=cy;
    int side=stage==Stage.Return?position:arrow;
    x+=dx[side]*86;y+=dy[side]*45;
    using(var p=new Pen(blue,4)){
     p.EndCap=LineCap.ArrowAnchor;
     g.DrawLine(p,x-dx[arrow]*14,y-dy[arrow]*12,x+dx[arrow]*14,y+dy[arrow]*12);
    }
   }
   if(Running)Centered(g,footer,439,15,white,true);
   else if(stage==Stage.Ready)Centered(g,app.current.level<0?"Connect to Wi-Fi to begin.":footer,419,14,soft);
  }
 }
}
