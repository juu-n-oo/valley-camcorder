"use strict";
(()=>{
const V=Valley,N=V.Najin.prototype,render=N.render,records=new WeakMap();
// Hardware sampling reduced pose work without establishing an FPS gain. Keep reuse opt-in.
const api={enabled:false,epoch:0,stats:{calls:0,renders:0,hits:0},begin(){this.epoch++;},reset(){this.stats={calls:0,renders:0,hits:0};}};
function signature(a,p,b){const values=[a.age,a.thirdPerson,a.reviewGesture,a.reviewExpression,a.actionGesture,a.actionUntil,a.weaponArms,a.weaponKind05,a.weaponAim05,a.weaponBusy07,a.weaponDoorUse07,a.duck,a.prone,a.seat,a.speed,a.phase,p.x,p.feet,p.z,p.yaw,p.pitch,p.vx,p.vy,p.vz,p.grounded,p.ground,p.eyeHeight,p.ownsLauncher,p.holstered,p.prone,p.health,p.wet,b?.sim?.time];for(const side of[-1,1]){const w=a.weaponWrists?.[side],m=a.weaponFrames06?.[side];values.push(w?Array.from(w).join(","):"-",m?Array.from(m).join(","):"-");}values.push(a.pistolGripFrame08?Array.from(a.pistolGripFrame08).join(","):"-");return values.join("|");}
N.render=function(p,b,fall){api.stats.calls++;if(!api.enabled||!api.epoch||fall||b?.riding||b?.ragdoll?.canonical&&!b.ragdoll.done||p.swim.active||this.__waterRootActive06||b?.water06?.active){api.stats.renders++;return render.call(this,p,b,fall);}const key=signature(this,p,b),saved=records.get(this);if(saved&&saved.epoch===api.epoch&&saved.key===key&&saved.world===b?.world&&saved.player===p){api.stats.hits++;return saved.parts;}api.stats.renders++;const parts=render.call(this,p,b,fall);records.set(this,{epoch:api.epoch,key:signature(this,p,b),world:b?.world,player:p,parts});return parts;};
V.renderCache08=api;
})();
