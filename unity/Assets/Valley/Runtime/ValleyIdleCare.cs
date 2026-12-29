using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyCharacterDemo
    {
        // Distances are in the source SchoolKit rig. Slot zero is the rim of
        // the helmet; the other anchors lie on mesh 38 and mesh 29 respectively.
        float quiet,adjustment,retreat;
        int adjustCycle,adjustItem,adjustHand;
        Transform kitPull;
        Vector3 kitRest;
        float kitLift;
        internal int ReviewAdjust;
        internal float ReviewPad=-1,ReviewWrist;
        internal Vector3 ReviewAdjustPoint;
        // Test-only measurement independent of the IK goal. Bake the posed
        // digit and compare its nearest vertex at the calibrated seam with
        // the real attachment triangles (not the simplified armour collider).
        internal float ReviewKitGap(){
            var gear=ReviewAdjust==1?plates[0]?.transform:kitPull;
            var finger=patrolDigits[ReviewAdjust==2?1:5];
            if(!gear||!finger||!gear.TryGetComponent<MeshFilter>(out var surface)||
               !finger.TryGetComponent<SkinnedMeshRenderer>(out var glove)||!surface.sharedMesh.isReadable||
               !glove.sharedMesh||!glove.sharedMesh.isReadable){
                Debug.Log($"HUMAN TOUCH item={ReviewAdjust} gear={gear} finger={finger} missingMesh=True");
                return float.PositiveInfinity;
            }
            var shape=new Mesh();
            try{
                // The finger transform includes the actor scale. Request bind units.
                glove.BakeMesh(shape,true);
                // Compare the independently baked vertices against CPU linear
                // skinning using the actual three bones and their bind poses.
                // Do not silently count a target point as a contact.
                var input=glove.sharedMesh;
                var bindings=input.bindposes;
                var bones=glove.bones;
                var points=input.vertices;
                var weights=input.boneWeights;
                var output=shape.vertices;
                if(bindings.Length!=3||bones.Length!=3||points.Length!=weights.Length||points.Length!=output.Length){
                    Debug.Log($"HUMAN TOUCH item={ReviewAdjust} source={points.Length} weights={weights.Length} bake={output.Length} binds={bindings.Length}");
                    return float.PositiveInfinity;
                }
                for(int i=0;i<3;i++)bindings[i]=bones[i].localToWorldMatrix*bindings[i];
                Vector3 q=default;
                float near=float.PositiveInfinity,bakeDistance=float.PositiveInfinity,delta=0;
                for(int i=0;i<points.Length;i++){
                    var bind=weights[i];
                    Vector3 v=points[i];
                    var world=bindings[bind.boneIndex0].MultiplyPoint3x4(v)*bind.weight0+
                        bindings[bind.boneIndex1].MultiplyPoint3x4(v)*bind.weight1+
                        bindings[bind.boneIndex2].MultiplyPoint3x4(v)*bind.weight2;
                    var d=(world-ReviewAdjustPoint).sqrMagnitude;
                    var baked=finger.TransformPoint(output[i]);
                    bakeDistance=Mathf.Min(bakeDistance,(baked-ReviewAdjustPoint).sqrMagnitude);
                    delta=Mathf.Max(delta,(baked-world).sqrMagnitude);
                    if(d<near){near=d;q=world;}
                }
                Debug.Log($"HUMAN TOUCH item={ReviewAdjust} gear={gear.name} finger={finger.name} nearMm={1000*Mathf.Sqrt(near):F3} bakeMm={1000*Mathf.Sqrt(bakeDistance):F3} deltaMm={1000*Mathf.Sqrt(delta):F3} vertices={points.Length}");
                if(near>.0001f||bakeDistance>.0001f||delta>.000001f)return float.PositiveInfinity;
                var vertices=surface.sharedMesh.vertices;
                var triangles=surface.sharedMesh.triangles;
                for(int i=0;i<vertices.Length;i++)vertices[i]=gear.TransformPoint(vertices[i])-q;
                float closest=float.PositiveInfinity;
                static float Segment(Vector3 a,Vector3 b){
                    var edge=b-a;
                    return (a+edge*Mathf.Clamp01(-Vector3.Dot(a,edge)/Mathf.Max(edge.sqrMagnitude,1e-14f))).sqrMagnitude;
                }
                for(int i=0;i<triangles.Length;i+=3){
                    var a=vertices[triangles[i]];var b=vertices[triangles[i+1]];var c=vertices[triangles[i+2]];
                    var n=Vector3.Cross(b-a,c-a);
                    float len=n.sqrMagnitude;
                    if(len>1e-18f&&Vector3.Dot(Vector3.Cross(a,b),n)>=0&&
                       Vector3.Dot(Vector3.Cross(b,c),n)>=0&&Vector3.Dot(Vector3.Cross(c,a),n)>=0){
                        float dot=Vector3.Dot(a,n);
                        closest=Mathf.Min(closest,dot*dot/len);
                    }else closest=Mathf.Min(closest,Mathf.Min(Segment(a,b),Mathf.Min(Segment(b,c),Segment(c,a))));
                }
                return 1000*Mathf.Sqrt(closest);
            }finally{Destroy(shape);}
        }
        internal void ReviewKit(int item){
            ReviewAdjust=item;
            var a=SchoolRules.Current.Draw(8721+item,SchoolRules.Current.storiesThrough);
            a.helmet=item==1?1:0;
            a.torso=item-1;
            a.rabbit=item==2;
            a.hood=false;
            a.Reset();
            Dress(a);
        }
        void RelaxPatrolHands(float amount,float clock){
            if(amount<=0)return;
            for(int k=0;k<2;k++){
                int side=k==0?-1:1;
                int bone=7+k*6;
                float tension=Mathf.Sin(clock*1.53f+side)*amount;
                joints[bone].localRotation*=Quaternion.Euler(0,side*(23*amount+2*tension),0);
                joints[bone+1].localRotation*=Quaternion.Euler(-4*amount+tension,side*14*amount,-side*3*amount);
            }
        }
        void ResetPull(){
            if(kitLift!=0&&kitPull)kitPull.localPosition=kitRest;
            kitLift=0;
        }
        void AccessoryBeat(float dt,float move,bool free){
            if(!free||look==null||Response!=Greeting.Patrol||
               (visitor&&(visitor.position-body.position).sqrMagnitude>144f)){
                quiet=adjustment=0;
                ResetPull();return;
            }
            if(adjustment<=0){
                if(runBlend>.12f)return;
                // A brief stop is enough to begin a check. A slow departure
                // continues it without holding the pathfinding clock.
                quiet+=dt*(move<.07f?1:.44f);
                float interval=(adjustCycle==0?3.1f:10.4f)+fit.phase*5.8f;
                if(quiet<interval||move>.20f)return;
                quiet=0;
                adjustHand=((look.seed+adjustCycle)&1)==0?-1:1;
                adjustCycle++;
                bool rim=look.helmet>0&&plates[0]&&plates[0].enabled&&look.hp[0]>0;
                int pack=look.torso==1?2:look.torso==2&&look.hp[1]>0?3:0;
                adjustItem=rim&&(pack==0||(adjustCycle&1)!=0)?1:pack;
                if(adjustItem==0)return;
                retreat=1;adjustment=.001f;
            }
            adjustment+=dt;
            if(runBlend>.13f)retreat=Mathf.MoveTowards(retreat,0,dt*5.8f);
            if(adjustment>=1.54f||retreat<=0){
                ResetPull();adjustment=0;return;
            }
            CheckGear(adjustItem,adjustHand,adjustment,Mathf.SmoothStep(0,1,retreat),false);
        }
        void CheckGear(int item,int side,float time,float gain,bool log){
            ResetPull();
            int palm=side<0?6:12;
            int first=side<0?0:4;
            var pad=tipHinges[first+1];
            if(!pad||!kitPull&&item!=1)return;
            bool rim=item==1;
            bool bag=item==2;
            float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.64f,time));
            float away=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.02f,1.52f,time));
            float hold=approach*(1-away)*gain;
            float lead=Mathf.SmoothStep(0,1,time/.46f)*(1-Mathf.SmoothStep(0,1,(time-.86f)/.58f))*gain;
            var head=joints[5];
            head.localRotation*=Quaternion.Euler((rim?-3:9)*lead,side*(rim?3:-7)*lead,side*(rim?4:1)*lead);
            if(hold<=0)return;
            var frame=rim?head:kitPull;
            float pull=Mathf.SmoothStep(0,1,(time-.64f)/.17f)*(1-Mathf.SmoothStep(0,1,(time-.84f)/.23f))*gain;
            if(!rim){
                kitLift=pull*.009f;
                frame.localPosition=kitRest+new Vector3(0,kitLift,kitLift*.18f);
            }
            Vector3 surface=rim?new Vector3(side*.20611f,.209f,.1145f):
                bag?new Vector3(-side*.165f,-.13f,.1595f):new Vector3(-side*.12f,-.109f,.2635f);
            var normal=frame.TransformDirection(rim?new Vector3(side*.874f,0,.486f):Vector3.forward);
            Vector3 contact=frame.TransformPoint(surface)+normal*(.0016f*ActorScale);
            var tangent=body.TransformDirection(rim?new Vector3(-side*.39f,.91f,-.11f):
                new Vector3(-side*.84f,.165f,-.52f)).normalized;
            var rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(normal,tangent),-tangent);
            var hand=joints[palm+2];
            var lower=joints[palm+1];
            var upper=joints[palm];
            var looseHand=hand.rotation;
            var looseUpper=upper.rotation;
            var looseLower=lower.localRotation;
            // The fingers open before the arm reaches the strap. The middle
            // pad leads; the remaining fingertips trail by a few degrees.
            float open=Mathf.SmoothStep(0,1,hold*1.65f);
            for(int d=0;d<4;d++){
                int i=first+d;
                if(!patrolDigits[i]||!middleHinges[i]||!tipHinges[i])continue;
                float curl=d==1?7:4;
                patrolDigits[i].localRotation=Quaternion.Slerp(patrolDigits[i].localRotation,Quaternion.Euler(curl,0,0),open);
                middleHinges[i].localRotation=Quaternion.Slerp(middleHinges[i].localRotation,Quaternion.Euler(curl+3*pull,0,0),open);
                tipHinges[i].localRotation=Quaternion.Slerp(tipHinges[i].localRotation,Quaternion.Euler(.5f*curl,0,0),open);
            }
            // Sample the distal middle-finger pad in Mascots 21 and 25,
            // rather than the centre of the last phalanx.
            var tip=new Vector3(0,-.01917f,.001744f);
            var point=pad.TransformPoint(tip);
            var target=contact-rotation*(Quaternion.Inverse(looseHand)*(point-hand.position));
            // Keep the wrist outside the collar until the pad arrives.
            target+=(body.forward*.115f+body.right*(side*.105f))*((1-hold)*ActorScale);
            var pole=body.TransformDirection(rim?new Vector3(side*1.4f,-.38f,.57f):new Vector3(side*.8f,-.65f,1.7f));
            ReachMatch(palm,target,pole);
            upper.rotation=Quaternion.Slerp(looseUpper,upper.rotation,hold);
            lower.localRotation=Quaternion.Slerp(looseLower,lower.localRotation,hold);
            hand.rotation=Quaternion.Slerp(looseHand,rotation,hold);
            if(log){
                ReviewAdjustPoint=frame.TransformPoint(surface);
                ReviewPad=Vector3.Distance(pad.TransformPoint(tip),ReviewAdjustPoint)*1000;
                ReviewWrist=Vector3.Angle(hand.position-lower.position,-hand.up);
            }
        }
    }
}
