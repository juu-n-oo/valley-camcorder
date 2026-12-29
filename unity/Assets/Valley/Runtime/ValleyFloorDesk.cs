using System;
using UnityEngine;
using Unity.Profiling;
using UnityEngine.Profiling;
using Address=ValleyCamcorder.ValleyTower.Address;

namespace ValleyCamcorder
{
 public sealed partial class ValleyStrategicView
 {
  bool bookTower,bookPath;
  int bookWing,bookLanding=1;
  string bookCheck="CHOOSE BLOCK / FLOOR";
  ProfilerRecorder bookDraw,bookTri;
  Renderer[] bookParts;
  int bookShown;
  float bookRefresh;
  int bookAudit,bookAuditGaps,bookAuditTotal;
  Address FocusWing=>ValleyTower.All[Mathf.Clamp(bookWing,0,ValleyTower.All.Length-1)];

  void SetFloorDesk(bool open){
   if(open==bookTower)return;
   bookTower=open;
   if(open){
    bookDraw=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count",3);
    bookTri=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count",3);
    bookParts=ValleyQuarter.Site.GetComponentsInChildren<Renderer>(true);bookRefresh=0;
    bookAudit=0;
    ChooseWing(0);
   }else{
    if(bookDraw.Valid)bookDraw.Dispose();
    if(bookTri.Valid)bookTri.Dispose();
    bookParts=null;
    bookPath=false;
   }
  }
  void ChooseWing(int change,int find=0){
   var addresses=ValleyTower.All;
   if(addresses.Length==0)return;
   bookWing=(bookWing+addresses.Length+change)%addresses.Length;
   if(find>0)for(int i=0;i<addresses.Length;i++)if(addresses[i].number==find)bookWing=i;
   var a=FocusWing;
   bookLanding=Mathf.Clamp(bookLanding,a.first,a.top);
   bookCheck="CHOOSE BLOCK / FLOOR";
  }
  bool SampleHall(Address a,int f,out Vector3 foot){
   var pivot=a.Node(a.hall,f);
   foot=pivot;
   if(!Physics.Raycast(pivot+Vector3.up*.47f,Vector3.down,out var h,.85f,player.interactionMask,QueryTriggerInteraction.Ignore)||
      h.normal.y<.86f||Mathf.Abs(h.point.y-pivot.y)>.21f||!a.Room(h.point,out var floor,out _)||floor!=f)return false;
   foot=h.point;
   return !Physics.CheckCapsule(foot+Vector3.up*.338f,foot+Vector3.up*1.461f,.261f,
    player.interactionMask,QueryTriggerInteraction.Ignore);
  }
  bool VisitFloor(bool walk){
   var a=FocusWing;
   if(!SampleHall(a,bookLanding,out var foot)){bookNote="LANDING OBSTRUCTED";return false;}
   float yaw=a.yaw+(a.first==-1?180:a.layout=="shop"?90:152);
   if(walk){
    if(player.Car||player.Bicycle||player.Health<=0||!BookView(0)){bookNote="ON FOOT ONLY";return false;}
    player.Warp(foot,yaw,3);
    bookNote="PLAYER AT LANDING";
    return true;
   }
   if(!BookView(2))return false;
   deskPitch=4;deskYaw=yaw;
   strategic.transform.SetPositionAndRotation(foot+Vector3.up*1.364f,Quaternion.Euler(deskPitch,deskYaw,0));
   bookNote="FREE CAM   FLOOR";
   return true;
  }
  void TickFloorDesk(){
   if(!bookTower)return;
   if(Time.unscaledTime>=bookRefresh){
    bookShown=0;
    foreach(var r in bookParts)if(r&&r.isVisible)bookShown++;
    bookRefresh=Time.unscaledTime+1;
   }
   if(bookAudit<=0)return;
   var blocks=ValleyTower.All;
   if(bookAudit>blocks.Length){bookAudit=0;return;}
   var a=blocks[bookAudit-1];
   for(int f=a.first;f<=a.top;f++){
    bookAuditTotal++;
    if(!SampleHall(a,f,out _))bookAuditGaps++;
   }
   if(++bookAudit>blocks.Length)bookAudit=0;
   bookCheck=$"{bookAuditTotal} HALLS    {bookAuditGaps} BUSY";
  }
  void FloorPath(Camera cam,Address a){
   var yellow=ValleyOsd.Yellow;
   var cyan=ValleyOsd.Cyan;
   var offset=Vector3.up*.148f;
   void Path(Vector3 x,Vector3 y,Color c){
    BookSegment(cam,x+offset,y+offset,c,2.3f);
    BookDot(cam,y+offset,c,6);
   }
   for(int f=0;f<a.legs.Length;f++){
    var leg=a.legs[f];
    if(f+a.first!=bookLanding&&f+a.first+1!=bookLanding)continue;
    for(int i=1;i<leg.Length;i++)Path(leg[i-1],leg[i],f+a.first==bookLanding?cyan:yellow);
   }
   var lift=ValleyLift.Find(a.number);
   var here=a.Node(a.hall,bookLanding);
   if(lift){
    Path(here,lift.Lobby(bookLanding),Color.white);
    Path(lift.Lobby(bookLanding),lift.Landing(bookLanding),Color.white);
   }
   Path(here,a.Node(a.post,bookLanding),Color.green);
  }
  void PaintFloorDesk(){
   var a=FocusWing;
   var lift=ValleyLift.Find(a.number);
   if(bookPath&&Event.current.type==EventType.Repaint)FloorPath(BookLens,a);
   Block(new Rect(10,68,275,644),shadowBlue);
   void Line(int y,string text,int size=15,int tint=0)=>TapeLine(new Rect(14,y,267,23),text,size,tint==1?ValleyOsd.Yellow:tint==2?ValleyOsd.Cyan:Color.white);
   bool Tap(int x,int y,string label,bool on=false)=>MatchKey(new Rect(17+x*133,y,127,30),label,on,14);
   Line(75,"BLOCK   /   STOREYS",18);
   Line(100,bookNote,14,2);
   if(Tap(0,130,"PREV BLOCK"))ChooseWing(-1);
   if(Tap(1,130,"NEXT BLOCK"))ChooseWing(1);
   a=FocusWing;
   Line(165,$"{a.number}   {a.layout.ToUpperInvariant()}    {(bookLanding<0?"B1":bookLanding+"/"+a.top+"F")}",17,1);
   if(Tap(0,194,"DOWN"))bookLanding=bookLanding==a.first?a.top:bookLanding-1;
   if(Tap(1,194,"UP"))bookLanding=bookLanding==a.top?a.first:bookLanding+1;
   if(Tap(0,229,"B1")){ChooseWing(0,900);VisitFloor(false);}
   if(Tap(1,229,"TOP")){bookLanding=a.top;VisitFloor(false);}
   if(Tap(0,265,"VIEW FLOOR"))VisitFloor(false);
   if(Tap(1,265,"MOVE PLAYER"))VisitFloor(true);
   if(Tap(0,301,"PATH",bookPath))bookPath=!bookPath;
   if(Tap(1,301,"CHECK ALL",bookAudit>0)){bookAudit=1;bookAuditTotal=bookAuditGaps=0;}
   lift=ValleyLift.Find(FocusWing.number);
   if(lift){
    string state=lift.Status;
    int split=state.IndexOf("queue",StringComparison.Ordinal);
    Line(362,split<0?state:state.Substring(0,split),13,2);
    if(split>=0){
     string queue=state.Substring(split).ToUpperInvariant();
     int fold=queue.IndexOf(" UP ",StringComparison.Ordinal);
     Line(386,fold>0?queue.Substring(0,fold):queue,12);
     if(fold>0)Line(406,queue.Substring(fold),12);
    }
    if(Tap(0,438,"CALL UP",lift.IsOpen(bookLanding))&&bookLanding<a.top)lift.Call(bookLanding,1);
    if(Tap(1,438,"CALL DOWN",lift.IsOpen(bookLanding))&&bookLanding>1)lift.Call(bookLanding,-1);
   }else Line(386,"NO LIFT IN THIS BLOCK",14);
   if(Event.current.type!=EventType.Repaint)return;
   Line(334,bookCheck,14,1);
   string Read(ProfilerRecorder r)=>r.Valid&&r.Count>0?r.LastValue.ToString("N0"):"N/A";
   Line(481,$"DRAW {Read(bookDraw)}     TRI {Read(bookTri)}",13,2);
   Line(504,$"RAM {Profiler.GetTotalAllocatedMemoryLong()/1048576} MB   SEEN {bookShown}",13);
   Line(527,$"VIEW {bookRate:F1} FPS    {bookFrame:F2} MS",14);
   var eye=BookLens.transform.position-Vector3.up*1.18f;
   if(ValleyTower.TryLocate(eye,out var no,out var f,out string room))Line(557,$"HERE   {no}   {(f<0?"B1":f+"F")}   {room.ToUpperInvariant()}",14,1);
   else Line(557,"EXTERIOR",14,1);
   var display=ValleyQuarter.Site.halls;
   if(display)Line(578,$"STOREYS {display.Visible}/{display.Count}   CALLS {display.Submitted}",12);
   Line(596,"CYAN   UP   /   YELLOW   DOWN",13,2);
   Line(621,"WHITE   LIFT   /   GREEN   POST",13);
   Line(651,"FREE CAM   WASD / Q E / RMB",14);
   Line(680,"F10   BACK TO PLAY",14,1);
  }
 }
}
