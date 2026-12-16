using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Radar {
 static bool light;
 static Color Highlight{get{return light?C("DBE6FF"):C("2D3952");}}
 static Color Warning{get{return light?C("A84D09"):C("FFC078");}}
 static Color[] Palette(){return new[]{bg,panel,mint,soft,white,blue,line};}
 void Theme(bool dark){
  if(light==!dark)return;
  var old=Palette();
  light=!dark;
  bg=C(dark?"121622":"EEF1F8");panel=C(dark?"1D2333":"FFFFFF");
  mint=C(dark?"80E3C9":"007769");soft=C(dark?"B1BBD3":"55617A");
  white=C(dark?"F5F7FF":"182039");blue=C(dark?"A7BEFF":"3055D5");
  line=C(dark?"30394F":"E2E8F4");
  var replacement=new Dictionary<Color,Color>();
  var now=Palette();
  for(int i=0;i<now.Length;i++)replacement[old[i]]=now[i];
  Remap(this,replacement);Remap(finder,replacement);
  foreach(var b in new[]{save,check,homeTab,toggle,spotTab,finderButton}){
   b.FlatAppearance.MouseOverBackColor=Color.Empty;
   b.FlatAppearance.MouseDownBackColor=Color.Empty;
  }
  SyncControls();
 }
 static void Remap(Control root,Dictionary<Color,Color> palette){
  Color next;
  if(palette.TryGetValue(root.BackColor,out next))root.BackColor=next;
  if(palette.TryGetValue(root.ForeColor,out next))root.ForeColor=next;
  foreach(Control c in root.Controls)Remap(c,palette);
  root.Invalidate();
 }
}
