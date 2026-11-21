"""Generate original Korean character reactions locally with Supertonic 3.
Install supertonic==1.3.1; pass --model-dir for the archived ONNX model cache.
No recordings, impersonation, or cloned voices are used.
"""
from pathlib import Path
import sys,os,argparse,json,hashlib,wave
parser=argparse.ArgumentParser()
parser.add_argument("--model-dir",required=True)
parser.add_argument("--deps")
parser.add_argument("--voice",default="F3",choices=["F1","F3","F5"])
args=parser.parse_args()
if args.deps:sys.path.insert(0,args.deps)
os.environ.setdefault("OMP_NUM_THREADS","4")
import numpy as np
from supertonic import TTS
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT/"assets/audio/yunmi";NATIVE=ROOT/"unity/Assets/Valley/Resources/YunmiVoice"
OUT.mkdir(parents=True,exist_ok=True);NATIVE.mkdir(parents=True,exist_ok=True)
tts=TTS(model="supertonic-3",model_dir=Path(args.model_dir),auto_download=False,intra_op_num_threads=4,inter_op_num_threads=1)
style=tts.get_voice_style(args.voice)
lines={
 "exert":[("<breath> 하아... 조금만 더!",.98),("<breath> 후우, 잠깐만.",.94),("하아, 아직 할 수 있어.",1.03)],
 "jump":[("얍!",1.10),("하잇!",1.08),("간다!",1.10)],
 "hurt":[("아야!",1.07),("으윽, 아파!",1.03),("앗, 따가워!",1.10)],
 "fall":[("으앗! 조심!",1.13),("앗, 잠깐!",1.13),("어어, 넘어져!",1.12)],
 "recover":[("<sigh> 휴우... 괜찮아.",.98),("<breath> 후, 다시 해 보자.",1.01),("<laugh> 헤헤, 깜짝 놀랐네.",1.04)]
}
settings={"exert":(8,.50,0),"jump":(1.0,.56,1),"hurt":(.65,.70,3),"fall":(1.1,.72,4),"recover":(2,.55,2)}
records=[];banks=[]
for kind,variants in lines.items():
 files=[]
 for i,(text,speed) in enumerate(variants):
  key=kind+("-"+str(i+1).zfill(2) if i else "");seed=4501+len(records)*73;np.random.seed(seed)
  audio,duration=tts.synthesize(text,voice_style=style,lang="ko",total_steps=12,speed=speed,silence_duration=.12,verbose=False)
  audio=np.asarray(audio,dtype=np.float32).reshape(-1)
  active=np.flatnonzero(np.abs(audio)>.00055)
  if not len(active):raise RuntimeError("Silent neural voice "+key)
  sr=tts.sample_rate
  audio=audio[max(0,active[0]-int(.05*sr)):min(len(audio),active[-1]+int(.10*sr))]
  audio=np.tanh(audio*1.08);audio*=.79/max(.01,float(np.abs(audio).max()))
  ramp=min(int(.008*sr),len(audio)//4)
  audio[:ramp]*=np.linspace(0,1,ramp);audio[-ramp:]*=np.linspace(1,0,ramp)
  pcm=(np.clip(audio,-1,1)*32767).astype("<i2").tobytes()
  for folder in (OUT,NATIVE):
   with wave.open(str(folder/(key+".wav")),"wb") as file:
    file.setnchannels(1);file.setsampwidth(2);file.setframerate(sr);file.writeframes(pcm)
  record={"file":key,"text":text,"speed":speed,"seed":seed,"duration":round(len(audio)/sr,4),"sha256":hashlib.sha256(pcm).hexdigest()}
  records.append(record);files.append(key);print("VOICE",key,record["duration"],flush=True)
 cooldown,volume,priority=settings[kind];banks.append({"key":kind,"clips":files,"cooldown":cooldown,"volume":volume,"priority":priority})
download=Path(args.model_dir)/"download.json"
meta={"revision":4,"engine":"Supertonic 3","sdk":"supertonic 1.3.1","voice":args.voice,
 "kind":"original synthetic Korean female game character voice; fixed preset, no voice clone",
 "model":"https://huggingface.co/supertone-oss-archive/supertonic-3",
 "modelLicense":"OpenRAIL","sampleRate":tts.sample_rate,"steps":12,
 "modelRevision":json.loads(download.read_text(encoding="utf8"))["revision"] if download.exists() else None,
 "expressionTags":["breath","sigh","laugh"],"banks":banks,"takes":records}
for folder in (OUT,NATIVE):(folder/"Manifest.json").write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding="utf8")
(OUT/"provenance.json").write_text(json.dumps(meta,ensure_ascii=False,indent=2),encoding="utf8")
print("YUNMI_NEURAL_VOICE_READY",len(records),flush=True)
