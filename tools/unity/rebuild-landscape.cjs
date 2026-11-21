"use strict";
const fs=require("node:fs"),path=require("node:path"),cp=require("node:child_process");
const root=path.resolve(__dirname,"../.."),project=path.join(root,"unity");
const args=process.argv.slice(2),starex=args.includes("--starex-review"),smoke=starex||args.includes("--smoke"),outputFlag=args.indexOf("--output");
const output=path.resolve(outputFlag>=0?args[outputFlag+1]:path.join(root,"tmp/landscape-rebuild"));
const scene=path.join(project,"Assets/Valley/Scenes/HwayangValley.unity");
const sceneDir=path.dirname(scene),transfer=path.join(output,"scene-transfer.json");
const version=fs.readFileSync(path.join(project,"ProjectSettings/ProjectVersion.txt"),"utf8").match(/m_EditorVersion:\s*(\S+)/)?.[1];
const editor=process.env.VALLEY_UNITY||"C:/Program Files/Unity/Hub/Editor/"+version+"/Editor/Unity.com";
const same=(a,b)=>path.resolve(a).toLowerCase()===path.resolve(b).toLowerCase();
async function main(){
 if(!fs.existsSync(editor))throw Error("Unity editor not found; set VALLEY_UNITY to the installed editor.");
 fs.mkdirSync(output,{recursive:true});
 for(const file of [transfer,path.join(output,"result.txt")])if(fs.existsSync(file))fs.unlinkSync(file);
 const meta=fs.existsSync(scene+".meta")?fs.readFileSync(scene+".meta"):null;
 const options=["-batchmode","-job-worker-count","5","-screen-width","1200","-screen-height","900","-projectPath",project,
  "-executeMethod","ValleyCamcorder.Editor.ValleySceneBuilder."+(smoke?"RebuildLandscapeAndPlaySmoke":"CreateLandscape"),
  "--valley-scene-transfer",transfer,"-logFile",path.join(output,"unity.log")];
 if(process.platform==="win32")options.push("-force-d3d11");
 if(smoke)options.push(starex?"--valley-starex-review":"--valley-landscape-smoke",output);else options.push("-quit");
 console.log("Rebuilding the reference landscape; log: "+path.join(output,"unity.log"));
 const status=await new Promise((resolve,reject)=>{
  const child=cp.spawn(editor,options,{cwd:project,windowsHide:true,stdio:["ignore","inherit","inherit"]});
  child.once("error",reject);child.once("exit",code=>resolve(code));
 });
 if(status!==0)throw Error("Unity landscape verification failed ("+status+"); see "+path.join(output,"unity.log"));
 const data=JSON.parse(fs.readFileSync(transfer,"utf8").replace(/^\uFEFF/,""));
 const staged=path.resolve(data.staged),destination=path.resolve(data.destination);
 if(!same(destination,scene)||!same(path.dirname(staged),sceneDir)||!/^Landscape rebuild [a-f0-9]{32}\.unity$/.test(path.basename(staged)))
  throw Error("Unexpected scene transfer paths; the original scene was preserved.");
 const bytes=fs.readFileSync(staged);
 if(!bytes.subarray(0,10).toString().startsWith("%YAML 1.1"))throw Error("Invalid generated scene.");
 let copied=false;
 for(let attempt=0;attempt<12&&!copied;attempt++){
  try{
   try{fs.copyFileSync(staged,scene);}
   catch(error){if(!["UNKNOWN","EBUSY","EPERM","EINVAL"].includes(error.code))throw error;fs.writeFileSync(scene,bytes);}
   copied=true;
  }
  catch(error){if(attempt===11)throw error;await new Promise(resolve=>setTimeout(resolve,500));}
 }
 if(!fs.readFileSync(scene).equals(bytes))throw Error("Scene copy verification failed.");
 if(meta&&!fs.readFileSync(scene+".meta").equals(meta))throw Error("The existing scene GUID changed.");
 for(const file of [staged,staged+".meta"])if(fs.existsSync(file))fs.unlinkSync(file);
 console.log("LANDSCAPE_UPDATED "+scene+(smoke?" (live verification passed)":""));
}
main().catch(error=>{console.error(error.stack);process.exitCode=1;});
