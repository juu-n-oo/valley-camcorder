using UnityEngine;

namespace ValleyCamcorder
{
    // A single reference asset streams only the fortress and its shared
    // foliage. Switching maps never requires loading apartment interiors.
    public sealed class ValleyCitadelLibrary : ScriptableObject
    {
        internal const string Key="Citadel/Summit";
        public Mesh[] geometry,canopy;
        public Texture2D range;
        // Paired colour and packed linear surface for grass, trail, litter and stone.
        public Texture2D[] scans;
        static ResourceRequest pending;
        internal static ValleyCitadelLibrary Current {get;private set;}
        internal static bool Loading=>pending!=null&&!pending.isDone;
        internal static float Progress=>pending?.progress??(Current?1:0);
        internal static void Prepare()
        {
            if(Current||pending!=null)return;
            FieldStartup.Stamp("citadelRead");
            pending=Resources.LoadAsync<ValleyCitadelLibrary>(Key);
            pending.completed+=Complete;
        }
        static void Complete(AsyncOperation operation)
        {
            if(operation!=pending)return;
            Current=pending.asset as ValleyCitadelLibrary;
            pending=null;
            FieldStartup.Stamp("citadelCached");
        }
        internal static ValleyCitadelLibrary Acquire()
        {
            if(pending!=null&&pending.isDone)Complete(pending);
            if(!Current)Current=Resources.Load<ValleyCitadelLibrary>(Key);
            return Current;
        }
        internal static void Release()
        {
            if(pending!=null)pending.completed-=Complete;
            pending=null;
            Current=null;
        }
    }
}
