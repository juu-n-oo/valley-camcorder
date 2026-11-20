const assert=require("node:assert/strict");
const fs=require("node:fs"),path=require("node:path"),vm=require("node:vm"),crypto=require("node:crypto");
const{test}=require("node:test");
const root=path.resolve(__dirname,".."),ctx=vm.createContext({atob});
for(const file of ["render","blender-models","marble-models","blender-assets","weapon-hands","launcher","rifle","marbles","spiral"])
 vm.runInContext(fs.readFileSync(path.join(root,file+".js"),"utf8"),ctx,{filename:file+".js"});
const V=vm.runInContext("Valley",ctx),renderer={mesh:(shape,material,tint,uv,skin)=>({shape,material,skin})};
const toy=V.launcher.build(renderer);toy.rifle=V.rifle.build(renderer);toy.spiral=V.spiral.build(renderer);
const hash=p=>crypto.createHash("sha256").update(fs.readFileSync(path.join(root,p))).digest("hex");

test("weapon hands use the approved female source while bicycle support remains independent",()=>{
 assert.ok(toy.weaponSupport.female);
 assert.ok(!toy.support.female);
 const skin=V.blenderAssets.get("female_support_hand");
 assert.equal(skin.jointCount,16);
 assert.equal(skin.source.file,"blender/female-first-person-hands.blend");
 assert.ok(skin.source.preserved.includes("five"));
 assert.equal(hash("blender/female-weapon-hand-right.fbx"),hash("unity/Assets/Valley/Resources/ValleyHands/female-weapon-hand-right.fbx"));
 assert.equal(skin.source.approvedRig,"blender/female-first-person-hands.blend");
});
test("pinch pads meet opposite sides and the middle finger supports an upright miniature",()=>{
 const car=V.transform([.17,.09,-.25]),hand=toy.weaponSupport,pose=V.weaponHands.pinchPose(V.transform([0,0,0]),car,hand);
 const targets=V.weaponHands.carTargets(car),out=[];
 const solved=V.weaponHands.reach(out,hand,pose,.44,{side:-1,pinch:.72,targets});
 for(const i of [0,1,4])assert.ok(Math.hypot(...V.minus(solved.pads[i],targets[i]))<.005,"digit "+i);
 assert.ok(out.every(p=>p.palette.length===256&&p.palette.every(Number.isFinite)));
});
test("every rifle loading sample keeps all miniature wheels below their roofs",()=>{
 const still={amount:0,power:0,phase:0};let frames=0;
 for(const phase of ["gather","insert"])for(let time=0;time<=(phase==="insert"?V.rifle.reload.insertEnd:V.rifle.reload.gatherEnd);time+=1/60){
   const change={phase,time,slot:0,beltLoading:true,batch:[0],next:0,
      hand:V.rifle.service({phase:"open",time:V.rifle.reload.openEnd}).hand};
   const matrix=V.rifle.pose(0,0,0,0,{slide:0,lift:0,twist:0},change,0,still,4/3,null,null);
   const model=V.rifle.assemble(toy,matrix,{cars:[],belt:0},null,change,still,null);
   for(const part of model.opaque.filter(p=>toy.cars.includes(p.mesh))){
     assert.ok(part.matrix[5]>.94,"car up vector during "+phase+" at "+time);frames++;
   }
 }
 assert.ok(frames>90);
});
test("Rifle and pistol retain photo-based miniature silhouettes while the SMG has glass marbles",()=>{
 const silhouettes=new Set();
 for(let i=0;i<6;i++){
   const asset=V.blenderAssets.get("minicar_"+i);silhouettes.add(asset.source.silhouette);
   assert.ok(asset.source.features.includes("open wheel arches"));
   assert.equal(asset.anchors.upright[1],1);
   assert.ok(asset.dimensions.length>.07&&asset.dimensions.length<.08);
   assert.notEqual(toy.cars[i],toy.spiral.marbles[i].core);
   assert.equal(toy.spiral.marbles[i].shell.material,53);
 }
 assert.equal(silhouettes.size,6);
});
test("death rewind uses the unmodified original recording in both runtimes",()=>{
 const info=JSON.parse(fs.readFileSync(path.join(root,"blender/camcorder-rewind-source.json"),"utf8"));
 const expected="b9f34a6792623af42d2e936bfb29dab7c783c4c1bca90031b09edbdcb15f8aaa";
 assert.equal(hash("assets/audio/camcorder-rewind.mp3"),expected);
 assert.equal(hash("unity/Assets/Valley/Resources/ValleyRecorded/camcorder-rewind.mp3"),expected);
 assert.ok(JSON.stringify(info).includes(expected));
});
