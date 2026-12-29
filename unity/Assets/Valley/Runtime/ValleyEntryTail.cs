using UnityEngine;

namespace ValleyCamcorder {
    // Opt-in only. Bracket regular Updates before delayed calls + coroutines.
    [DefaultExecutionOrder(31000)]
    public sealed class ValleyEntryTail : MonoBehaviour {
        internal ValleyEntryReview owner;
        void Update(){
            if(owner&&owner.enabled)owner.TailMark();
            else Destroy(this);
        }
    }
}
