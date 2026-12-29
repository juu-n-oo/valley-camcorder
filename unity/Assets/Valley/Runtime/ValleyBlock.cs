using UnityEngine;

namespace ValleyCamcorder
{
 // A choice belongs to the upcoming match. The physical world is installed
 // on entry, after the player finishes changing their kit.
 internal static partial class ValleyBlock
 {
  internal const string Title="윗동네, 아랫동네";
  internal const string English="Upper Block, Lower Block";
  internal static bool Active {get;private set;}=
   System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"--upper-block")>=0;
  internal static void Select(bool upper)=>Active=upper;
 }
}
