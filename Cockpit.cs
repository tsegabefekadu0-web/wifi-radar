using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Radar {
 sealed partial class Widget {
  sealed class Cockpit : Form {
   readonly Widget host;
   readonly Color ice=C("45DEFF"),fire=C("FF9849"),ink=C("F3F8FF"),muted=C("98AEC6");
   float scale,left,top;
   double road;
   int previous;
   internal Cockpit(Widget widget){
    host=widget;Text="Wi-Fi Radar  /  Speed test";
    AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.None;
    StartPosition=FormStartPosition.Manual;Bounds=Screen.FromControl(widget).Bounds;
    ShowInTaskbar=false;DoubleBuffered=true;BackColor=C("050911");KeyPreview=true;
    TopMost=widget.TopMost;
   }
   protected override void OnKeyDown(KeyEventArgs e){
    if(e.KeyCode==Keys.Escape){e.Handled=true;Close();return;}
    base.OnKeyDown(e);
   }
   static void TextAt(Graphics g,string text,float x,float y,int size,Color color,bool italic=false){
    using(var f=new Font(italic?"Arial":"Segoe UI",size,FontStyle.Bold|(italic?FontStyle.Italic:FontStyle.Regular),GraphicsUnit.Pixel))
    using(var b=new SolidBrush(color))
    using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
     g.DrawString(text,f,b,x,y,format);
   }
   static void Stroke(Graphics g,Color color,float w,float x,float y,float x2,float y2){
    using(var pen=new Pen(color,w))g.DrawLine(pen,x,y,x2,y2);
   }
   static PointF At(float deg,float r){
    double a=deg*Math.PI/180;return new PointF(r*(float)Math.Cos(a),r*(float)Math.Sin(a));
   }
   static void Arc(Graphics g,Color color,float width,int radius,float sweep){
    if(sweep<0.1f)return;
    using(var p=new Pen(color,width))g.DrawArc(p,-radius,-radius,radius*2,radius*2,135,sweep);
   }
   double Fraction(bool up){
    double speed=up?host.dialUp:host.dialDown;
    if(host.dialPhase==0){
     double t=(host.dialTime-(up?130:0))/1250.0;
     if(t<=0||t>=1)return 0;
     return Math.Pow(Math.Sin(Math.PI*t),2);
    }
    return Math.Min(1,speed/Range(speed));
   }
   static int Range(double speed){
    int max=100;while(max<100000&&speed>max)max*=2;
    return max;
   }
   void Gauge(Graphics g,bool up){
    var state=g.Save();g.TranslateTransform(up?1078:362,413);
    Color hue=up?fire:ice;
    double speed=up?host.dialUp:host.dialDown;
    double reading=up?host.upTarget:host.downTarget;
    float sweep=(float)(270*Fraction(up));
    Dot(g,Color.FromArgb(220,4,9,17),0,0,296);
    Arc(g,C("253140"),2,291,270);
    Arc(g,Color.FromArgb(34,hue),15,273,270);
    Arc(g,Color.FromArgb(30,hue),32,269,sweep);
    Arc(g,Color.FromArgb(70,hue),19,269,sweep);
    Arc(g,hue,10,269,sweep);
    Arc(g,Color.FromArgb(205,ink),2,273,sweep);
    for(int i=0;i<=100;i++){
     float deg=135+i*2.7f;
     bool major=i%10==0;
     var a=At(deg,259);var b=At(deg,major?230:i%5==0?237:247);
     var color=i>=90?C("FF5245"):i*2.7<=sweep?hue:major?ink:muted;
     Stroke(g,color,major?4:2,a.X,a.Y,b.X,b.Y);
     if(major){
      var pos=At(deg,203);
      TextAt(g,(Range(speed)*i/100).ToString(),pos.X,pos.Y,24,color,true);
     }
    }
    Arc(g,C("223143"),2,173,270);
    var pointer=g.Save();g.RotateTransform(135+sweep);
    using(var b=new SolidBrush(Color.FromArgb(58,hue)))g.FillPolygon(b,new[]{new PointF(-25,-15),new PointF(252,0),new PointF(-25,15)});
    using(var b=new SolidBrush(hue))g.FillPolygon(b,new[]{new PointF(-30,-7),new PointF(251,0),new PointF(-30,7)});
    Stroke(g,ink,2,0,0,246,0);g.Restore(pointer);
    Dot(g,C("354356"),0,0,29);Dot(g,C("101923"),0,0,26);Dot(g,hue,0,0,12);Dot(g,ink,0,0,5);
    string label=up?"UPLOAD":"DOWNLOAD";
    if(reading>=0&&host.dialPhase==(up?2:1))label+="  /  PREVIEW";
    else if(!up&&host.estimatedDown)label+="  /  EST.";
    else if(!up&&host.dialPhase==2&&reading<0)label+="  /  FAILED";
    TextAt(g,label,0,72,18,hue);
    TextAt(g,reading>=0?reading.ToString("0.00"):"—",0,141,reading>=100?64:78,ink,true);
    TextAt(g,"Mbps",0,202,21,muted);
    g.Restore(state);
   }
   void Track(Graphics g,double power){
    int ms=host.dialTime;
    road+=(ms-previous)*(.00036+.0015*power);previous=ms;
    using(var brush=new LinearGradientBrush(new Rectangle(0,404,1440,480),C("16273A"),BackColor,90f))
     g.FillPolygon(brush,new[]{new Point(720,410),new Point(1240,880),new Point(200,880)});
    for(int side=-1;side<=1;side+=2){
     var c=side<0?ice:fire;
     Stroke(g,Color.FromArgb(110,c),3,720,410,720+side*520,880);
     for(int i=0;i<18;i++){
      double u=((road+i)/18)%1;
      float z=(float)(u*u*u);
      float d=470*z;
      Stroke(g,Color.FromArgb((int)(205*z),ink),1+z*7,720+side*d*.37f,410+d,720+side*d*.42f,410+d*1.14f);
      float offset=(i*83%317)-148;
      Stroke(g,Color.FromArgb((int)(195*z),c),1+3*z,720+side*z*930,410+offset*z,720+side*z*1100,410+offset*z*1.18f);
     }
    }
   }
   protected override void OnPaint(PaintEventArgs e){
    try{PaintDashboard(e.Graphics);}
    catch(OutOfMemoryException){Hide();}
    catch(System.Runtime.InteropServices.ExternalException){Hide();}
   }
   void PaintDashboard(Graphics g){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    scale=Math.Min(ClientSize.Width/1440f,ClientSize.Height/850f);
    if(scale<=0)return;
    left=(ClientSize.Width-scale*1440)/2;top=(ClientSize.Height-scale*850)/2;
    g.TranslateTransform(left,top);g.ScaleTransform(scale,scale);
    int phase=host.dialPhase;
    double power=Fraction(phase==2);
    Track(g,power);
    Gauge(g,false);Gauge(g,true);
    for(int i=0;i<3;i++)Stroke(g,i==0?ice:i==1?ink:fire,8,48+i*14,65,60+i*14,39);
    TextAt(g,"WI-FI RADAR",184,53,23,ink,true);
    for(int i=0;i<30;i++){
     Color hue=i<16?ice:i<24?fire:C("FF4D43");
     bool lit=i<30*power;
     Stroke(g,lit?hue:C("253142"),11,470+17*i,65,480+17*i,41);
    }
    TextAt(g,"STAGE",720,253,16,muted);
    TextAt(g,"0"+(phase+1),720,320,73,ink,true);
    string status=phase==0?(host.dialTime<1400?"IGNITION":"PING"):phase==1?"DOWNLOAD":"UPLOAD";
    TextAt(g,status,720,391,19,phase==2?fire:ice,true);
    Fill(g,Color.FromArgb(238,6,11,19),0,718,1440,170);
    Stroke(g,C("293848"),1,54,718,1386,718);
    TextAt(g,host.DialCaption,720,761,26,ink);
    TextAt(g,"01   PING",510,811,18,phase==0?ink:muted);
    TextAt(g,"02   DOWNLOAD",720,811,18,phase==1?ice:muted);
    TextAt(g,"03   UPLOAD",930,811,18,phase==2?fire:muted);
   }
  }
 }
}
