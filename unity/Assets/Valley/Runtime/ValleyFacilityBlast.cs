using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyMapInteractions
    {
        // A single pressure wave can touch all 24 bars of a fence. Pick its
        // strongest visible contact before any window or wall is removed.
        // The workspace belongs to the detonation, including chained blasts.
        struct FacilityImpact
        {
            internal Collider contact;
            internal ValleyFixture fixture;
            internal ValleyYardItem yard;
            internal Vector3 point;
            internal float exposure;
            internal bool pane;
        }
        sealed class PressureField
        {
            internal readonly Dictionary<Object,FacilityImpact> items=new(32);
            internal RaycastHit[] screens=new RaycastHit[12];
            internal int rays,blocked;
            internal ValleyFixture originTank;
            internal void Clear(){
                items.Clear();rays=blocked=0;originTank=null;
            }
        }
        struct PressureResult
        {
            internal int rays,blocked,glass,street,interior;
        }
        PressureResult lastPressure;
        readonly PressureField poleScreens=new();

        // Only brittle architectural glazing has an outer pressure band.
        // The original damage radius still bounds people, vehicle impacts,
        // equipment, scenery, debris impulses and every structural opening.
        static float GlazingRadius(float radius,float damage)=>
            radius+Mathf.Min(2.4f,radius*.32f)*Mathf.InverseLerp(28,55,damage);
        static float GlassPressure(float distanceSquared,float extent){
            return 1-Mathf.SmoothStep(0,1,distanceSquared/(extent*extent));
        }

        static bool SameStructure(Collider blocker,Object target){
            if(blocker==target)return true;
            if(target is ValleyYardItem item)
                return blocker.TryGetComponent<ValleyYardContact>(out var link)&&link.item==item;
            if(target is ValleyBay bay)
                return blocker.TryGetComponent<ValleyBay>(out var rail)&&(rail==bay||rail.owner==bay);
            return target is ValleyFixture fixture&&blocker.GetComponentInParent<ValleyFixture>()==fixture;
        }

        // Cast back to the impact. A forward ray can start inside the wall
        // the projectile just hit and then miss the entire wall. Never assume
        // an overflowing or truncated set of hits is unobstructed.
        bool ReceivesPressure(PressureField pulse,Vector3 origin,Vector3 point,Object target){
            var d=origin-point;
            float length=d.magnitude;
            if(length<=.012f)return true;
            pulse.rays++;
            int count;
            while(true){
                count=Physics.RaycastNonAlloc(point,d/length,pulse.screens,length-.006f,
                    player.interactionMask,QueryTriggerInteraction.Ignore);
                if(count<pulse.screens.Length)break;
                if(count>=96){pulse.blocked++;return false;}
                pulse.screens=new RaycastHit[pulse.screens.Length*2];
            }
            for(int i=0;i<count;i++){
                var c=pulse.screens[i].collider;
                if(!c||SameStructure(c,target)||c.GetComponentInParent<ValleyCharacterDemo>()||
                   c.GetComponentInParent<ValleyPlayer>()||c.GetComponentInParent<ValleyBicycle>())continue;
                // A small loose object or a tiny fence rail is not a blast
                // wall. Solid facades, intact doors, floors and walls are.
                if(c is MeshCollider&&c.TryGetComponent<ValleyCitadelWood>(out _))continue;
                if(c.TryGetComponent<ValleyYardContact>(out var yard)&&yard.item&&
                   yard.item.kind is "Fence" or "CycleRack" or "Bollard" or "Banner")continue;
                var prop=c.GetComponentInParent<ValleyFixture>();
                if(prop&&(prop==pulse.originTank||prop.Broken||prop.portable&&prop.small))continue;
                pulse.blocked++;return false;
            }
            return true;
        }

        // Returns true only for the stationary structure path. Cars, held
        // props and dynamically moving bodies keep their original handlers.
        bool FieldContact(PressureField pulse,Collider c,ValleyFixture fixture,Vector3 source,
                          Vector3 near,float falloff,float reach,float damage){
            if(c.attachedRigidbody||falloff<=0&&!fixture&&(!ValleyQuarter.Live||c is not BoxCollider))return false;
            Object owner;
            ValleyYardItem yard=null;
            bool pane=false;
            if(c is MeshCollider&&c.TryGetComponent<ValleyCitadelWood>(out _))owner=c;
            else if(ValleyQuarter.Live&&c is BoxCollider&&c.TryGetComponent<ValleyYardContact>(out var hit)){
                yard=hit.item;
                if(!yard||yard.Load>=yard.toughness)return true;
                owner=yard;pane=yard.bank=="glass";
            }else if(fixture){
                if(fixture.IsCarried||fixture.Broken)return false;
                pane=fixture.kind=="glass"&&buildingPanes.Contains(fixture);
                if(!pane&&!fixture.portable&&fixture.kind is not ("wallPanel" or "detail" or "ceramic" or "serviceFittings"
                    or "door" or "chair" or "table" or "desk" or "rack" or "fridge" or "light" or "monitor" or "burner"))return false;
                if(c.GetComponentInParent<ValleyVehicleDamage>()||c.GetComponentInParent<ValleyBicyclePart>()||
                   c.GetComponent<ValleyFabric>())return false;
                owner=fixture;
            }else if(c is BoxCollider&&c.TryGetComponent<ValleyBay>(out var bay)){
                if(bay.Free)return true;
                owner=bay.owner?bay.owner:bay;
            }else if(c is BoxCollider&&falloff>0&&SceneryContact(c)){
                owner=c;
            }else return false;

            float exposure=pane?GlassPressure((near-source).sqrMagnitude,reach):falloff;
            if(exposure<=0||damage*exposure<.26f)return true;
            pulse.items.TryGetValue(owner,out var prior);
            if(prior.exposure>=exposure)return true;
            if(!ReceivesPressure(pulse,source,near,owner)){
                // The near edge of a pane may sit just inside a reveal. Its
                // centre must itself be exposed and inside the glass band.
                if(!pane)return true;
                near=c.bounds.center;
                exposure=GlassPressure((near-source).sqrMagnitude,reach);
                if(exposure<=prior.exposure||damage*exposure<.26f||!ReceivesPressure(pulse,source,near,owner))return true;
            }
            pulse.items[owner]=new FacilityImpact{contact=c,fixture=fixture,yard=yard,
                point=near,exposure=exposure,pane=pane};
            return true;
        }

        // Fixed tanks have site-specific wall breaches, doors and power
        // effects. Sample exposed panes with the walls still standing.
        // Non-architectural props retain the site's existing recipe.
        void TankPanes(BlastQuery query,ValleyFixture tank,Vector3 at,float radius,float reach){
            query.pressure.originTank=tank;
            for(int i=0;i<query.count;i++){
                var c=query.contacts[i];
                if(!c||!c.enabled||c.attachedRigidbody)continue;
                var pane=c.GetComponentInParent<ValleyFixture>();
                if(!pane||pane.Broken||pane.IsCarried||!buildingPanes.Contains(pane))continue;
                var point=c is MeshCollider body&&!body.convex?c.bounds.ClosestPoint(at):c.ClosestPoint(at);
                if(FieldContact(query.pressure,c,pane,at,point,1,reach,69))query.checkedPanes.Add(pane);
            }
            DeliverPressure(query,at,radius,69,9);
            if(BattleRules.Has("--report-audit"))
                Debug.Log($"TANK PRESSURE checked={query.checkedPanes.Count} glass={lastPressure.glass} blocked={lastPressure.blocked} rays={lastPressure.rays}");
        }

        void DeliverPressure(BlastQuery query,Vector3 at,float radius,float damage,float knockback){
            var field=query.pressure;
            var result=new PressureResult{rays=field.rays,blocked=field.blocked};
            // A door or booth can own several panes. Fracture exposed panes
            // before a frame's collapse disables its child renderers.
            for(int phase=0;phase<2;phase++)
            foreach(var entry in field.items){
                var hit=entry.Value;
                if(hit.pane!=(phase==0)||!hit.contact||!hit.contact.enabled||!hit.contact.gameObject.activeInHierarchy)continue;
                var direction=(hit.point-at+Vector3.up*.30f).normalized;
                if(hit.pane)result.glass++;
                if(hit.yard){
                    if(!hit.pane)result.street++;
                    hit.yard.Strike(this,hit.point,direction,damage*hit.exposure/17f,true);
                    continue;
                }
                if(hit.contact is MeshCollider&&hit.contact.TryGetComponent<ValleyCitadelWood>(out _)){
                    result.street++;
                    BreachImpact(hit.contact,hit.point,direction,damage*hit.exposure/17f,radius);
                    continue;
                }
                if(hit.fixture&&!query.broken.Add(hit.fixture))continue;
                if(!hit.pane)result.interior++;
                // Keep the existing static-debris time slice and fragment cap.
                bool chips=hit.fixture&&hit.fixture.kind is ("glass" or "ceramic" or "light" or "monitor" or "burner")
                    &&query.ReserveChips();
                blastDebris.Enqueue((hit.contact,hit.fixture,hit.point,direction,at,radius,
                    damage,hit.exposure,knockback,chips));
            }
            lastPressure=result;
        }

        bool ApplyFixturePressure(ValleyFixture f,Collider hit,Vector3 point,Vector3 direction,float energy,bool fragments){
            if(f.kind=="glass"&&buildingPanes.Contains(f)){
                if(energy<.6f){
                    structuralHits.TryGetValue(f,out float prior);
                    if(prior+energy<.6f){
                        structuralHits[f]=prior+energy;
                        if(fragments)Contact(point,-direction,direction,"glass",energy,true);
                        return true;
                    }
                }
                structuralHits.Remove(f);
                bool emitted=fragments&&ScatterPane(point,direction);
                f.Break(point,fragments,fragments&&!emitted);
                return true;
            }
            if(f.kind is "light" or "monitor" or "burner"){
                if(f.HasPower&&energy>=.64f){
                    f.Shutdown();
                    if(fragments)Contact(point,-direction,direction,"metal",Mathf.Min(.85f,energy),true);
                }
                return true;
            }
            return false;
        }
    }
}
