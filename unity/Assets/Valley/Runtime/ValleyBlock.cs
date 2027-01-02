using System;

namespace ValleyCamcorder
{
 // Map selection applies to the upcoming match. The existing Active
 // flag remains specific to apartment-only systems (lifts, floors).
 internal static partial class ValleyBlock
 {
  internal enum Site { Valley, Estate, Fortress }
  internal const string Title="윗동네, 아랫동네";
  internal const string English="Upper Block, Lower Block";
  internal const string FortressName="GYEJOKSANSEONG";
  internal static Site Selected {get;private set;}=CommandSite();
  internal static bool Active=>Selected==Site.Estate;
  internal static bool Citadel=>Selected==Site.Fortress;
  internal static bool TrackOnly=>Citadel;
  internal static bool HasRoutes=>Active||Citadel;
  // Loading can start in the garage. A launch from the title screen
  // shares the pending request and only waits for the selected field.
  internal static void Prepare(){
   if(Citadel)ValleyCitadelLibrary.Prepare();
   else if(Active)ValleyDistrictLibrary.Prepare();
  }
  internal static bool Loading=>Citadel?ValleyCitadelLibrary.Loading:Active&&ValleyDistrictLibrary.Loading;
  internal static float Progress=>Citadel?ValleyCitadelLibrary.Progress:Active?ValleyDistrictLibrary.Progress:1;
  internal static string PostAsset=>Citadel?"Citadel/Posts":Active?"Block/Posts":"HwayangStrategic";
  internal static string RouteAsset=>Citadel?"Citadel/Lanes":"UpperLanes";
  internal static string Label=>Citadel?FortressName:Active?"UPPER / LOWER":"HWAYANG";
  static Site CommandSite(){
   var args=Environment.GetCommandLineArgs();
   return Array.IndexOf(args,"--gyejok")>=0?Site.Fortress:
          Array.IndexOf(args,"--upper-block")>=0?Site.Estate:Site.Valley;
  }
  internal static void Select(bool upper)=>Selected=upper?Site.Estate:Site.Valley;
  internal static void Select(Site value)=>Selected=value;
  internal static Site Following=>Selected switch{
   Site.Valley=>Site.Estate,Site.Estate=>Site.Fortress,_=>Site.Valley};
  internal static void Next()=>Selected=Following;
  // Mode, cost and depot ownership are still checked by the match.
  // 0 infantry / HQ flight, 1 bike, 2 house armour, 3 scout.
  internal static bool Allows(string label,int kind)=>!TrackOnly||kind is 0 or 2;
  internal static bool Allows(HouseKit vehicle)=>vehicle!=null&&
   (!TrackOnly||vehicle.scout==0&&vehicle.tracks);
 }
}
