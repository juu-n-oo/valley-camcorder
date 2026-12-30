using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyFixture : MonoBehaviour
    {
        internal ValleyParkedShell distantShell;
        internal ValleyCharacterDemo lastShooter;
        internal bool playerImpact;
        public string kind;
        public bool portable, small, locked, opened, enabledState;
        public Vector3 grip, size;
        public Vector3 closedAt;
        public Quaternion closedRotation = Quaternion.identity;
        public float swing, pitch, roll, mass = 1, durability;
        public ValleyFixture motionDriver;
        public float[] motionRange;
        public Vector3 travel;
        public ValleyFixture relatedDoor, window;
        public ValleyFixture[] vehicleDoors;
        internal ValleyFixture[] vehicleInterior=System.Array.Empty<ValleyFixture>();
        // Only parked car trim needs this lookup. Children are fixed after
        // assembly, but bounds move with the door and update after each dent.
        MeshRenderer[] interiorSurfaces;
        internal void BindInteriorSurfaces()
        {
            interiorSurfaces=System.Array.FindAll(GetComponentsInChildren<MeshRenderer>(true),
                renderer=>renderer.GetComponentInParent<ValleyFixture>(true)==this);
        }
        float opening;
        internal float GapFraction=>Broken?1f:Mathf.Clamp01(opening);
        float ignitionTime, nextSpark, lightAt, clickUntil, wheelDrop, appliedControl, hitCooldown;
        bool failed;
        int tankHits;
        bool pushed;
        Rigidbody body;
        Collider[] hitboxes;
        internal bool Intercepts(Vector3 feet,Vector3 target){
            var from=feet+Vector3.up*.79f;
            var line=target-from;
            var ray=new Ray(target,-line);
            foreach(var box in hitboxes)
                if(box&&box.enabled&&!box.isTrigger&&box.Raycast(ray,out _,line.magnitude))return true;
            return false;
        }
        GameObject flame, spark, stream;
        AudioSource water;
        internal ValleyMapInteractions effects;
        internal ValleyMapInteractions.Part Recipe { get; private set; }
        internal bool Burning { get; set; }
        internal bool CollapsedFabric { get; set; }
        public bool Broken { get; private set; }
        internal bool HasPower => !failed && !Broken;
        internal string ImpactMaterial => kind switch
        {
            "glass" or "carLens"=>"glass",
            "ceramic" or "plate" or "bowl" or "cup"=>"ceramic",
            "tube" or "carTire"=>"vinyl",
            "chair" or "tent" or "umbrella" or "cushion"=>"cloth",
            "pamphlet" or "document"=>"paper",
            "door" or "woodFloor" or "woodStair" or "desk" or "rack"=>"wood",
            "table" or "phone" or "crt" or "box"=>"plastic",
            "wallPanel" or "serviceStand"=>"rock",
            _=>"metal"
        };

        public bool CanUse => !failed && !Broken && (kind is "door" or "fridge" or "carDoor" or "carLid" or "carStorage" or "carLock" or "carHandle"
            or "light" or "faucet" or "valve" or "burner");
        public bool IsSeat => kind is "chair" or "cushion";
        public bool Igniting { get; private set; }
        public string UsePrompt
        {
            get
            {
                if(IsLocked) return "LOCKED";
                if(kind=="carStorage" && motionRange?.Length==2) return opened?"E  UNFOLD AISLE SEAT":"E  FOLD AISLE SEAT";
                if(kind=="carLock") return "E  UNLOCK CAR";
                if(kind=="burner") return enabledState ? $"E  {Recipe?.label} BURNER OFF" : $"HOLD E  LIGHT {Recipe?.label} BURNER";
                if(kind is "light" or "faucet" or "valve") return $"E  {(kind=="valve" ? "GAS VALVE" : kind.ToUpperInvariant())}  {(enabledState ? "OFF" : "ON")}";
                if(kind=="door") return $"HOLD E  {(opened ? "CLOSE" : "OPEN")}  {(Recipe?.label=="WINDOW" ? "WINDOW" : "DOOR")}";
                return opened ? "E  CLOSE" : "E  OPEN";
            }
        }
        internal ValleyFixture gasValve;
        internal int equipmentSlot;
        public bool IsLocked => locked || relatedDoor && relatedDoor.locked ||
            kind=="carLock" && window && window.gameObject.activeSelf;
        internal bool RimGrip => kind is "bowl" or "plate";
        internal bool RoundGrip => kind is "tumbler" or "jar" or "cup" or "flask";
        public Vector3 LocalContact => kind switch
        {
            "bowl" => new Vector3(.113f,.073f,0),
            "plate" => new Vector3(.156f,.034f,0),
            "cup" or "tumbler" or "flask" or "jar" => new Vector3(size.x*.50f+.015f,size.y*.56f,0),
            _ => grip
        };
        internal Vector3 RimPad(int digit)
        {
            // Match the outside and inside lip profiles of the dish meshes.
            bool bowl=kind=="bowl";
            float angle=(digit==4?-.09f:(digit-1)*.19f);
            float radius=digit==4?(bowl?.094f:.137f):(bowl?.097f:.140f);
            float height=digit==4?(bowl?.087f:.046f):(bowl?.060f:.025f);
            return transform.TransformPoint(new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius));
        }

        internal Vector3 RoundPad(int digit)
        {
            float height=size.y*(digit==4?.76f:.74f-digit*.155f);
            float radius=OuterRadius(height)+.008f;
            float angle=digit==4?-.72f:.72f+digit*.15f;
            return transform.TransformPoint(new Vector3(Mathf.Cos(angle)*radius,height,Mathf.Sin(angle)*radius));
        }

        float OuterRadius(float height) => kind switch
        {
            "bowl" => height<.052f?Mathf.Lerp(.044f,.085f,height/.052f):Mathf.Lerp(.085f,.096f,(height-.052f)/.023f),
            "plate" => height<.024f?Mathf.Lerp(.064f,.129f,height/.024f):Mathf.Lerp(.129f,.141f,(height-.024f)/.011f),
            "tumbler" => Mathf.Lerp(.032f,.041f,(height-.013f)/.091f),
            "jar" => height>.104f?.060f:Mathf.Lerp(.058f,.054f,height/.104f),
            _ => size.x*.50f
        };

        internal float DishPenetration(Vector3 point,float clearance)
        {
            var local=transform.InverseTransformPoint(point);
            float height=kind=="plate"?.039f:kind=="bowl"?.079f:size.y;
            float inward=OuterRadius(local.y)+clearance-new Vector2(local.x,local.z).magnitude;
            return Mathf.Max(0,Mathf.Min(inward,Mathf.Min(local.y+clearance,height+clearance-local.y)));
        }

        public Vector3 Contact => transform.TransformPoint(LocalContact);
        public bool IsCarried { get; private set; }

        void Awake()
        {
            opening = opened ? 1 : 0;
            if(name.StartsWith("Starex ") && kind is "carBody" or "carDoor" or "carLid"){
                // Recover the FBX coordinates at rest even as doors rotate about their own pivots.
                Vector4 offset=name switch{
                    "Starex body"=>new Vector4(0,0,0,1),
                    "Starex hood"=>new Vector4(0,1.28393269f,-1.46575677f,1),
                    "Starex door front left"=>new Vector4(.871465f,1.08634f,-1.41602f,1),
                    "Starex door front right"=>new Vector4(-.871465f,1.08634f,-1.41602f,1),
                    "Starex door sliding right"=>new Vector4(-.897537f,1.09931f,-.21233f,1),
                    "Starex tailgate"=>new Vector4(0,1.89408f,2.14259f,1),
                    _=>Vector4.zero};
                if(offset.w!=0){
                    var block=new MaterialPropertyBlock();
                    bool pearl=false;
                    foreach(var skin in GetComponentsInChildren<MeshRenderer>(true))
                        if(skin.sharedMaterial&&skin.sharedMaterial.HasProperty("_Kind")&&skin.sharedMaterial.GetInt("_Kind")==59){pearl=true;break;}
                    bool fitted=ValleyVanPanels.Fit(this,offset,pearl);
                    foreach(var part in GetComponentsInChildren<MeshRenderer>(true)){
                        if(part.GetComponentInParent<ValleyFixture>()!=this)continue;
                        if(!part.sharedMaterial||!part.sharedMaterial.HasProperty("_PanelPivot"))continue;
                        if(fitted&&name!="Starex body"&&name!="Starex hood"&&part.sharedMaterial.GetInt("_Kind") is 58 or 59){
                            part.forceRenderingOff=true;
                            continue;
                        }
                        if(fitted)offset.w=name=="Starex hood"?3:2;
                        part.GetPropertyBlock(block);block.SetVector("_PanelPivot",offset);part.SetPropertyBlock(block);
                    }
                }
            }
            var colliders=GetComponentsInChildren<Collider>(true);
            hitboxes=System.Array.FindAll(colliders,hit=>hit.GetComponentInParent<ValleyFixture>()==this);
            previousPosition=wakeAt=transform.position;
        }

        internal bool GripSurface(Vector3 origin,Vector3 direction,float distance,out Vector3 surface)
        {
            // Carried fixtures disable their physics hitboxes. Intersect the same
            // local box faces directly so contact follows the held object anyway.
            surface=default;
            bool found=false;
            foreach(var hit in hitboxes)
            {
                if(hit is not BoxCollider box || box.isTrigger)continue;
                var start=box.transform.InverseTransformPoint(origin);
                var step=box.transform.InverseTransformVector(direction);
                var bounds=new Bounds(box.center,box.size);
                if(bounds.Contains(start) || !bounds.IntersectRay(new Ray(start,step),out float along))continue;
                var point=box.transform.TransformPoint(start+step.normalized*along);
                float reach=Vector3.Distance(origin,point);
                if(reach>=distance)continue;
                surface=point;
                distance=reach;
                found=true;
            }
            return found;
        }

        internal void Link(ValleyMapInteractions.Part part,ValleyMapInteractions map)
        {
            Recipe=part;
            if(kind=="carStorage" && part.grip?.Length==3)
            {
                // A storage fixture may be loaded from a scene baked before its handle was remodeled.
                grip=ValleyManifest.Point(part.grip);
                var handle=transform.Find("Handle interaction");
                if(handle) handle.localPosition=grip;
            }
            if(kind is "valve" or "burner" or "faucet" or "light" && ValleyMapInteractions.HasPoint(part.useAt))
            {
                var handle=transform.Find("Handle interaction");
                if(!handle)
                {
                    handle=new GameObject("Handle interaction").transform;
                    handle.SetParent(transform,false);
                    handle.gameObject.AddComponent<BoxCollider>().isTrigger=true;
                }
                handle.position=ValleyManifest.Point(part.useAt);
                handle.GetComponent<BoxCollider>().size=ValleyManifest.Size(part.useSize);
            }
            if(ValleyMapInteractions.HasPoint(part.flameAt))
                flame=map.Draw(part.flame,ValleyManifest.Point(part.flameAt),map.transform,"Blue burner flame");
            if(ValleyMapInteractions.HasPoint(part.sparkAt))
                spark=map.Draw(part.spark,ValleyManifest.Point(part.sparkAt),map.transform,"Ignition spark");
            if(ValleyMapInteractions.HasPoint(part.flowAt))
                stream=map.Draw(part.flow,ValleyManifest.Point(part.flowAt),map.transform,"Running faucet");
            if(flame) flame.SetActive(enabledState);
            if(spark) spark.SetActive(false);
            if(stream) stream.SetActive(enabledState);
        }

        public bool Use()
        {
            if (!CanUse || IsLocked) return false;
            if (kind=="carLock")
            {
                if(vehicleDoors==null) return false;
                foreach(var door in vehicleDoors)
                {
                    door.locked=false;
                    foreach(var tab in door.GetComponentsInChildren<ValleyFixture>(true))
                        if(tab.kind=="carLock") tab.opened=true;
                }
            }
            else if (kind=="carHandle" && relatedDoor) relatedDoor.opened=!relatedDoor.opened;
            else if (kind=="burner")
            {
                if(enabledState) {enabledState=false; Igniting=false;}
                else
                {
                    Igniting=true; ignitionTime=nextSpark=0;
                    lightAt=Random.Range(.25f,.38f);
                }
            }
            else if (kind is "light" or "faucet" or "valve") enabledState=!enabledState;
            else opened=!opened;
            return true;
        }

        public void Release()
        {
            if(!Igniting) return;
            Igniting=false;
            var stable=Mathf.Pow(Mathf.SmoothStep(0,1,Mathf.InverseLerp(lightAt,2.65f,ignitionTime)),1.6f);
            if(!gasValve || !gasValve.enabledState || Random.value>Mathf.Lerp(.08f,1,stable))
                enabledState=false;
        }

        internal bool NeedsMotion => motionDriver || kind is "burner" or "valve" or "light" or "faucet" or "carTire" or "tube"
            || Mathf.Abs(swing)+Mathf.Abs(pitch)+Mathf.Abs(roll)+travel.sqrMagnitude >= .0001f;

        internal void AnimateFixture(float dt)
        {
            if(wheelDrop>0||leaking)UpdateFlexibleProps(dt);
            if(kind=="burner")
            {
                var gas=gasValve && gasValve.enabledState;
                if(!gas) enabledState=false;
                if(Igniting)
                {
                    ignitionTime+=dt;
                    if(ignitionTime>=nextSpark)
                    {
                        var point=spark ? spark.transform.position : transform.position;
                        effects?.Cue("stove-click",point,.66f);
                        clickUntil=Time.time+.036f;
                        nextSpark=ignitionTime+Random.Range(.105f,.151f);
                    }
                    if(gas && !enabledState && ignitionTime>=lightAt)
                    {
                        enabledState=true;
                        effects?.Cue("stove-light",flame ? flame.transform.position : transform.position,.68f);
                    }
                }
                if(flame)
                {
                    if(flame.activeSelf!=enabledState)flame.SetActive(enabledState);
                    if(enabledState) flame.transform.localScale=new Vector3(1,1+.14f*Mathf.Sin(Time.time*31),1);
                }
                if(spark){
                    bool visible=Igniting&&Time.time<clickUntil;
                    if(spark.activeSelf!=visible)spark.SetActive(visible);
                }
            }
            if(kind is "burner" or "valve" or "faucet" or "light")
            {
                var amount=Mathf.MoveTowards(appliedControl,enabledState || Igniting ? 1 : 0,dt*8.5f);
                if(amount!=appliedControl)
                {
                    appliedControl=amount;
                    transform.localRotation=closedRotation*Quaternion.Euler(kind=="light" ? amount*14 : 0,
                        kind=="faucet" ? amount*36 : 0,kind is "valve" or "burner" ? -amount*74 : 0);
                }
                if(stream)
                {
                    if(stream.activeSelf!=enabledState)stream.SetActive(enabledState);
                    if(enabledState && !water)
                        water=effects.Pipe("tap-water",stream.transform.position,stream.transform,.63f);
                }
            }
            if((!CanUse && !motionDriver) || Mathf.Abs(swing)+Mathf.Abs(pitch)+Mathf.Abs(roll)+travel.sqrMagnitude < .0001f) return;
            float target = motionDriver ? motionDriver.opening : opened ? 1 : 0;
            if(opening == target) return;
            distantShell?.Retire();
            var lastOpening=opening;
            var lastPosition=transform.localPosition;
            var lastRotation=transform.localRotation;
            opening = motionDriver ? target : Mathf.MoveTowards(opening,target,dt*2.45f);
            var fraction=motionRange?.Length==2 ? Mathf.InverseLerp(motionRange[0],motionRange[1],opening) : opening;
            var ease = fraction*fraction*(3-2*fraction);
            transform.localPosition = closedAt + closedRotation*(travel*ease);
            transform.localRotation = closedRotation*Quaternion.Euler(pitch*ease,swing*ease,roll*ease);
            if((kind is "door" or "carDoor") && BlocksOperator())
            {
                opening=lastOpening;
                transform.SetLocalPositionAndRotation(lastPosition,lastRotation);
            }
            // Trigger only after the obstruction check accepts an actual hinge/slider step.
            if(kind=="carDoor"&&opening!=lastOpening&&effects&&effects.Operator&&effects.Operator.sound){
                if(lastOpening==0)effects.Operator.sound.DoorCue(transform.position,true,travel.sqrMagnitude>.1f);
                if(opening==0)effects.Operator.sound.DoorCue(transform.position,false);
            }
        }

        bool BlocksOperator()
        {
            // World.Start may install the study panels before Player.Start binds facilities.
            if(!effects && kind=="door")effects=GetComponentInParent<ValleyMapInteractions>();
            if(!effects || !effects.Operator) return false;
            var player=effects.Operator.GetComponent<CharacterController>();
            if(!player.enabled || (transform.position-player.transform.position).sqrMagnitude>9) return false;
            foreach(var hit in hitboxes)
                if(hit is BoxCollider && !hit.isTrigger && hit.enabled && Physics.ComputePenetration(hit,
                    hit.transform.position,hit.transform.rotation,player,player.transform.position,player.transform.rotation,
                    out _,out var distance) && distance>.015f) return true;
            return false;
        }

        internal void Shutdown()
        {
            enabledState=false;
            Igniting=false;
            failed=true;
            if(flame) flame.SetActive(false);
        }

        public void ToyImpact(float impulse) => ToyImpact(impulse,transform.position,Vector3.zero);

        // Fixed sanitary fixtures only. Keep local damage per instance, never on a shared material.
        static readonly int chipA=Shader.PropertyToID("_GlazeImpactA"),chipB=Shader.PropertyToID("_GlazeImpactB");
        static MaterialPropertyBlock glazeBlock;
        float glazeLoss;
        void ChipGlaze(Vector3 at,float damage)
        {
            glazeBlock??=new MaterialPropertyBlock();
            foreach(var part in GetComponentsInChildren<MeshRenderer>())
            {
                if(part.GetComponentInParent<ValleyFixture>()!=this)continue;
                part.GetPropertyBlock(glazeBlock);
                var a=glazeBlock.GetVector(chipA);
                var b=glazeBlock.GetVector(chipB);
                // Give returning strikes the original fracture centre. Moving the
                // centre per hit made the old crack vanish or crawl on the bowl.
                float da=a.w>0?((Vector3)a-at).sqrMagnitude:float.PositiveInfinity;
                float db=b.w>0?((Vector3)b-at).sqrMagnitude:float.PositiveInfinity;
                var mark=new Vector4(at.x,at.y,at.z,.093f+.15f*damage);
                if(Mathf.Min(da,db)<.005f){
                    if(db<da)(a,b)=(b,a);
                    mark=new Vector4(a.x,a.y,a.z,Mathf.Max(a.w,mark.w));
                }else b=a;
                glazeBlock.SetVector(chipB,b);
                glazeBlock.SetVector(chipA,mark);
                part.SetPropertyBlock(glazeBlock);
            }
        }

        internal void ToyImpact(float impulse,Vector3 at,Vector3 direction)
        {
            if(Broken) return;
            if(kind=="tank")
            {
                if(impulse>.08f && ++tankHits==4) effects?.Burst(this);
            }
            if(kind=="carLid" && impulse>.60f)
            {
                durability-=impulse;
                if(durability<=0) locked=false;
            }
            if(kind is "carLid" or "carBody" or "carDoor" && impulse>.17f) Dent(at,direction,impulse);
            if(kind=="carTire" && wheelDrop==0 && durability>0)
            {
                durability-=impulse;
                if(durability<=0)
                {
                    wheelDrop=1;
                    effects?.Cue("tire",at,.85f);
                }
            }
            if(kind=="tube" && impulse>=1.3f && !leaking)
            {
                leaking=true;
                effects?.Cue("vinyl-vent",at,.67f);
            }
            if(kind is "glass" or "ceramic" or "carLens" || portable && Fragile)
            {
                if(!Fragile && durability<=0) return;
                if(portable && durability<=0) durability=recordedHealth>0 ? recordedHealth : .72f;
                durability-=impulse;
                if(kind=="ceramic"&&durability>0&&effects&&impulse>.025f){
                    glazeLoss+=impulse;
                    float damage=Mathf.Clamp01(glazeLoss/(durability+glazeLoss));
                    if(Recipe!=null&&ValleyMapInteractions.HasPoint(Recipe.leakAt)){
                        at=effects.ShellImpact(this,at,direction);
                        ChipGlaze(at,damage);
                    }
                    effects.Chips(at,-direction,true,damage);
                    effects.Cue("ceramic",at,Mathf.Clamp(impulse*.45f,.18f,.58f));
                }
                if(durability<=0) {Break(at);return;}
            }
            if(kind is "table" or "chair" or "desk" or "rack")
            {
                var push=direction.sqrMagnitude>.01f ? direction : transform.forward;
                if(kind is "table" or "chair")Nudge(push*impulse,at,impulse*.4f);
                if(kind!="chair")
                {
                    hitCooldown+=impulse;
                    if(hitCooldown>6.2f)
                    {
                        if(effects) effects.BreakFurniture(this,at,push);
                        else Disable();
                    }
                }
            }
            else if(portable && !installed && impulse>.21f)
                Nudge((direction.sqrMagnitude>.01f ? direction : transform.forward)*Mathf.Min(2.15f,impulse*.82f),
                    at,Mathf.Min(.44f,impulse*.32f));
        }

        bool Fragile => fragile || kind is "cup" or "bowl" or "plate" or "tumbler" or "pitcher" or "jar" or "carLens";

        internal void Break(Vector3 at,bool sound=true,bool fragments=true)
        {
            if(Broken) return;
            effects?.Shatter(this,at,sound,fragments);
            Disable();
        }

        internal void Disable()
        {
            if(kind is "woodStair" or "woodFloor")return;
            distantShell?.Retire();
            ReleaseContents(Vector3.down*.26f);
            Detach();
            Broken=true;
            gameObject.SetActive(false);
        }

        void Dent(Vector3 at,Vector3 direction,float impulse)
        {
            var damage=GetComponent<ValleyVehicleDamage>();
            if(!damage) damage=gameObject.AddComponent<ValleyVehicleDamage>();
            damage.Apply(at,direction,impulse);
            foreach(var support in vehicleInterior)
            {
                if(!support || support==this || support.Broken) continue;
                bool nearby=false;
                if(support.interiorSurfaces==null)support.BindInteriorSurfaces();
                foreach(var render in support.interiorSurfaces)
                    if(render&&render.gameObject.activeInHierarchy&&render.bounds.SqrDistance(at)<.65f*.65f) {nearby=true;break;}
                if(!nearby) continue;
                var inside=support.GetComponent<ValleyVehicleDamage>();
                if(!inside) inside=support.gameObject.AddComponent<ValleyVehicleDamage>();
                inside.Apply(at,direction,impulse);
            }
        }

        internal void Nudge(Vector3 force,Vector3 at,float lift)
        {
            if(IsCarried || Broken || occupied || !portable || installed || force.sqrMagnitude<.03f) return;
            Detach();
            ReleaseContents(force*.74f);
            if(body==null) body=gameObject.AddComponent<Rigidbody>();
            body.mass=Mathf.Clamp(mass,.12f,32);
            body.isKinematic=false;
            if(!pushed)
            {
                body.linearDamping=.49f;
                body.angularDamping=1.32f;
                body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                pushed=true;
            }
            body.AddForceAtPosition(force+Vector3.up*lift,at,ForceMode.VelocityChange);
        }

        void OnCollisionEnter(Collision collision)
        {
            using var frameTimer=new FieldTrace.Measurement("Fixture.OnCollisionEnter");
            using var elapsedContact=new FieldTrace.Measurement("ValleyFixture.contact");
            if(!body || body.isKinematic || collision.contactCount==0) return;
            ThrownContact(collision);
            var hit=collision.GetContact(0);
            var speed=collision.relativeVelocity.magnitude;
            var struck=collision.collider.GetComponentInParent<ValleyFixture>();
            if(struck && struck!=this && speed>2.6f && struck.kind is "carBody" or "carDoor" or "carLid" or "glass")
                struck.ToyImpact(Mathf.Min(2.2f,speed*.12f*Mathf.Sqrt(Mathf.Clamp(mass,.2f,8))),hit.point,-hit.normal);
            if(Fragile && speed>2.9f) ToyImpact(speed*.28f,hit.point,Vector3.zero);
            if(Broken) return;
            if(speed<1.55f && hit.normal.y>.63f)
            {
                var stand=collision.collider.GetComponentInParent<ValleyFixture>();
                if(stand && stand.TrySurface(this,hit.point,out var resting))
                {
                    SetDown(resting,stand);
                    return;
                }
            }
            if(speed>.74f && effects && Time.time>=contactAt)
            {
                contactAt=Time.time+.10f;
                effects.Contact(hit.point,hit.normal,-collision.relativeVelocity.normalized,ImpactMaterial,
                    Mathf.Min(1,speed*.17f),true);
            }
        }

        public void Pickup()
        {
            ReleaseContents(Vector3.down*.12f);
            Detach();
            RaiseGuard();IsCarried=true;
            transform.SetParent(null,true);
            if (body != null) body.isKinematic=true;
            foreach (var hit in hitboxes) hit.enabled=false;
        }

        public void SetDown(Vector3 at,ValleyFixture resting=null)
        {
            transform.position=at;
            if(guard)guard.enabled=false;
            IsCarried=false;
            if(body) body.isKinematic=true;
            foreach (var hit in hitboxes) hit.enabled=true;
            if(resting) Attach(resting);
            previousPosition=at;
        }

        public void Toss(Vector3 velocity)
        {
            Detach();
            ReleaseContents(velocity*.62f);
            SetDown(transform.position);
            if (body == null) body=gameObject.AddComponent<Rigidbody>();
            body.mass=Mathf.Clamp(mass,.12f,32f);
            body.isKinematic=false;
            body.linearVelocity=velocity;
            body.angularVelocity=transform.right*2.3f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
        }
    }
}
