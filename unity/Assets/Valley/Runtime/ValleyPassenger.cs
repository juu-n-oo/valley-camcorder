using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyFixture
    {
        internal bool EntryClear=>kind=="carDoor"&&!locked&&opened&&opening>.94f&&!Broken;
    }
    internal sealed partial class ValleyCharacterDemo
    {
        ValleyFixture passengerCar,entryDoor;
        Vector3 boardingStart;
        Quaternion standingTurn;
        float entryClock,doorSide;
        internal bool InTransit=>passengerCar;
        internal bool BoardPassenger(ValleyFixture car,ValleyFixture door){
            if(!car||!door||!door.EntryClear||patrolBike||Fallen||Swimming||passengerCar||InExchange)return false;
            var local=car.transform.InverseTransformPoint(door.transform.position);
            if(Mathf.Abs(local.x)<.5f||Mathf.Abs(local.x)>1.2f||local.z>-.25f||local.z< -1.7f)return false;
            doorSide=Mathf.Sign(local.x);
            var start=car.transform.InverseTransformPoint(Position);
            if(start.x*doorSide<1.05f||start.x*doorSide>2.45f||Mathf.Abs(start.z+.35f)>1.15f)return false;
            boardingStart=Position;standingTurn=body.rotation;
            entryDoor=door;passengerCar=car;entryClock=0;
            patrolVelocity=Vector3.zero;
            patrolCollider.enabled=false;
            if(matchProp)matchProp.gameObject.SetActive(false);
            if(patrolCase)patrolCase.HideImmediately();
            if(RefillVisual)RefillVisual.gameObject.SetActive(false);
            return true;
        }
        internal void PassengerPose(float dt){
            entryClock+=dt;
            var frame=passengerCar.transform;
            bool van=passengerCar.name.StartsWith("Starex");
            float t=Mathf.Clamp01(Mathf.Min(entryClock,5-entryClock)/2);
            float Phase(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            var forward=-frame.forward;
            var outside=frame.right*doorSide;
            var side=Quaternion.LookRotation(outside);
            var front=Quaternion.LookRotation(forward);
            float turn=Phase(.46f,1);
            float sit=Phase(.12f,.71f);
            var edge=frame.TransformPoint(doorSide*1.26f,0,van?-.52f:-.27f);
            var seat=frame.TransformPoint(doorSide*(van?.49f:.397f),0,van?-.63f:-.28f);
            var baseAt=Vector3.Lerp(boardingStart,edge,Phase(0,.42f));
            baseAt=Vector3.Lerp(baseAt,seat,Phase(.35f,.90f));
            var rotation=Quaternion.Slerp(Quaternion.Slerp(standingTurn,side,Phase(0,.32f)),front,turn);
            body.SetPositionAndRotation(baseAt,rotation);
            var hips=joints[1];
            hips.position=Vector3.Lerp(hips.position,baseAt+Vector3.up*(van?.757f:.388f),sit);
            float duck=Phase(.08f,.40f)*(1-Phase(.78f,1));
            joints[2].rotation=Quaternion.AngleAxis(duck*(van?22:16)+sit*(van?26:38),body.right)*joints[2].rotation;
            joints[5].rotation=Quaternion.AngleAxis(duck*9+sit*(van?0:8),body.right)*joints[5].rotation;
            // Reserve clearance for the helmet during the turn through the door as well as at rest.
            float top=frame.InverseTransformPoint(joints[5].position).y+.29f;
            if(plates[0]){
                var shell=plates[0].GetComponent<MeshFilter>();
                var bounds=shell.sharedMesh.bounds;
                for(int k=0;k<8;k++){
                    var corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1));
                    top=Mathf.Max(top,frame.InverseTransformPoint(shell.transform.TransformPoint(corner)).y);
                }
            }
            hips.position-=frame.up*Mathf.Max(0,top-(van?1.73f:1.25f))*Phase(.08f,.34f);
            for(int k=0;k<2;k++){
                float sign=k==0?-1:1;
                int leg=9+k*6,arm=leg-3;
                float delay=sign==doorSide?.10f:0;
                float fold=Phase(.43f+delay,.89f+delay);
                var floor=edge+outside*.31f+Vector3.up*.1f+side*Vector3.right*sign*.14f;
                var foot=seat+forward*.39f+front*Vector3.right*sign*.13f+Vector3.up*(van?.46f:.21f);
                var goal=Vector3.Lerp(floor,foot,fold)+Vector3.up*(Mathf.Sin(fold*Mathf.PI)*.19f);
                var shoe=joints[leg+2];
                var rest=shoe.rotation;
                ReachMatch(leg,Vector3.Lerp(shoe.position,goal,Phase(0,.4f)),body.forward+Vector3.up*.7f+body.right*sign*.12f);
                shoe.rotation=rest;
                var palm=hips.position+body.forward*.39f+body.right*sign*.215f+body.up*.23f;
                ReachMatch(arm,Vector3.Lerp(joints[arm+2].position,palm,Phase(0,.35f)),body.right*sign-body.up);
            }
            if(entryClock>=5||!entryDoor||!entryDoor.EntryClear){
                body.SetPositionAndRotation(boardingStart,standingTurn);
                passengerCar=entryDoor=null;
                patrolCollider.enabled=true;
                BeginRegrip();
            }
        }
    }
}
