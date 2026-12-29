using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder {
    public sealed partial class ValleyTape {
        // Called only in the HUD verification player. Isolate from live actors
        // and scenery, but keep the ordinary throw registry and damage events.
        bool ReviewFusePropagation(Vector3 origin) {
            var group=new List<ValleyThrown>();
            var root=new GameObject("Ordnance check props").transform;
            var others=new List<ValleyThrown>();
            ValleyThrown Place(Vector3 point,bool timed) {
                var holder=new GameObject("Fixture").transform;
                holder.SetParent(root,false);
                _=new ValleyThrowKit(player,holder,timed?32:31);
                var prop=holder.GetChild(0);
                prop.position=point;
                var item=new GameObject("Placed device").AddComponent<ValleyThrown>();
                item.Init(player,null,prop,true,group);
                if(timed)item.Install(prop,45);
                else item.Release(prop,Vector3.zero);
                holder.gameObject.SetActive(false);
                others.Add(item);
                return item;
            }
            try {
                // Deliberately register the far device first. The game should
                // commit the intersection closest to the beginning of a segment.
                var second=Place(origin+Vector3.right*2,true);
                var first=Place(origin,false);
                var outside=Place(origin+Vector3.forward*8,false);
                var bridge=Place(origin+Vector3.left*3,false);
                var offset=Vector3.up*.21f;
                bool clear=!ValleyThrown.StrikeCharge(origin+Vector3.left+offset,origin+3*Vector3.right+offset,out _);
                bool struck=ValleyThrown.StrikeCharge(origin+Vector3.left,origin+3*Vector3.right,out var hit);
                bool only=clear&&struck&&(hit-origin).sqrMagnitude<.0001f&&first.ShotFuse&&
                          first.TimeLeft==0&&!second.ShotFuse&&!bridge.ShotFuse&&outside.Waiting;
                first.Advance(0);
                bool chain=!ValleyThrown.Live.Contains(first)&&group.Count==3&&second.ShotFuse&&bridge.ShotFuse&&
                           second.TimeLeft>0&&second.TimeLeft<bridge.TimeLeft&&bridge.TimeLeft<.4f&&outside.Waiting;
                float duration=second.TimeLeft;
                if(chain){
                    second.Advance(duration*.75f);
                    chain=ValleyThrown.Live.Contains(second)&&second.TimeLeft>0;
                    second.Advance(duration*.25f+.001f);
                    chain&=!ValleyThrown.Live.Contains(second)&&outside.Waiting;
                    bridge.Advance(.42f);
                    chain&=!ValleyThrown.Live.Contains(bridge)&&outside.Waiting&&group.Count==1;
                }
                var timer=Place(origin-Vector3.forward*8,true);
                var timerAt=timer.transform.position;
                bool direct=ValleyThrown.StrikeCharge(timerAt+Vector3.back,timerAt+Vector3.forward,out _)&&
                            timer.ShotFuse&&timer.TimeLeft==0;
                if(direct)timer.Advance(0);
                direct&=!ValleyThrown.Live.Contains(timer)&&outside.Waiting;
                bool ok=only&&chain&&direct;
                Debug.Log($"FUSE initial={only} propagation={chain} distantUnlit={outside.Waiting} timer={direct} delay={duration:F3} pass={ok}");
                return ok;
            } finally {
                foreach(var item in others)if(item&&ValleyThrown.Live.Remove(item))Destroy(item.gameObject);
                Destroy(root.gameObject);
            }
        }
    }
}
