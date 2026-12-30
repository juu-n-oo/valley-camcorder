using UnityEngine;

namespace ValleyCamcorder {
    // Opt-in only. Bracket regular Updates before delayed calls + coroutines.
    [DefaultExecutionOrder(31000)]
    public sealed class ValleyEntryTail : MonoBehaviour {
        internal ValleyEntryReview owner;
        // The test scene normally has no native draw while minimized.
        // Submit only after the player and deployment cameras have moved.
        void LateUpdate(){
            if(owner&&owner.enabled)owner.DrawView();
        }
        void Update(){
            if(owner&&owner.enabled)owner.TailMark();
            else Destroy(this);
        }
    }
}
