using System;
using System.Drawing;
using System.Drawing.Drawing2D;

using System.Linq;
using System.Windows.Forms;

partial class Radar {
 sealed partial class Widget {
  bool dark;
  int page;
  readonly ToolStripMenuItem theme=new ToolStripMenuItem();
  readonly Tile[] tabs={new Tile(),new Tile(),new Tile()};
  readonly Tile[] actions={new Tile(),new Tile(),new Tile(),new Tile(),new Tile(),new Tile()};
  Color Paper{get{return dark?C("121622"):C("FAFBFF");}}
  Color Ink{get{return dark?C("F5F7FF"):C("182039");}}
  Color Muted{get{return dark?C("B1BBD3"):C("55617A");}}
  Color Primary{get{return dark?C("A7BEFF"):C("3055D5");}}
  Color Tint{get{return dark?C("242C42"):C("EBEFFF");}}
  Color Surface{get{return dark?C("1D2333"):C("EEF1F8");}}
  Color Rule{get{return dark?C("30394F"):C("DDE3F0");}}
  Color SmallAccent{get{return dark?C("6FDFCE"):C("007F73");}}
  bool Busy{get{return app.measuring||app.target!=""||app.dialogOpen||app.finder.Connecting||!app.Enabled;}}
  static void Box(Graphics g,Rectangle r,int radius,Color c){
   using(var p=RoundRect(r,radius))using(var b=new SolidBrush(c))g.FillPath(b,p);
  }
  static void Type(Graphics g,string t,float x,float y,float w,float h,float px,Color color,bool heavy=false,bool centered=false){
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
   if(centered)flags|=TextFormatFlags.HorizontalCenter;
   using(var f=new Font(heavy?"Segoe UI Semibold":"Segoe UI",Pixels.Px(px),FontStyle.Regular,GraphicsUnit.Pixel))
    TextRenderer.DrawText(g,t,f,Pixels.Bounds((int)x,(int)y,(int)w,(int)h),color,flags);
  }
  sealed class Tile:Button {
   internal Widget host;
   internal int symbol;
   bool hover,held;
   public Tile(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;DoubleBuffered=true;Cursor=Cursors.Hand;TabStop=true;}
   protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
   protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hover=held=false;Invalidate();}
   protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);held=true;Invalidate();}
   protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);held=false;Invalidate();}
   protected override void OnPaint(PaintEventArgs e){
    if(host==null)return;
    var g=e.Graphics;Pixels.Begin(g);g.SmoothingMode=SmoothingMode.AntiAlias;
    bool tab=symbol>=10&&symbol<13,active=tab&&symbol==10+host.page;
    bool primary=this==host.test,tool=symbol>=20,icon=symbol<3;
    Color fg=primary?(host.dark?host.Paper:Color.White):active?host.Primary:tab||icon?host.Muted:host.Ink;
    Color fill=primary?host.Primary:tool||this==host.details?host.Surface:tab?(active?host.Paper:host.Surface):host.Paper;
    if(this==host.pin&&host.TopMost){fill=host.Tint;fg=host.Primary;}
    if(!Enabled){fill=host.Surface;fg=host.Muted;}
    g.Clear(tab?host.Surface:host.Paper);
    int w=Pixels.Unit(Width),h=Pixels.Unit(Height);
    var r=new Rectangle(0,0,w-1,h-1);
    Box(g,r,tab?9:12,fill);
    if((hover||held)&&Enabled)Box(g,r,tab?9:12,Color.FromArgb(held?42:22,primary?Color.Black:host.Primary));
    if(icon)host.Mark(g,symbol,w/2,h/2,fg);
    else if(tab)Type(g,Text,0,0,w,h,14,fg,true,true);
    else{
     int sx=tool?17:Text.Length>=12?31:35;
     host.Mark(g,symbol,sx,h/2,primary?fg:host.Primary);
     Type(g,Text,sx+14,0,w-sx-20,h,tool?13f:14,fg,true);
    }
    if(Focused&&ShowFocusCues)using(var p=new Pen(primary?fg:host.Primary,1.6f))using(var path=RoundRect(new Rectangle(3,3,w-7,h-7),8))g.DrawPath(p,path);
   }
  }
  void Mark(Graphics g,int symbol,int x,int y,Color color){
   var state=g.Save();g.TranslateTransform(x,y);
   using(var p=new Pen(color,1.8f)){
    p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
    switch(symbol){
     case 0:
      g.DrawLines(p,new[]{new Point(-5,-8),new Point(5,-8),new Point(4,-2),new Point(7,2),new Point(-7,2),new Point(-4,-2),new Point(-5,-8)});
      g.DrawLine(p,0,2,0,8);break;
     case 1:
      int d=compact?3:-3;
      g.DrawLines(p,new[]{new Point(-6,-d),new Point(0,d),new Point(6,-d)});break;
     case 2:for(int i=-1;i<=1;i++)Dot(g,color,i*6,0,2);break;
     case 3:g.DrawArc(p,-8,-6,16,16,145,250);g.DrawLine(p,0,2,4,-2);Dot(g,color,0,2,2);break;
     case 4:g.DrawEllipse(p,-7,-7,14,14);Dot(g,color,0,0,3);
      g.DrawLine(p,0,-9,0,-6);g.DrawLine(p,0,6,0,9);g.DrawLine(p,-9,0,-6,0);g.DrawLine(p,6,0,9,0);break;
     case 20:for(int i=0;i<3;i++)g.DrawLine(p,-6+i*6,6,-6+i*6,new int[]{-1,-7,-4}[i]);break;
     case 21:g.DrawEllipse(p,-8,-8,16,16);g.DrawArc(p,-4,-4,8,8,15,260);g.DrawLine(p,0,0,6,-6);break;
     case 22:for(int r=6;r<13;r+=5)g.DrawArc(p,-r,5-r,r*2,r*2,225,90);Dot(g,color,0,5,2);break;
     case 23:g.DrawLines(p,new[]{new Point(-9,0),new Point(-5,0),new Point(-2,-7),new Point(2,7),new Point(5,0),new Point(9,0)});break;
     case 24:g.DrawArc(p,-8,-8,16,16,200,310);g.DrawLine(p,0,-4,0,0);g.DrawLine(p,0,0,4,2);g.DrawLine(p,-8,-7,-8,-2);g.DrawLine(p,-8,-2,-4,-2);break;
     case 25:g.DrawEllipse(p,-7,-7,14,14);using(var b=new SolidBrush(color))g.FillPie(b,-7,-7,14,14,90,180);break;
    }
   }
   g.Restore(state);
  }
  void Make(Tile b,int symbol,string label,int x,int y,int w,int h){
   b.symbol=symbol;b.host=this;b.Bounds=Pixels.Bounds(x,y,w,h);b.AccessibleName=label;
   if(symbol>=3)b.Text=label;
   tips.SetToolTip(b,label);Controls.Add(b);
  }
  void BuildPanel(){
   Make(pin,0,"Keep on top",243,13,36,36);
   Make(size,1,"Collapse",281,13,36,36);
   Make(more,2,"Menu",319,13,36,36);
   var labels=new[]{"Live","Last test","Tools"};
   for(int i=0;i<3;i++){
    int at=i;Make(tabs[i],10+i,labels[i],19+111*i,65,110,32);
    tabs[i].Click+=delegate{SelectPanel(at);};
   }
   var tools=new[]{"Dashboard","Nearby radar","Smart Connect","Network Doctor","Test history","Dark theme"};
   for(int i=0;i<6;i++)Make(actions[i],20+i,tools[i],16+173*(i%2),111+47*(i/2),165,40);
   actions[0].Click+=delegate{Open(View.Home);};
   actions[1].Click+=delegate{Open(View.Radar);};
   actions[2].Click+=delegate{Connect();};
   actions[3].Click+=delegate{app.BlockingDialog(app.OpenDoctor);};
   actions[4].Click+=delegate{app.BlockingDialog(app.OpenHistory);};
   actions[5].Click+=delegate{SwitchTheme();};
   Make(test,3,"Test internet",16,253,165,43);
   Make(details,4,"Spot radar",189,253,165,43);
   SetTheme();
  }
  void SetTheme(){
   BackColor=Paper;app.Theme(dark);menu.BackColor=panel;menu.ForeColor=white;
   theme.Text=actions[5].AccessibleName=actions[5].Text=dark?"Light theme":"Dark theme";
   tips.SetToolTip(actions[5],theme.Text);
   Invalidate(true);
  }
  void SwitchTheme(){dark=!dark;SetTheme();Save();}
  void SelectPanel(int n){
   page=n;
   for(int i=0;i<3;i++){
    tabs[i].Visible=!compact;
    tabs[i].AccessibleDescription=i==page?"Selected":"";
    tabs[i].Invalidate();
   }
   foreach(var b in actions)b.Visible=!compact&&n==2;
   RefreshActions();Invalidate();
  }
  void RefreshActions(){
   test.Enabled=!Busy&&!dialsRunning;
   test.Text=app.measuring?"Testing "+Math.Max(0,(Environment.TickCount-app.started)/1000)+" s":app.current.level<0?"Connect":"Test internet";
   test.AccessibleName=test.Text;
   tips.SetToolTip(pin,TopMost?"Unpin widget":"Keep widget on top");
   tips.SetToolTip(test,app.current.level<0?"Choose an available network":"Measure speed and latency using up to 9 MB.");
   details.Enabled=!Busy;
   actions[0].Enabled=actions[1].Enabled=app.Enabled;
   actions[2].Enabled=actions[4].Enabled=!Busy;
   actions[3].Enabled=!Busy&&app.current.level>=0;
  }
  void Header(Graphics g,bool online,int q){
   using(var p=RoundRect(new Rectangle(16,13,37,37),12))
   using(var grad=new LinearGradientBrush(new Point(17,13),new Point(49,51),online?C("508BFF"):Muted,online?C("3D39D2"):Muted))g.FillPath(grad,p);
   using(var pen=new Pen(Color.White,2.3f)){
    pen.StartCap=pen.EndCap=LineCap.Round;
    for(int r=6;r<=11;r+=5)g.DrawArc(pen,34-r,37-r,2*r,2*r,224,92);
    Dot(g,Color.White,34,37,2);
   }
   Type(g,online?app.current.name:"Disconnected",61,8,compact?122:179,23,compact?15:17,Ink,true);
   bool guiding=app.search.active&&app.search.cue!=Search.Cue.Wait&&app.search.cue!=Search.Cue.Explore;
   Type(g,online?(guiding?app.search.Title:app.current.band+"   ·   Ch "+app.current.ch):"Choose a network",61,30,compact?122:177,21,13f,guiding?SmallAccent:Muted);
   if(compact){
    Type(g,online?q+"%":"—",181,6,61,34,19,Primary,true,true);
    for(int i=0;i<5;i++){
     var r=new Rectangle(190+i*9,42,7,4);
     Box(g,r,2,online&&q>20*i?Primary:Rule);
    }
   }
  }
  void Spark(Graphics g){
   var values=app.history;int count=values.Count;
   if(count==0)return;
   for(int i=0;i<3;i++)Fill(g,Rule,163,120+21*i,181,1);
   var pts=values.Select((v,i)=>new PointF(344-(count-i-1)*4.16f,169-v*.55f)).ToArray();
   var last=pts[count-1];
   if(count>1){
    using(var path=new GraphicsPath())
    using(var pen=new Pen(Primary,2.4f))
    using(var fade=new LinearGradientBrush(new Rectangle(160,111,190,65),Color.FromArgb(97,Primary),Color.FromArgb(0,Primary),90f)){
     path.AddLines(pts);pen.LineJoin=LineJoin.Round;g.DrawPath(pen,path);
     path.AddLine(last.X,175,pts[0].X,175);path.CloseFigure();g.FillPath(fade,path);
    }
   }
   Dot(g,Color.FromArgb(33,Primary),344,(int)last.Y,8);
   Dot(g,Primary,344,(int)last.Y,4);
  }
  void RateColumn(Graphics g,int x,bool up){
   var color=up?SmallAccent:Primary;int sign=up?-1:1;
   using(var p=new Pen(color,1.8f)){
    p.StartCap=p.EndCap=LineCap.Round;
    g.DrawLine(p,x+6,191,x+6,203);
    g.DrawLines(p,new[]{new Point(x+1,197+sign),new Point(x+6,197+6*sign),new Point(x+11,197+sign)});
   }
   Type(g,up?"Sending now":"Receiving now",x+17,186,121,22,13,Muted,true);
   Type(g,Rate(up?app.traffic.Up:app.traffic.Down),x-1,205,147,30,20,Ink,true);
  }
  void Live(Graphics g,int q){
   if(q<0){
    Type(g,"No Wi-Fi connection",18,119,330,40,23,Ink,true);
    Type(g,"Select Connect to choose a network.",18,159,335,28,15,Muted);
    return;
   }
   Type(g,q+"%",16,101,145,57,42,Ink,true);
   Type(g,"Wi-Fi signal",19,148,138,24,14,q<45?(dark?C("FFCC87"):C("A24900")):SmallAccent,true);
   Spark(g);
   Box(g,new Rectangle(16,180,338,61),13,Surface);
   Fill(g,Rule,184,191,1,38);
   RateColumn(g,32,false);RateColumn(g,201,true);
  }
  bool dialsRunning;
  bool estimatedDown;
  string DialCaption{
   get{
    if(dialPhase==0)return dialTime<1400?"Starting up":"Measuring latency";
    if(dialPhase==1)return downTarget<0?"Measuring download":"Download preview · testing…";
    return upTarget<0?"Measuring upload":"Upload preview · testing…";
   }
  }
  int dialPhase,dialTime;
  double dialDown,dialUp,downTarget,upTarget;
  async System.Threading.Tasks.Task RunDials(){
   var clock=System.Diagnostics.Stopwatch.StartNew();
   int last=0;
   dialTime=dialPhase=0;dialDown=dialUp=0;downTarget=upTarget=-1;
   dialsRunning=true;
   estimatedDown=false;
   var progress=new Progress<Quality.Reading>(value=>{
    if(!dialsRunning)return;
    dialPhase=value.Phase;downTarget=value.Down;upTarget=value.Up;
    estimatedDown=value.Estimated;
   });
   using(var cockpit=new Cockpit(this))
   using(var timer=new System.Windows.Forms.Timer{Interval=16}){
    timer.Tick+=delegate{
     dialTime=(int)clock.ElapsedMilliseconds;
     double ease=1-Math.Exp(-(dialTime-last)/125.0);last=dialTime;
     dialDown+=(Math.Max(0,downTarget)-dialDown)*ease;
     dialUp+=(Math.Max(0,upTarget)-dialUp)*ease;
     if(!cockpit.IsDisposed&&cockpit.Visible)cockpit.Invalidate();
     else if(Visible&&!compact&&page==1)Invalidate(Pixels.Bounds(8,101,354,150));
    };
    try{
     cockpit.Show(this);
     timer.Start();
     await app.RunQuality(progress);
    }finally{
     timer.Stop();dialsRunning=false;
     if(!cockpit.IsDisposed)cockpit.Close();
     if(!IsDisposed)Invalidate();
    }
   }
  }
  void DrawDials(Graphics g){
   DrawDial(g,99,false,dialDown,downTarget);
   DrawDial(g,271,true,dialUp,upTarget);
   Type(g,DialCaption,12,225,346,23,13,Muted,true,true);
  }
  void DrawDial(Graphics g,int cx,bool upload,double speed,double target){
   Color accent=upload?SmallAccent:Primary;
   int cy=186;
   double fraction=Math.Min(1,Math.Log10(1+speed)/3);
   if(dialPhase==0){
    double t=Math.Max(0,Math.Min(1,(dialTime-(upload?120:0))/1200.0));
    fraction=Math.Pow(Math.Sin(Math.PI*t),2);
   }
   Type(g,upload?"UPLOAD":"DOWNLOAD",cx-80,102,160,22,12,accent,true,true);
   var rim=new Rectangle(cx-56,cy-56,112,112);
   using(var track=new Pen(Rule,6))
   using(var glow=new Pen(Color.FromArgb(42,accent),11))
   using(var arc=new Pen(accent,5)){
    track.StartCap=track.EndCap=arc.StartCap=arc.EndCap=LineCap.Round;
    g.DrawArc(track,rim,170,200);
    if(fraction>0.001){
     g.DrawArc(glow,rim,170,(float)(200*fraction));
     g.DrawArc(arc,rim,170,(float)(200*fraction));
    }
   }
   using(var ticks=new Pen(Muted,1)){
    for(int i=0;i<=30;i++){
     double angle=(170+i*200.0/30)*Math.PI/180;
     float x=(float)Math.Cos(angle),y=(float)Math.Sin(angle);
     int r=i%5==0?41:46;
     ticks.Width=i%5==0?2:1;
     g.DrawLine(ticks,cx+x*r,cy+y*r,cx+x*50,cy+y*50);
    }
   }
   double a=(170+200*fraction)*Math.PI/180;
   float dx=(float)Math.Cos(a),dy=(float)Math.Sin(a);
   using(var needle=new SolidBrush(dark?C("FF8869"):C("D74223")))
    g.FillPolygon(needle,new[]{new PointF(cx+dx*48,cy+dy*48),new PointF(cx+dy*3,cy-dx*3),new PointF(cx-dy*3,cy+dx*3)});
   Dot(g,accent,cx,cy,5);Dot(g,Paper,cx,cy,2);
   string number=target<0?"—":(!upload&&estimatedDown?"~":"")+target.ToString("0.00");
   Type(g,number+" Mbps",cx-84,197,168,28,18,Ink,true,true);
  }
  void LastTest(Graphics g){
   if(dialsRunning&&app.current.level>=0&&app.testMessage==""){DrawDials(g);return;}
   var r=app.results.FirstOrDefault(x=>x.Network==app.current.name&&x.AccessPoint==app.current.id&&app.current.id!="");
   if(app.measuring||r==null||app.testMessage!=""||app.current.level<0){
    string title=app.current.level<0?"No Wi-Fi connection":app.measuring?"Testing your connection":app.testMessage!=""?"Test update":"No test here yet";
    string help=app.current.level<0?"Connect to see results for that network.":app.measuring?"Checking speed and response time…":app.testMessage!=""?app.testMessage:"Select Test internet to check this Wi-Fi.";
    Type(g,title,19,121,330,35,21,Ink,true);Type(g,help,19,157,334,31,14,Muted);
    if(app.measuring){
     Box(g,new Rectangle(20,204,327,6),3,Rule);
     int x=Math.Abs((Environment.TickCount-app.started)/85%500-250);
     Box(g,new Rectangle(20+x,204,77,6),3,Primary);
    }else if(r==null&&app.current.level>=0)Type(g,"One test uses up to 9 MB.",19,191,334,25,13,Muted);
    return;
   }
   var q=r.Data;
   Type(g,r.When.ToString("MMM d, HH:mm")+"   ·   "+Finder.Stability(q),19,105,333,28,13,Muted,true);
   Box(g,new Rectangle(16,136,338,68),12,Surface);
   string[] labels={q.PartialDownload?"Down (est.)":"Download","Upload","Ping"};
   double[] data={q.Download,q.Upload,q.Latency};
   for(int i=0;i<3;i++){
    int x=27+112*i;
    Type(g,labels[i],x,142,105,21,12.5f,Muted);
    Type(g,Value(data[i],i==2?" ms":" Mbps"),x,163,109,31,15,Ink,true);
   }
   using(var font=new Font("Segoe UI",13,GraphicsUnit.Pixel))
   Pixels.Text(g,q.Advice??"",font,new Rectangle(18,209,337,41),Ink,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak);
  }
  protected override void OnPaint(PaintEventArgs e){
   base.OnPaint(e);
   var g=e.Graphics;Pixels.Begin(g);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var b=RoundRect(new Rectangle(0,0,WidthPx-1,(compact?62:HeightPx)-1),compact?21:23))
   using(var p=new Pen(dark?C("374052"):C("CED7EB"),2))g.DrawPath(p,b);
   int q=app.current.level;
   Header(g,q>=0,q);
   if(compact)return;
   Box(g,new Rectangle(16,62,338,38),12,Surface);
   if(page==0)Live(g,q);
   if(page==0&&q>=0&&app.target==""&&!app.measuring&&app.history.Count<2)Type(g,"Reading signal…",158,117,186,42,13,Muted,false,true);
   if(page==1)LastTest(g);
  }
 }
}

