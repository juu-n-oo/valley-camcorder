using UnityEngine;

namespace ValleyCamcorder {
    internal sealed partial class ValleyCharacterDemo {
        static readonly bool oldFlankHeading=BattleRules.Has("--match-legacy-flank");

        // A local player or spectator can look anywhere. Against another NPC the
        // only reference needed for a lateral move is the current observed bearing.
        static Vector3 FlankHeading(bool botDuel,Vector3 observed,Vector3 self,Vector3 playerFacing){
            Vector3 axis=botDuel?observed:playerFacing;
            axis.y=0;
            if(botDuel&&axis.sqrMagnitude<.0001f){axis=self;axis.y=0;}
            return axis.normalized;
        }

        internal static bool ReviewPostFlank(){
            var seen=new Vector3(8,4,0);
            var a=FlankHeading(true,seen,Vector3.back,Vector3.left);
            var b=FlankHeading(true,seen,Vector3.back,Vector3.forward);
            var c=FlankHeading(true,-seen,Vector3.back,Vector3.left);
            var d=FlankHeading(false,seen,Vector3.back,Vector3.forward);
            var e=FlankHeading(true,Vector3.up,Vector3.back,Vector3.forward);
            bool same=a==b&&a==Vector3.right;
            bool lateral=Mathf.Abs(Vector3.Dot(Vector3.Cross(Vector3.up,a),seen))<.001f;
            bool ok=same&&lateral&&c==-a&&d==Vector3.forward&&e==Vector3.back;
            Debug.Log($"MATCH POST FLANK pass={ok} viewerIndependent={same} lateral={lateral} mirrored={c==-a} againstPlayer={d==Vector3.forward} vertical={e==Vector3.back} legacy={oldFlankHeading}");
            return ok;
        }
    }
}
