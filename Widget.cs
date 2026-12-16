using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using System.Threading;


partial class Radar {
 readonly Traffic traffic=new Traffic();
 Widget widget;
 static GraphicsPath RoundRect(Rectangle r,int radius){
  var p=new GraphicsPath();int d=radius*2;
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
  p.CloseFigure();return p;
 }
 static void Soften(Control b,int rad){
  if(b.Width<=2*rad||b.Height<=2*rad)return;
  var old=b.Region;
  using(var p=RoundRect(b.ClientRectangle,rad))b.Region=new Region(p);
  if(old!=null)old.Dispose();
 }
 static void LaunchWidget(){
  bool first;
  using(var restore=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\WiFiRadar.ShowWidget.4",out first)){
   if(!first){restore.Set();return;}
   using(var app=new Radar(false))
   using(var w=new Widget(app,restore))Application.Run(w);
  }
 }
 sealed partial class Widget : Form {
  readonly Radar app;
  readonly EventWaitHandle restore;
  readonly string settings=Path.Combine(folder,"widget.settings");
  readonly ContextMenuStrip menu=new ContextMenuStrip();
  readonly ToolTip tips=new ToolTip{ShowAlways=true};
  readonly Tile pin=new Tile(),size=new Tile(),more=new Tile(),test=new Tile(),details=new Tile();
  readonly ToolStripMenuItem onTop=new ToolStripMenuItem(),small=new ToolStripMenuItem();
  Point anchor;
  bool dragging,compact,exiting;
  const int WidthPx=370,HeightPx=312;
  internal Widget(Radar owner,EventWaitHandle handle){
   app=owner;restore=handle;app.widget=this;
   AutoScaleMode=AutoScaleMode.None;Text="Wi-Fi Radar widget";ShowInTaskbar=false;
   FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;KeyPreview=true;
   BackColor=Paper;DoubleBuffered=true;Icon=app.Icon;
   AccessibleName="Wi-Fi Radar desktop widget";
   var work=Screen.PrimaryScreen.WorkingArea;
   Location=new Point(work.Right-Pixels.Px(WidthPx+26),work.Top+Pixels.Px(28));
   if(!app.testing)LoadSettings();
   BuildPanel();
   pin.Click+=delegate{SetPin(!TopMost);};
   size.Click+=delegate{LayoutWidget(!compact);Save();};
   more.Click+=delegate{menu.Show(more,new Point(0,more.Height));};
   details.Click+=delegate{if(!Busy)app.Guide();};
   test.Click+=async delegate{
    if(Busy)return;
    if(app.current.level<0){Connect();return;}
    SelectPanel(1);
    await app.RunQuality();
    if(!IsDisposed)RefreshWidget();
   };
   onTop.Click+=delegate{SetPin(!TopMost);};
   small.Click+=delegate{LayoutWidget(!compact);Save();};
   tips.SetToolTip(test,"Measure download, upload and delay using about 530 KB.");
   tips.SetToolTip(details,"Follow live signal changes as you move. No pins needed.");
   menu.Renderer=new MenuTheme();
   menu.Font=new Font("Segoe UI",10);
   menu.BackColor=panel;menu.ForeColor=white;
   menu.Items.Add("Show widget",null,delegate{Reveal();});
   menu.Items.Add(onTop);menu.Items.Add(small);
   menu.Items.Add(theme);
   theme.Click+=delegate{SwitchTheme();};
   menu.Items.Add("Reset position",null,delegate{
    var a=Screen.PrimaryScreen.WorkingArea;Location=new Point(a.Right-Width-Pixels.Px(26),a.Top+Pixels.Px(28));Clamp();Save();Reveal();
   });
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("All tools",null,delegate{LayoutWidget(false);SelectPanel(2);Reveal();Save();});
   menu.Items.Add("Room map",null,delegate{Open(View.Spots);});
   menu.Items.Add("Open dashboard",null,delegate{Open(View.Home);});
   menu.Items.Add(new ToolStripSeparator());
   menu.Items.Add("Hide widget",null,delegate{Hide();});
   menu.Items.Add("Exit Wi-Fi Radar",null,delegate{Close();});
   foreach(ToolStripItem item in menu.Items)if(!(item is ToolStripSeparator))item.Padding=new Padding(Pixels.Px(3),Pixels.Px(5),Pixels.Px(8),Pixels.Px(5));
   ContextMenuStrip=menu;
   LayoutWidget(compact);SetPin(TopMost,false);
   app.FormClosing+=delegate(object s,FormClosingEventArgs e){
    if(!exiting&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;app.Hide();Reveal();}
   };
   app.Resize+=delegate{if(app.WindowState==FormWindowState.Minimized){app.Hide();Reveal();}};
   Shown+=delegate{
    if(!app.testing){
     app.tray.ContextMenuStrip=menu;app.tray.Visible=true;
     app.tray.MouseClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)Reveal();};
     app.RefreshData();app.timer.Start();
    }
    RefreshWidget();
   };
   FormClosed+=delegate{
    exiting=true;Save();app.timer.Stop();app.tray.Visible=false;app.tray.Dispose();app.timer.Dispose();
    app.widget=null;app.finder.Dispose();app.Dispose();menu.Dispose();tips.Dispose();
   };
  }
  sealed class MenuTheme:ToolStripProfessionalRenderer {
   protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(panel);}
   protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){using(var p=new Pen(line))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);}
   protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
   protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
    if(e.Item.Selected)Fill(e.Graphics,line,2,0,e.Item.Width-4,e.Item.Height);
   }
   protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Selected?mint:white;base.OnRenderItemText(e);}
   protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){Dot(e.Graphics,mint,Pixels.Px(14),e.Item.Height/2,Pixels.Px(4));}
   protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){Fill(e.Graphics,line,10,2,e.Item.Width-20,1);}
  }
  void LoadSettings(){
   try{
    var a=File.ReadAllLines(settings);int x,y;
    if(a.Length>=4&&int.TryParse(a[0],out x)&&int.TryParse(a[1],out y)){
     Location=new Point(Pixels.Px(x),Pixels.Px(y));compact=a[2]=="1";TopMost=a[3]=="1";dark=a.Length>4&&a[4]=="1";
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void Save(){
   if(app.testing)return;
   try{WriteRows(settings,new[]{Pixels.Unit(Left).ToString(),Pixels.Unit(Top).ToString(),compact?"1":"0",TopMost?"1":"0",dark?"1":"0"});}
   catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void Clamp(){
   Rectangle a=Screen.FromRectangle(Bounds).WorkingArea;
   int x=Math.Max(a.Left,Math.Min(Left,a.Right-Width)),y=Math.Max(a.Top,Math.Min(Top,a.Bottom-Height));
   if(x!=Left||y!=Top)Location=new Point(x,y);
  }
  void SetPin(bool value,bool write=true){
   TopMost=value;onTop.Text="Always on top";onTop.Checked=value;
   tips.SetToolTip(pin,pin.AccessibleName=value?"Unpin widget":"Keep widget on top");
   pin.Invalidate();if(write)Save();
  }
  internal void LayoutWidget(bool mini){
   compact=mini;ClientSize=new Size(Pixels.Px(WidthPx),Pixels.Px(mini?62:HeightPx));
   Soften(this,Pixels.Px(compact?21:23));small.Text=mini?"Expand widget":"Compact view";
   SelectPanel(page);
   tips.SetToolTip(size,size.AccessibleName=mini?"Expand widget":"Collapse widget");
   size.Invalidate();Clamp();Invalidate();
  }
  void Reveal(){
   if(!Visible)Show();Invalidate();Clamp();BringToFront();Activate();
  }
  internal void Open(View v){
   if(!app.Enabled||app.dialogOpen)return;
   if(app.WindowState==FormWindowState.Minimized)app.WindowState=FormWindowState.Normal;
   if(v==View.Radar&&!app.nearby)app.tick=0;
   app.view=v;app.SyncControls();
   if(!app.Visible){
    var area=Screen.FromControl(this).WorkingArea;
    app.StartPosition=FormStartPosition.Manual;
    int left=Left>area.Left+app.Width+16?Left-app.Width-16:Right+16+app.Width<=area.Right?Right+16:area.Left+(area.Width-app.Width)/2;
    app.Location=new Point(Math.Max(area.Left,left),Math.Max(area.Top,Math.Min(Top,area.Bottom-app.Height)));
    app.Show();
   }
   app.WindowState=FormWindowState.Normal;app.BringToFront();app.Activate();
  }
  void Connect(){
   if(Busy)return;
   app.BlockingDialog(delegate{app.finder.ShowDialog(this);});
  }
  protected override void OnMouseDown(MouseEventArgs e){
   base.OnMouseDown(e);
   if(e.Button==MouseButtons.Left){anchor=e.Location;dragging=true;Capture=true;}
  }
  protected override void OnMouseMove(MouseEventArgs e){
   base.OnMouseMove(e);
   if(dragging&&Capture)Location=new Point(Left+e.X-anchor.X,Top+e.Y-anchor.Y);
  }
  protected override void OnMouseUp(MouseEventArgs e){
   base.OnMouseUp(e);
   if(dragging){dragging=false;Capture=false;Clamp();Save();}
  }
  protected override void OnDoubleClick(EventArgs e){base.OnDoubleClick(e);LayoutWidget(!compact);Save();}
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(key==Keys.Escape){if(page!=0&&!compact)SelectPanel(0);else Hide();return true;}
   if(key==(Keys.Control|Keys.Tab)){LayoutWidget(false);SelectPanel((page+1)%3);return true;}
   if((key&Keys.Modifiers)==Keys.Alt){
    var k=key&Keys.KeyCode;
    if(k==Keys.Down||k==Keys.Up||k==Keys.Left||k==Keys.Right){
     Location=new Point(Left+(k==Keys.Left?-12:k==Keys.Right?12:0),Top+(k==Keys.Up?-12:k==Keys.Down?12:0));
     Clamp();Save();return true;
    }
   }
   if(key==(Keys.Control|Keys.M)){LayoutWidget(!compact);Save();return true;}
   return base.ProcessCmdKey(ref msg,key);
  }
  internal void RefreshWidget(){
   if(IsDisposed)return;
   if(restore!=null&&restore.WaitOne(0))Reveal();
   if(!Visible)return;
   RefreshActions();
   AccessibleDescription=app.current.level<0?"Wi-Fi disconnected":app.current.name+" "+app.current.level+" percent. Receiving "+Rate(app.traffic.Down)+", sending "+Rate(app.traffic.Up);
   Invalidate();
  }
  internal static string Rate(double n){
   if(n<0)return "--";
   if(n<1000)return n.ToString("0")+" B/s";
   if(n<1000000)return (n/1000).ToString(n<10000?"0.0":"0")+" KB/s";
   return (n/1000000).ToString("0.00")+" MB/s";
  }
 }
}
