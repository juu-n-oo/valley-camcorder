using UnityEngine;
using Berth=ValleyCamcorder.ValleyStrategicView.AirRider;

namespace ValleyCamcorder
{
    public sealed partial class ValleyPlayer
    {
        internal Berth flight;
        internal bool FlightView=>flight!=null&&flight.AtHelm&&flight.Aboard;
        internal bool AirLocked=>flight!=null&&flight.Attached;
        internal bool OnDeck=>flight?.Aboard==true;
        internal Collider DeckCollider=>body;
        internal float AirBrace=>flight?.brace??0;
        internal Vector3 AirStride(float dt)=>flight?.Aboard==true?flight.ship.Level*flight.travel*dt:Vector3.zero;
        internal float LensZoom=>FlightView?flight.ship.zoom:1;
        internal bool LeftDeck;
        internal bool FlightOutside=>flight!=null&&!flight.Aboard;
        internal bool FlightFeet=>flight!=null?flight.Grounded:body.isGrounded;
        ValleyYunmi airModel;
        float landFov,landNear,landFar;
        bool seenLens;
        internal ValleyStrategicView.AirCommand? airReview;
        internal void JoinAir(Berth berth){
            flight=berth;LeftDeck=false;
            airModel=GetComponent<ValleyYunmi>();
            landFov=view.fieldOfView;landNear=view.nearClipPlane;landFar=view.farClipPlane;
            if(airModel)airModel.ThirdPerson=false;
            Swimming=Diving=Underwater=Prone=false;
            seenLens=false;
            momentum=default;groundGrade=default;ClearEntry();vertical=0;moveVelocity=default;
            body.height=1.73f*ValleyNajin.ChildScale;body.center=Vector3.up*(.02f+.5f*body.height);
            if(berth.AtHelm){
                SetDrawn(false,false);Equipment.Cancel();hands.HideOnFall();ShowAirLens();
            }else SetDrawn(true,false);
            CarryAir(berth);
        }
        internal void CarryAir(Berth rider){
            if(flight!=rider||!rider.Aboard)return;
            transform.SetPositionAndRotation(rider.World,Quaternion.Euler(0,yaw=rider.Course,0));
            last=transform.position;footHeight=last.y;
        }
        internal void LeaveAir(){
            LeftDeck=FlightOutside;
            RestoreWorldLens();
            flight=null;airReview=null;
            if(!body||!view)return;
            vertical=0;moveVelocity=default;
            last=transform.position;
            CombatBoundary.Step(0,world&&world.Map!=null&&LimitAt(last)==Limit.None,Health>0);
            if(Health>0&&!Rewinding&&Equipment!=null)SetDrawn(true,false);
        }
        void RestoreWorldLens(){
            if(!seenLens)return;
            seenLens=false;
            if(!view)return;
            view.fieldOfView=landFov;view.nearClipPlane=landNear;view.farClipPlane=landFar;
            view.ResetProjectionMatrix();
            view.transform.SetLocalPositionAndRotation(new Vector3(0,stance,0),Quaternion.Euler(pitch,0,0));
        }
        internal void ShowAirLens(){
            if(!FlightView||Paused||Health<=0||Rewinding||!view.enabled)return;
            if(StrategicView.OutsideReview)return;
            if(airModel)airModel.ThirdPerson=false;
            var s=flight.ship;seenLens=true;
            view.nearClipPlane=.037f;view.farClipPlane=FieldDisplay.ViewDistance(Mathf.Max(landFar,1350));view.fieldOfView=s.Fov;
            float jolt=s.shake*.217f+Mathf.InverseLerp(1,12,s.zoom)*.017f;
            view.transform.SetPositionAndRotation(s.Eye,s.camera.rotation*Quaternion.Euler(jolt*Mathf.Sin(s.age*18),0,jolt*Mathf.Sin(s.age*7.38f)));
        }
        void ReadAir(Controls buttons){
            if(!FlightView)return;
            var s=flight.ship;
            var input=new ValleyStrategicView.AirCommand{
                forward=buttons.move.y,turn=buttons.move.x,climb=(buttons.jumpHeld?1:0)-(buttons.crouch?1:0),
                fine=buttons.run,look=buttons.look,zoom=Input.mouseScrollDelta.y,
                tool=Pressed(KeyCode.Alpha1,KeyCode.Keypad1)?1:Pressed(KeyCode.Alpha2,KeyCode.Keypad2)?2:
                    Pressed(KeyCode.Alpha3,KeyCode.Keypad3)?3:0,
                change=buttons.reload,drop=Input.GetKeyDown(KeyCode.G),fix=Input.GetKey(KeyCode.X),
                photo=buttons.trigger,home=buttons.inspect,exit=buttons.interact
            };
            s.command=airReview??input;
        }
        // Preserve the match and supply clocks while the operator is using
        // a different input context. No slot, grenade or V key can leak out.
        bool AirControl(float dt,ref Controls keys){
            if(flight!=null&&!flight.AtHelm&&flight.Aboard&&StrategicView)StrategicView.PrepareDeck();
            var r=flight;
            if(r==null)return false;
            if(Health<=0||Incapacitated){StrategicView.ReleasePlayerAir();return false;}
            if(r.Free){
                RestoreWorldLens();
                keys.z=keys.freeze=keys.range=keys.interact=keys.interactHeld=false;
                return false;
            }
            bool isolated=r.Attached;
            if(isolated&&airModel)airModel.ThirdPerson=false;
            if(isolated){
                SetDrawn(false,false);bagSelected=false;melee?.Hide();
                Equipment.Advance(dt,false,false,false,false,0,0,gait);
                Resupply?.Advance(dt,false);
                coverOffset=default;CoverLean=0;Prompt=null;
            }
            if(r.AtHelm){
                ReadAir(keys);
                hands.HideOnFall();ShowAirLens();
                return true;
            }
            RestoreWorldLens();
            if(r.InPassage){
                r.Passage(dt);r.Carry();
                pitch=r.look;
                stance=Mathf.Lerp(.93f,1.086f,r.sitting);
                view.transform.SetLocalPositionAndRotation(new Vector3(.018f,.015f*Mathf.Sin(r.walking*11)+stance,.033f),
                    Quaternion.Euler(pitch,0,Mathf.Sin(r.walking*6)*.742f));
                hands.Boarding(r,dt);
                if(r.Free)SetDrawn(true,false);
                if(r.AtHelm)ShowAirLens();
                return true;
            }
            if(r.mode==Berth.Move.Vault){
                r.Transfer(dt);FollowTransfer(r,dt);hands.Boarding(r,dt);
                if(r.Free||flight==null||r.mode==Berth.Move.Drift)SetDrawn(true,false);
                return true;
            }
            keys.z=keys.freeze=keys.interact=keys.interactHeld=keys.range=false;
            return false;
        }
        void FollowTransfer(Berth r,float dt){
            if(r.Aboard)r.Carry();
            else transform.position=r.World;
            last=transform.position;
            float vault=Mathf.Clamp01(r.breach);
            float plant=r.HandPlant;
            pitch=Mathf.MoveTowards(pitch,19*vault+14*plant,dt*141);
            stance=Mathf.MoveTowards(stance,.903f-.261f*vault-.125f*plant,dt*3);
            view.transform.SetLocalPositionAndRotation(new Vector3(0,stance,.062f*vault),
                Quaternion.Euler(pitch,0,-5.1f*vault));
            if(flight==null)return;
            SizeOnDeck(vault>.15f);
        }
        void SizeOnDeck(bool squat){
            body.height=ValleyNajin.ChildScale*(squat?1.34f:1.73f);
            body.center=Vector3.up*(body.height*.5f+.02f);
        }
        void WalkDeck(float dt,Controls input){
            var r=flight;
            Swimming=Underwater=Diving=Prone=false;groundGrade=default;ClearEntry();
            if(!r.Aboard){
                r.Transfer(dt);
                transform.position=r.World;
                last=transform.position;stance=.885f;
                view.transform.localPosition=new Vector3(0,stance,.026f);
                return;
            }
            r.heading=Mathf.DeltaAngle(r.ship.Yaw,yaw);
            r.look=pitch;
            SizeOnDeck(input.crouch);
            Vector2 stick=Vector2.ClampMagnitude(input.move,1);
            float speed=input.crouch?1.44f:input.run?5.05f:2.75f;
            if(Equipment.Aiming)speed*=.79f;
            if(r.Stairs)speed=Mathf.Min(speed,2.05f);
            var wanted=transform.TransformDirection(stick.x,0,stick.y)*speed;
            moveVelocity=Vector3.Lerp(moveVelocity,wanted,1-Mathf.Exp(-dt*16));
            r.Walk(moveVelocity,dt,input.crouch,input.jump,input.move.y>.28f,Equipment.Aiming);
            if(r.mode==Berth.Move.Vault){
                // Both hands leave the grips on this frame. Do not play a
                // normal weapon holster through the planted fingers.
                moveVelocity=default;SetDrawn(false,false);Equipment.StowImmediately();
                hands.Boarding(r,dt);return;
            }
            r.Carry();
            float step=Vector3.ProjectOnPlane(r.travel,Vector3.up).magnitude*dt;
            GaitStepDistance=input.run?.965f:.71f;
            gait+=step*Mathf.PI/GaitStepDistance;
            float bob=r.Grounded?Mathf.Sin(gait*2)*Mathf.Min(.014f,step*.18f)*SchoolRules.Current.cameraBob:0;
            // Top of the rounded rail is 0.921 m. Rise onto the toes and
            // lean out a little when looking down. The muzzle still has
            // to clear the actual rail, rope and fan meshes at this angle.
            float down=Mathf.InverseLerp(0,24,pitch);
            // A belt gun has a deep receiver hanging below its sights.
            // Roll it onto the fore-end instead of jamming the feed box
            // into the top rail. Keep the movement in the existing blend.
            float shoulder=ValleyEagle.IsBeltGun(Equipment.Selected)?.057f:0;
            float supportedEye=1.044f+shoulder+.054f*down;
            float eye=input.crouch?.678f:Mathf.Lerp(.911f,supportedEye,r.brace);
            stance=Mathf.Lerp(stance,eye,1-Mathf.Exp(-dt*18));
            if(Mathf.Abs(r.tilt)>.001f){
                bob-=.048f*Mathf.Abs(r.tilt);
                view.transform.localRotation*=Quaternion.Euler(.71f*r.tilt,0,2.06f*r.tilt);
            }
            float lean=Mathf.Clamp(Berth.Railing(r.local.z)-Mathf.Abs(r.local.x)-.14f,0,.109f);
            view.transform.localPosition=new Vector3(0,stance+bob,r.brace*Mathf.Min(lean,.037f+.072f*down));
            if(r.InPassage)SetDrawn(false,false);
        }
        internal void TouchDown(float speed,bool rescued){
            if(!rescued&&speed>8.5f&&!world.Map.RiverAbove(transform.position))
                Damage(Mathf.RoundToInt((speed-8.5f)*5));
            if(body&&body.enabled)body.Move(Vector3.down*.043f);
            last=transform.position;
        }
    }
    public sealed partial class ValleyEquipment
    {
        // The carry sweep extends past the muzzle and includes the hand.
        // A glancing contact on a round gunwale is a rest, not a wall
        // that should swivel the whole receiver across the operator's eye.
        // Reject only the halo of a *clear* segment above our own top bar.
        bool RestClear(RaycastHit h,Vector3 start,Vector3 dir,float length){
            if(owner.AirBrace<.05f||Aim<.08f||!ValleyAirSurface.Find(h.collider,out var skin)||
                skin.ship!=owner.flight.ship||skin.part!=AirPart.Hull)return false;
            var local=skin.ship.Local(h.point);
            if(local.y<.79f||local.y>.966f||Mathf.Abs(Mathf.Abs(local.x)-Berth.Railing(local.z))>.118f)return false;
            // A belt gun's grip hangs well below its bore. The generic
            // wrist-to-muzzle diagonal passes through a gunwale even when
            // the barrel, muzzle and shot travel wholly above it. Check
            // the real barrel at the rail instead. Leave the wrist and
            // every other solid (including the rigging) in the solver.
            if(eagleSelected&&eagle.BeltFed&&length>.37f&&Aim>.74f){
                var muzzle=eagle.Muzzle;
                var along=eagle.BoreForward;
                float span=Vector3.Dot(muzzle-h.point,along);
                if(Vector3.Dot(dir,along)>.72f&&span>.045f&&span<.86f){
                    var barrel=muzzle-along*span;
                    var basePoint=barrel-along*.098f;
                    if(skin.ship.Local(barrel).y>.942f&&
                       !h.collider.Raycast(new Ray(basePoint,along),out _,span+.107f))return true;
                }
            }
            float at=Mathf.Clamp(Vector3.Dot(h.point-start,dir),0,length);
            if(skin.ship.Local(start+dir*at).y<.931f)return false;
            return !h.collider.Raycast(new Ray(start,dir),out _,length+.01f);
        }
    }
    public sealed partial class ValleyHands
    {
        internal void Boarding(Berth r,float dt){
            UseFemale(false);
            bool grip=r.RailHand(out var hand,out var along);
            bool vault=r.mode==Berth.Move.Vault;
            for(int side=-1;side<=1;side+=2){
                var arm=side>0?right:left;
                float swing=Mathf.Sin(r.walking*5.1f+side*1.52f);
                Vector3 reach=view.TransformPoint(new Vector3(side*.183f,-.37f+swing*.036f,.264f+swing*.071f));
                bool support=grip&&(vault||r.stairs==side);
                if(support){
                    var p=vault?hand+view.right*(side*.171f):hand;
                    var f=vault?Vector3.ProjectOnPlane(view.forward,Vector3.up).normalized:along;
                    var palm=Quaternion.LookRotation(f,Vector3.down+view.right*(side*.17f));
                    var pad=p+Vector3.up*(vault?.047f:.039f);
                    float weight=vault?r.HandPlant:Mathf.Min(1,
                        Mathf.InverseLerp(3.12f,3.46f,Mathf.Abs(r.local.z))*Mathf.InverseLerp(6.28f,5.974f,Mathf.Abs(r.local.z)));
                    arm.Drive(view,pad,vault?.21f:.59f,weight,dt,true,
                        new ValleyHandContact(pad,palm,weight,true));
                }else arm.Drive(view,reach,.31f,.86f,dt,true);
            }
        }
    }
    public sealed partial class ValleyStrategicView
    {
        internal bool InBoardingZone(ValleyCharacterDemo actor)=>OnAirship(actor.MatchSlot+1);
        internal bool HasFallenOverboard(ValleyCharacterDemo actor){
            if(!actor.leftDeck&&Rider(actor.MatchSlot+1)==null)return false;
            if(!layout.Contains(actor.Position))return true;
            actor.leftDeck=false;
            return false;
        }
        internal void ReleasePlayerAir()=>LeaveAir(0);
    }
}
