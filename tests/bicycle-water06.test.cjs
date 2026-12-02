"use strict";
const test=require('node:test'),assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs'),{V,ctx,root}=require('./helpers/rev05-fixture.cjs');
vm.runInContext(fs.readFileSync(root+'/bicycle-water06.js','utf8'),ctx,{filename:'bicycle-water06.js'});
const W=V.bicycleWater06;
test('displaced sphere volume changes continuously and monotonically across the surface',()=>{
 let last=-1;for(let d=-.3;d<=.3;d+=.001){const f=W.sphereFraction(d,.2);assert(f>=last-1e-12&&f>=0&&f<=1);last=f;}
 assert.equal(W.sphereFraction(0,.2),.5);assert.equal(W.sphereFraction(-.3,.2),0);assert.equal(W.sphereFraction(.3,.2),1);
});
test('gravity, displacement and quadratic drag settle a buoyant body without a height lock',()=>{
 const b=new W.WaterBody(V.transform([0,-.4,0]),{mass:10,center:[0,0,0],inertia:[1,1,1]}),sample=[{at:[0,0,0],radius:.2,volume:.012,area:.08}];let minimum=0,maximum=-100;
 for(let i=0;i<2400;i++){b.reset();W.applyFluid(b,sample,()=>0,1/120);b.integrate(1/120);minimum=Math.min(minimum,b.position[1]);maximum=Math.max(maximum,b.position[1]);assert(b.position.every(Number.isFinite));}
 assert(b.position[1]>-.15&&b.position[1]<-.04);assert(Math.abs(b.velocity[1])<.02);assert(maximum-minimum>.15,'body was pinned instead of integrated');
});
test('an off-center tow force causes independent translation and rotation with a unit orientation',()=>{
 const b=new W.WaterBody(V.transform([1,-1,2]),{mass:12.8,center:[0,.42,0],inertia:[1,1,1]});
 for(let i=0;i<120;i++){b.force=[0,0,0];b.torque=[0,0,0];b.addForce([8,0,0],[1.2,-.2,2.1]);b.integrate(1/120);}
 assert(Math.abs((b.worldCenter()[0]-1)-.3151041667)<.012);assert(Math.hypot(...b.angular)>.1);assert(Math.abs(Math.hypot(...b.rotation)-1)<1e-10);
 const m=b.matrix();for(const j of [0,4,8])assert(Math.abs(Math.hypot(...m.slice(j,j+3))-1)<1e-6);
});
test('removing the rider keeps the bicycle pose and transfers its center-of-mass velocity',()=>{
 const m=V.transform([3,-1,5],.2,.4,.6),b=new W.WaterBody(m,{mass:40.8,center:[0,.71,-.08],inertia:[5.8,3,4.8],velocity:[.5,.1,.3],angular:[.2,.3,.1]}),before=Array.from(b.matrix()),center=b.worldCenter(),velocity=b.velocity.slice();
 b.setMass(12.8,[0,.42,-.025],[1.15,.65,1]);assert.deepEqual(Array.from(b.matrix()),before);const expected=V.plus(velocity,V.cross(b.angular,V.minus(b.worldCenter(),center)));for(let k=0;k<3;k++)assert(Math.abs(b.velocity[k]-expected[k])<1e-10);
});
