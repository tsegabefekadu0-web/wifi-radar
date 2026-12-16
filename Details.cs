using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Radar
{
    static PointF DialPoint(int cx, int cy, double radius, double degrees)
    {
        double angle = degrees * Math.PI / 180;
        return new PointF(cx + (float)(radius * Math.Cos(angle)), cy + (float)(radius * Math.Sin(angle)));
    }

    void DrawHome(Graphics g, bool ok)
    {
        Card(g,22,68,430,527);
        int level = ok ? current.level : 0;
        Color accent = !ok ? soft : level >= 70 ? mint : level >= 45 ? blue : Warning;
        Dot(g,ok ? mint : soft,357,106,4);
        Txt(g,ok ? "LIVE" : "OFFLINE",370,94,76,12,soft,true);
        Center(g,"Wi-Fi signal",88,18,white,true);
        const int cx=237, cy=267;
        using(var pen=new Pen(line,11))
        {
            pen.StartCap=pen.EndCap=LineCap.Round;
            g.DrawArc(pen,115,145,244,244,145,250);
            if(level>0){
                pen.Color=accent;
                g.DrawArc(pen,115,145,244,244,145,2.5f*level);
                var mark=DialPoint(cx,cy,122,145+2.5*level);
                Dot(g,Color.FromArgb(42,accent),(int)mark.X,(int)mark.Y,15);
                Dot(g,accent,(int)mark.X,(int)mark.Y,8);
                Dot(g,bg,(int)mark.X,(int)mark.Y,4);
            }
            pen.Width=2;
            for(int i=0;i<=50;i++){
                pen.Color=ok&&i*2<=level ? Color.FromArgb(152,accent) : line;
                g.DrawLine(pen,DialPoint(cx,cy,i%5==0?97:102,145+i*5),DialPoint(cx,cy,106,145+i*5));
            }
        }
        Center(g,ok?level+"%":"--",207,66,white,true);
        Center(g,!ok?"Offline":level>=80?"Very strong":level>=70?"Strong":level>=45?"Fair":"Weak",290,19,accent,true);
        string trend=ok?"Move slowly to compare spots":"Connect to a network to begin";
        int n=history.Count;
        if(ok&&n>=10){
            double change=history.Skip(n-5).Average()-history.Skip(n-10).Take(5).Average();
            trend=change>=4?"Getting stronger":change<=-4?"Getting weaker":"Signal is steady";
        }
        Center(g,trend,359,16,white,true);
        Fill(g,line,46,409,382,1);
        Txt(g,"Recent signal",46,420,192,15,white,true);
        if(ok&&n>0){
            Txt(g,"Range   "+history.Min()+"% - "+history.Max()+"%",281,421,155,13,soft);
            var pts=new PointF[n];
            for(int i=0;i<n;i++)pts[i]=new PointF(421-(n-i-1)*8.6f,533-history[i]*0.76f);
            if(n>1){
                using(var area=new GraphicsPath())
                using(var fill=new LinearGradientBrush(new Point(0,454),new Point(0,534),Color.FromArgb(89,accent),Color.FromArgb(0,accent)))
                using(var stroke=new Pen(accent,2.5f)){
                    area.AddLines(pts);
                    area.AddLine(pts[n-1].X,534,pts[0].X,534);
                    area.CloseFigure();
                    g.FillPath(fill,area);
                    stroke.LineJoin=LineJoin.Round;
                    g.DrawLines(stroke,pts);
                }
            }
            Dot(g,Color.FromArgb(44,accent),421,(int)pts[n-1].Y,9);
            Dot(g,accent,421,(int)pts[n-1].Y,4);
        }
        Fill(g,line,46,536,382,1);
        Center(g,ok?ApTag(current.id)+"   /   Channel "+current.ch+(lastRoam==DateTime.MinValue?"":"   /   Moved "+lastRoam.ToString("HH:mm:ss")):"Waiting for Wi-Fi",547,14,soft,false);
        DrawQuality(g);
    }

    static void QualityTile(Graphics g,int x,int y,string label,string value,Color color)
    {
        Txt(g,label,x,y,145,14,soft);
        Txt(g,value,x,y+19,145,20,color,true);
    }

    void DrawQuality(Graphics g)
    {
        Card(g,466,68,502,318);
        Card(g,466,400,502,195);
        var rows=results.Where(r=>r.Network==current.name).Take(3).ToList();
        var last=results.FirstOrDefault(r=>r.Network==current.name&&r.AccessPoint==current.id&&current.id!="");
        var q=last==null?null:last.Data;
        Txt(g,"Internet",490,89,122,22,white,true);
        string caption=measuring?"Checking speed and latency. Stay on this Wi-Fi.":current.level<0?"No Wi-Fi connection":last==null?"Test your connection using about 530 KB of data.":"Last test   /   "+last.When.ToString("MMM d, HH:mm")+"    /    "+Finder.Stability(q);
        Txt(g,caption,490,135,454,14,soft);
        Fill(g,line,490,170,454,1);
        QualityTile(g,490,179,q!=null&&q.PartialDownload?"Download (partial)":"Download",q==null?"--":Value(q.Download," Mbps"),mint);
        QualityTile(g,650,179,"Upload",q==null?"--":Value(q.Upload," Mbps"),blue);
        QualityTile(g,810,179,"Latency",q==null?"--":Value(q.Latency," ms"),white);
        QualityTile(g,490,246,"Jitter",q==null?"--":Value(q.Jitter," ms"),white);
        QualityTile(g,650,246,"During download",q==null?"--":Value(q.LoadedLatency," ms"),white);
        QualityTile(g,810,246,"Ping loss",q==null?"--":Value(q.Loss,"%"),q!=null&&q.Loss>0?Warning:white);
        Fill(g,line,490,311,454,1);
        string tip=testMessage!=""?testMessage:current.level<0?"Use Smart Connect to choose a network.":target!=""?notice:measuring?"Testing with Cloudflare. Missing readings show as --.":q!=null?q.Advice:"Try Find Spot to compare places around your room.";
        if(current.level>=0&&!measuring&&target==""&&testMessage==""&&!string.IsNullOrEmpty(finder.RoamHint))tip=finder.RoamHint;
        Dot(g,mint,495,339,4);
        using(var f=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel))
            Pixels.Text(g,tip??"",f,new Rectangle(510,330,435,52),white,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
        Txt(g,"Recent tests",490,414,200,19,white,true);
        Txt(g,"On this Wi-Fi",667,418,141,14,soft);
        if(rows.Count==0){
            Txt(g,"No tests on this network yet",490,478,445,17,white,true);
            Txt(g,"Select Test internet to record your first result.",490,513,450,15,soft);
        }
        int y=463;
        foreach(var row in rows){
            Fill(g,line,490,y-4,454,1);
            Txt(g,row.When.ToString("HH:mm")+"   "+ApTag(row.AccessPoint),490,y+2,142,14,soft);
            Txt(g,(row.Data.PartialDownload?"~":"")+Value(row.Data.Download," Mbps"),644,y,148,16,white,true);
            Txt(g,Value(row.Data.Latency," ms")+" ping",819,y+1,127,15,blue);
            y+=41;
        }
    }

    void DrawRadar(Graphics g,bool ok,List<Signal> aps)
    {
        Card(g,22,68,430,400);
        Card(g,466,68,502,400);
        Card(g,22,482,946,113);
        Txt(g,"Signal radar",45,82,191,20,white,true);
        Txt(g,"Stronger near center",281,87,154,13,soft);
        const int cx=237,cy=267;
        Dot(g,bg,cx,cy,141);
        using(var pen=new Pen(line)){
            for(int radius=35;radius<=140;radius+=35)
                g.DrawEllipse(pen,cx-radius,cy-radius,2*radius,2*radius);
            for(int angle=0;angle<360;angle+=5){
                pen.Color=angle%30==0 ? soft : line;
                g.DrawLine(pen,DialPoint(cx,cy,angle%30==0?132:137,angle),DialPoint(cx,cy,140,angle));
            }
            pen.Color=line;
            g.DrawLine(pen,cx-128,cy,cx+128,cy);
            g.DrawLine(pen,cx,cy-128,cx,cy+128);
        }
        Dot(g,white,cx,cy,3);
        using(var font=new Font("Segoe UI",12,FontStyle.Bold,GraphicsUnit.Pixel))
        for(int i=aps.Count-1;i>=0;i--){
            var ap=aps[i];
            var point=DialPoint(cx,cy,22+1.05*(100-ap.level),i*137.5-65);
            int x=(int)point.X,y=(int)point.Y;
            bool visible=i>=offset&&i<offset+6;
            Color color=ap==current?mint:blue;
            Dot(g,Color.FromArgb(visible?52:24,color),x,y,visible?16:8);
            Dot(g,visible?color:soft,x,y,visible?11:4);
            if(visible)Pixels.Text(g,(i+1).ToString(),font,new Rectangle(x-12,y-10,24,20),bg,
                TextFormatFlags.NoPadding|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        }
        Center(g,"Dots show signal strength, not direction.",420,14,soft,false);
        Txt(g,"Nearby signals",490,82,260,20,white,true);
        Txt(g,scanNote,786,87,165,13,soft);
        if(aps.Count==0){
            Txt(g,"Waiting for a scan",490,200,440,18,white,true);
            Txt(g,"Check Wi-Fi and Windows location access.",490,235,447,15,soft);
        }
        int y0=128;
        foreach(var a in aps.Skip(offset).Take(6)){
            Color color=a==current?mint:blue;
            Fill(g,line,490,y0-5,454,1);
            Txt(g,(aps.IndexOf(a)+1).ToString("00"),490,y0+7,30,14,color,true);
            Txt(g,(a==current?"You  /  ":"")+a.name,530,y0-2,242,15,white,true);
            Txt(g,a.band+"   /   Ch "+a.ch+"   /   "+ApTag(a.id),530,y0+18,251,12,soft);
            Fill(g,line,780,y0+16,92,6);
            Fill(g,color,780,y0+16,92*a.level/100,6);
            Txt(g,a.level+"%",892,y0+3,63,17,color,true);
            y0+=50;
        }
        Txt(g,aps.Count==0?"":(offset+1)+"-"+Math.Min(offset+6,aps.Count)+" of "+aps.Count+" access points",490,432,212,13,soft);
        Txt(g,"Other signals refresh every 15 s",741,432,213,13,soft);
        Dot(g,ok?mint:soft,52,515,5);
        Txt(g,ok?"Your signal   "+current.level+"%     /     Channel "+current.ch:"No connection",70,499,869,19,white,true);
        Txt(g,target!=""?notice:ok?"Your network is marked in green. A stronger signal moves closer to the center.":"Use Smart Connect to choose an available network.",46,544,660,15,soft);
    }
}
