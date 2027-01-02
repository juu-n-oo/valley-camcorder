using UnityEngine;

namespace ValleyCamcorder
{
    // A reference list, not a copy of the geometry. Unity can stream a group
    // asynchronously via these references, whereas LoadAll blocks the caller.
    public sealed class ValleyDistrictLibrary : ScriptableObject
    {
        public Mesh[] buildings, streets, trees, roadTops;
        public Texture2D hinterland;
        internal static Texture2D LandCover=>cache&&cache.hinterland?cache.hinterland:Resources.Load<Texture2D>("Block/Hinterland");
        const string address="Block/DistrictLibrary";
        static ResourceRequest pending;
        static ValleyDistrictLibrary cache;
        internal static bool Loading=>pending!=null&&!pending.isDone;
        internal static float Progress=>pending?.progress??1f;
        internal static void Prepare()
        {
            if(cache||pending!=null)return;
            FieldStartup.Stamp("districtRead");
            pending=Resources.LoadAsync<ValleyDistrictLibrary>(address);
            pending.completed+=Ready;
        }
        static void Ready(AsyncOperation work)
        {
            if(pending!=work)return;
            cache=pending.asset as ValleyDistrictLibrary;
            pending=null;
            FieldStartup.Stamp("districtCached");
        }
        internal static void Release()
        {
            if(pending!=null)pending.completed-=Ready;
            pending=null;
            cache=null;
        }
        internal static Mesh[] Geometry(string path)
        {
            if(pending!=null&&pending.isDone)Ready(pending);
            if(!cache&&pending==null)cache=Resources.Load<ValleyDistrictLibrary>(address);
            if(cache){
                var group=path switch{
                    "Block/Quarter"=>cache.buildings,
                    "Block/Beyond"=>cache.streets,
                    "Block/Canopy"=>cache.trees,
                    "Block/RoadTops"=>cache.roadTops,
                    _=>null
                };
                if(group!=null&&group.Length>0)return group;
            }
            // An editor run or a project with custom source paths may have no
            // manifest yet. Preserve the exact same direct source lookup.
            return Resources.LoadAll<Mesh>(path);
        }
    }
}
