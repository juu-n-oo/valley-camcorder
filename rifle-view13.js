"use strict";
(()=>{
const V=Valley,B=V.weaponStance07,base=B.adjustWeapon;
function amount(a,kind){
 const p=a.player;
 if(kind!=="rifle"||!a.canonical||!p?.ownsLauncher||p.holstered||p.carried||p.swim.active||p.seat||a.bike?.riding||a.weaponRun09?.fall||a.weaponBusy07||a.weaponMoveBlocked10||a.weaponDoorUse07||(V.rifle?.activeShift06??0)>.001||(V.rifle?.lookDown06??0)>.001)return 0;
 return (1-V.smooth(.05,.995,a.weaponAim05??0))*(1-(V.weaponMove10?.carry(a)??0))*(1-(V.weaponRun09?.weight(a)??0));
}
B.adjustWeapon=function(a,m,kind,cam){
 base(a,m,kind,cam);const w=amount(a,kind);a.rifleViewAmount13=w;if(w<1e-6)return;
 // Move the original gun and its authored hand contacts as one frame before native arm fitting.
 const scale=Math.hypot(m[0],m[1],m[2]),palm=V.weaponAnchor05(m,[.044,-.157,.058+.028/scale],1),pivot=V.point(m,palm),rotation=V.transform([0,0,0],-.17*w,-.19*w,0),next=V.multiply(rotation,m);
 next.set(V.plus(V.plus(pivot,V.direction(rotation,V.minus(Array.from(m.slice(12,15)),pivot))),[.065*w,-.12*w,.025*w]),12);m.set(next);
};
V.rifleView13={amount};
})();
