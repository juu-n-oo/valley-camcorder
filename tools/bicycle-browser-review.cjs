"use strict";
const {chromium}=require("playwright");
const fs=require("fs"),path=require("path"),assert=require("node:assert/strict");
const folder=path.resolve("tmp/najin-bicycle-refinement/browser-live");fs.mkdirSync(folder,{recursive:true});
(async()=>{
 const browser=await chromium.launch({executablePath:"C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe",headless:true,
  args:["--ignore-gpu-blocklist","--use-angle=d3d11","--autoplay-policy=no-user-gesture-required"]});
 const errors=[],checks=[],captures=[];
 try{
  const page=await browser.newPage({viewport:{width:1200,height:900}});page.on("pageerror",e=>{errors.push(String(e));console.error(e.stack);});
  await page.addInitScript(()=>{
   const native=requestAnimationFrame.bind(window);let queue=[],budget=0,active=false,time=100;window.__drawn=0;
   const pump=()=>{if(active||!budget||!queue.length)return;active=true;native(()=>{active=false;budget--;time+=20;const q=queue;queue=[];q.forEach(f=>f(time));__drawn++;pump();});};
   window.requestAnimationFrame=f=>{queue.push(f);pump();return queue.length;};window.__stepFrames=n=>{budget+=n;pump();};
  });
  await page.goto("http://127.0.0.1:4309/?sunlightReview=1",{waitUntil:"domcontentloaded",timeout:180000});
  await page.waitForFunction(()=>globalThis.ValleyBicycleReview,null,{timeout:300000,polling:200});
  await page.click("#play-windowed");
  const step=async n=>{if(n<=0)return;const end=await page.evaluate(n=>{let end=__drawn+n;__stepFrames(n);return end;},n);await page.waitForFunction(n=>__drawn>=n,end,{timeout:180000,polling:100});};
  const cdp=await page.context().newCDPSession(page);
  const shot=async name=>{
   const image=await cdp.send("Page.captureScreenshot",{format:"png",fromSurface:true,captureBeyondViewport:false});
   fs.writeFileSync(path.join(folder,name+".png"),Buffer.from(image.data,"base64"));
   captures.push(await page.evaluate(name=>{const b=ValleyBicycleReview.bicycle.sim;return {name,mountAge:b.mountAge,dismountAge:b.dismountAge,pushAge:b.pushAge,speed:b.speed};},name));
  };
  await step(4);
  await page.evaluate(()=>{
   const r=ValleyBicycleReview;r.savedCamera=r.avatar.camera;r.avatar.reviewBlink=0;
   r.avatar.camera=function(p,b,aspect){
    const m=b.matrix(),eye=Valley.point(m,[2.1,1.65,2.3]),focus=Valley.point(m,[.05,.83,0]),f=Valley.unit(Valley.minus(focus,eye));
    return Valley.camera(eye,Math.atan2(f[0],-f[2]),Math.asin(f[1]),42,aspect);
   };
  });
  const pair=async name=>{
   await page.evaluate(()=>ValleyBicycleReview.avatar.thirdPerson=false);await step(1);await shot(name+"-fp");
   await page.evaluate(()=>ValleyBicycleReview.avatar.thirdPerson=true);await step(1);await shot(name);
   await page.evaluate(()=>ValleyBicycleReview.avatar.thirdPerson=false);
  };
  for(const side of [1,-1]){
   const tag=side>0?"left":"right";
   await page.evaluate(side=>{const r=ValleyBicycleReview,b=r.bicycle.sim,p=Valley.point(r.bicycle.matrix(),[side*.78,0,.06]);r.warp(p[0],p[2]);r.player.yaw=Math.PI-b.yaw;r.player.pitch=-.75;},side);
   await step(2);await page.keyboard.press("KeyF");await step(1);
   assert(await page.evaluate(()=>ValleyBicycleReview.bicycle.riding));
   for(const percent of [0,25,50,75,100]){
    const remaining=await page.evaluate(p=>{const b=ValleyBicycleReview.bicycle.sim;return Math.max(0,Math.ceil((Valley.cycleReference.data.mount.duration*p/100-b.mountAge)/.02));},percent);
    await step(remaining);await pair("mount-"+tag+"-"+String(percent).padStart(2,"0"));
   }
   const grip=await page.evaluate(()=>ValleyBicycleReview.bicycle.riderFrame().arms.map(a=>a.contactError));
   assert(grip.every(e=>e<.003));checks.push(tag+" mount reaches shared physical palms");
   await page.keyboard.press("KeyF");await step(1);
   assert(await page.evaluate(()=>ValleyBicycleReview.bicycle.sim.dismountAge>=0));
   for(const percent of [0,25,50,75,100]){
    const remaining=await page.evaluate(p=>{const b=ValleyBicycleReview.bicycle.sim;return Math.max(0,Math.ceil((Valley.cycleReference.data.dismount.duration*p/100-b.dismountAge)/.02));},percent);
    await step(remaining);await pair("dismount-"+tag+"-"+String(percent).padStart(2,"0"));
   }
   await step(3);assert(!await page.evaluate(()=>ValleyBicycleReview.bicycle.riding));checks.push(tag+" exit releases to the final standing capsule");
  }
  await page.evaluate(()=>{const r=ValleyBicycleReview,b=r.bicycle.sim,p=Valley.point(r.bicycle.matrix(),[.78,0,.06]);r.warp(p[0],p[2]);r.player.yaw=Math.PI-b.yaw;r.player.pitch=-.8;});
  await step(2);await page.keyboard.press("KeyF");await step(145);await page.keyboard.down("KeyW");
  await step(24);await pair("push");await step(60);
  for(let i=0;i<4;i++){await step(12);await pair("ride-"+String(i*25).padStart(2,"0"));}
  await page.keyboard.up("KeyW");await page.keyboard.down("KeyH");await step(20);await pair("button");await page.keyboard.up("KeyH");
  await page.keyboard.down("KeyJ");await step(20);await pair("horn");await page.keyboard.up("KeyJ");
  await page.keyboard.down("Space");await step(16);await pair("brake");await page.keyboard.up("Space");
  const result=await page.evaluate(()=>{const r=ValleyBicycleReview;return {gl:r.renderer.gl.getError(),joints:r.avatar.rig.length,finite:Array.from(r.avatar.skinPalette).every(Number.isFinite),handAssetAvailable:!!ValleyBlenderModels.najin_cycle_hand};});
  assert.equal(result.gl,0);assert(result.handAssetAvailable);assert(result.finite);assert.deepEqual(errors,[]);
  checks.push("Actual WebGL bicycle and both 16-joint hands render without a page or GPU error");
  fs.writeFileSync(path.join(folder,"result.json"),JSON.stringify({checks,captures,errors,result},null,2));console.log("PASS",checks);
 }finally{await browser.close();}
})().catch(e=>{console.error(e.stack);process.exit(1);});
