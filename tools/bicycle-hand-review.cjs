"use strict";
const fs=require("fs"),vm=require("vm"),path=require("path"),root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const f of ["render","blender-models","yunmi-models","bicycle-hand-model","blender-assets","bicycle-reference-data","bicycle-reference","bicycle-grip","bicycle-rider"])
 vm.runInContext(fs.readFileSync(path.join(root,f+".js"),"utf8"),ctx,{filename:f});
const V=ctx.Valley,hand=V.blenderAssets.get("najin_cycle_hand").anchors;
const b={mountAge:100,mountSide:1,pushAge:-1,dismountAge:-1,speed:2,crank:.9,motion:{hip:[0,0,0],active:false,standing:0}};
const out={hand,states:[]};
for(const [name,controls]of [["wrap",{}],["brake",{brake:1}],["button",{siren:1}],["horn",{horn:1}]]){
 const frame=V.cycleAnatomy.frame(V.cycleReference.evaluate(b),p=>p,controls);
 out.states.push({name,hands:frame.arms.map(a=>({side:a.side,matrix:Array.from(a.handMatrix),
  palette:Array.from(V.cycleGrip.palette(hand,a.grip,{...controls,side:a.side}).matrices),wrist:a.wrist,reach:a.reachError,palm:a.palmContact,contact:a.contact}))});
}
fs.mkdirSync(path.join(root,"tmp/najin-bicycle-refinement"),{recursive:true});
fs.writeFileSync(path.join(root,"tmp/najin-bicycle-refinement/hand-poses.json"),JSON.stringify(out));
console.log(out.states.map(s=>({state:s.name,reach:s.hands.map(h=>h.reach)})));
