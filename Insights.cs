using System;
using System.Linq;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Radar {
 readonly Button historyButton=new Button(),doctorButton=new Button();
 readonly ComboBox metric=new ComboBox();
 bool dialogOpen,logReadOnly;
 DateTime lastRoam;
 Quality spotQuality;
 static string ApTag(string id){
  return string.IsNullOrEmpty(id)?"AP unknown":"AP "+id.Substring(Math.Max(0,id.Length-5));
 }
 void BlockingDialog(Action open){
  if(dialogOpen||measuring||target!=""||finder.Connecting)return;
  dialogOpen=true;
  try{open();}finally{dialogOpen=false;SyncControls();}
 }
 void RecordResult(string network,string ap,string spot,Quality q){
  finder.RecordQuality(network,q);
  results.Insert(0,new Result{Network=network,AccessPoint=ap,Spot=spot,When=DateTime.Now,Data=q});
  if(results.Count>100)results.RemoveAt(100);
  if(testing)return;
  try{
   if(logReadOnly){testMessage="History unavailable. Test shown for this session.";return;}
   WriteRows(logFile,results.Select(r=>r.Row()));
  }catch{testMessage="Result shown but could not be saved.";}
 }
 double RawScore(Signal s){
  var q=s.Test;
  if(metric.SelectedIndex==0)return s.level;
  if(q==null)return -1;
  switch(metric.SelectedIndex){
   case 1:return q.Download;
   case 2:return q.Upload;
   case 3:return q.Latency;
   default:return q.Loss;
  }
 }
 double Preference(Signal s){return metric.SelectedIndex>=3?-RawScore(s):RawScore(s);}
 string ScoreText(Signal s){
  string mark=metric.SelectedIndex==1&&s.Test.PartialDownload?"~":"";
  return mark+Value(RawScore(s),new[]{"%"," Mbps"," Mbps"," ms","% loss"}[metric.SelectedIndex]);
 }
 async void BeginSpotQuality(){
  int version=connectionVersion;
  measuring=true;started=Environment.TickCount;
  try{
   var q=await Task.Run(()=>Quality.Measure());
   if(IsDisposed||target==""||connectionVersion!=version)return;
   spotQuality=q;
  }catch{target="";notice="Internet test failed. Try again.";}
  finally{
   measuring=false;
   if(!IsDisposed){if(notice.StartsWith("Canceled."))notice="Test canceled. No spot saved.";CompleteSpot();SyncControls();}
  }
 }
 void CompleteSpot(){
  if(target==""||samples.Count<10||measuring)return;
  int avg=(int)Math.Round(samples.Average(),MidpointRounding.AwayFromZero);
  var spot=new Signal{name=spotName,band=target,level=avg,X=mapX,Y=mapY,id=current.id,
   Test=spotQuality,ch=DateTime.Now.ToString("MMM d  HH:mm")};
  if(spotQuality!=null)RecordResult(target,current.id,spotName,spotQuality);
  spots.Add(spot);
  notice=RawScore(spot)<0?"Metric unavailable. Signal saved. Try another test.":"Saved "+spotName+"   /   "+ScoreText(spot);
  target="";spotOffset=0;box.Clear();mapX=mapY=-1;Persist();
 }
}

