using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    public sealed partial class ValleyTape
    {
        // Columns look from the negative and positive local X sides.
        // Rows show the live grip, the unobstructed prop, then the same prop
        // without relief. All changes are local to this synchronous capture.
        sealed class MarkSheet : System.IDisposable
        {
            const int W=672,H=336;
            readonly Camera lens;
            readonly RenderTexture plate;
            readonly Texture2D sheet,ink,basecoat;
            readonly Rect rect=new Rect(0,0,W,H);
            static readonly int Projection=Shader.PropertyToID("_EtchOn");
            readonly HashSet<Renderer> body=new();
            readonly List<Renderer> letters=new();
            readonly List<(Renderer part,MaterialPropertyBlock block)> atlas=new();

            internal MarkSheet(Camera view){
                lens=new GameObject("Review both lettering surfaces").AddComponent<Camera>();
                plate=RenderTexture.GetTemporary(W,H,24);
                sheet=new Texture2D(W*2,H*3,TextureFormat.RGB24,false);
                ink=new Texture2D(W,H,TextureFormat.RGBA32,false);
                basecoat=new Texture2D(W,H,TextureFormat.RGBA32,false);
                lens.CopyFrom(view);
                lens.enabled=false;
                lens.useOcclusionCulling=false;
                lens.rect=new Rect(0,0,1,1);
                lens.targetTexture=plate;
                lens.aspect=(float)W/H;
                lens.nearClipPlane=.003f;
                lens.orthographic=false;
                lens.fieldOfView=26;
                lens.ResetProjectionMatrix();
            }

            static bool Active(Renderer r)=>r&&r.enabled&&!r.forceRenderingOff&&r.gameObject.activeInHierarchy;
            Bounds FindMarks(ValleyPlayer player,Transform root,int id){
                body.Clear();letters.Clear();atlas.Clear();
                // The view hands and the full body can both live outside the
                // player hierarchy. Hiding the controller alone left an entire
                // forearm in front of the small left-side marks on 21 and 22.
                void HideForPair(Transform node){
                    if(!node||node.IsChildOf(root))return;
                    foreach(var r in node.GetComponentsInChildren<Renderer>())
                        if(Active(r)&&!r.transform.IsChildOf(root))body.Add(r);
                }
                void Limb(ValleyHands.Chain hand){
                    if(hand==null)return;
                    HideForPair(hand.frame);
                    HideForPair(hand.upper);
                    HideForPair(hand.forearm);
                    if(hand.najinArm)HideForPair(hand.najinArm.transform);
                    if(hand.viewArm)HideForPair(hand.viewArm.transform);
                }
                HideForPair(player.transform);
                if(player.TryGetComponent<ValleyNajin>(out var avatar))HideForPair(avatar.FieldBody);
                Limb(player.hands.CurrentLeft);
                Limb(player.hands.CurrentRight);
                // Projected lettering on the two moving flanks has no mesh bounds.
                var zone=new Bounds(new Vector3(0,.052f,.106f),new Vector3(.042f,.020f,.142f));
                bool found=false;
                foreach(var r in root.GetComponentsInChildren<MeshRenderer>()){
                    if(!Active(r))continue;
                    var mat=r.sharedMaterial;
                    if(id==6&&mat&&mat.HasProperty(Projection)&&mat.GetFloat(Projection)>.5f){
                        var previous=new MaterialPropertyBlock();
                        r.GetPropertyBlock(previous);
                        atlas.Add((r,previous));
                    }
                    if(!r.name.StartsWith("Stamp ",System.StringComparison.Ordinal)&&
                        r.name is not ("Lettering" or "Legend" or "Calibre" or "Gauge mark" or "Frame legend"))continue;
                    letters.Add(r);
                    var bounds=r.localBounds;
                    for(int n=0;n<8;n++){
                        var corner=new Vector3((n&1)==0?-1:1,(n&2)==0?-1:1,(n&4)==0?-1:1);
                        var point=root.InverseTransformPoint(r.transform.TransformPoint(bounds.center+Vector3.Scale(bounds.extents,corner)));
                        if(found)zone.Encapsulate(point);
                        else{found=true;zone=new Bounds(point,Vector3.zero);}
                    }
                }
                return zone;
            }

            void SetRelief(bool show){
                foreach(var r in letters)r.forceRenderingOff=!show;
                foreach(var (r,previous) in atlas){
                    if(show)r.SetPropertyBlock(previous.isEmpty?null:previous);
                    else{
                        var overrideBlock=new MaterialPropertyBlock();
                        r.GetPropertyBlock(overrideBlock);
                        overrideBlock.SetFloat(Projection,0);
                        r.SetPropertyBlock(overrideBlock);
                    }
                }
            }

            void RenderPanel(Texture2D sample,int column,int row){
                var current=RenderTexture.active;
                try{
                    lens.Render();
                    RenderTexture.active=plate;
                    sample.ReadPixels(rect,0,0,false);
                    if(row>=0&&column>=0)sheet.ReadPixels(rect,W*column,H*row,false);
                }finally{RenderTexture.active=current;}
            }

            // Use exactly the same lens, light and pose for each pair.
            // A projected legend can be on just one face. Contrast is a
            // diagnostic for inspection, not a character-recognition score.
            int Compare(int column,bool live,out int strong,out int peak){
                RenderPanel(ink,column,live?2:1);
                try{
                    SetRelief(false);
                    RenderPanel(basecoat,column,live?-1:0);
                }finally{SetRelief(true);}
                var a=ink.GetRawTextureData<Color32>();
                var b=basecoat.GetRawTextureData<Color32>();
                int n=0;
                strong=peak=0;
                for(int i=0;i<W*H;i++){
                    var p=a[i];var q=b[i];
                    int d=Mathf.Max(Mathf.Abs(p.r-q.r),Mathf.Max(Mathf.Abs(p.g-q.g),Mathf.Abs(p.b-q.b)));
                    if(d>=8)++n;
                    if(d>=24)++strong;
                    peak=Mathf.Max(peak,d);
                }
                return n;
            }

            // The Eagle uses a projected relief. A change with the relief
            // disabled is a line on the underlying material, silhouette or
            // shadow, not a stroke of the inscription. Sample only the flat
            // run between bevels, with the hands already out of the pass.
            void FlankEdges(Transform root,int sign){
                Vector2Int Pixel(float y,float z){
                    var p=lens.WorldToViewportPoint(root.TransformPoint(sign*.0177f,y,z));
                    return new Vector2Int(Mathf.RoundToInt(p.x*W),Mathf.RoundToInt(p.y*H));
                }
                var a=Pixel(.046f,.041f);var b=Pixel(.058f,.171f);
                int x0=Mathf.Min(a.x,b.x),x1=Mathf.Max(a.x,b.x);
                int y0=Mathf.Min(a.y,b.y),y1=Mathf.Max(a.y,b.y);
                if(x0<0||y0<0||x1>W||y1>H||x1<=x0+1||y1<=y0+1){
                    Debug.LogWarning($"MARK-FLANK id=6 side={sign} framed=False");
                    return;
                }
                var surface=basecoat.GetRawTextureData<Color32>();
                var relief=ink.GetRawTextureData<Color32>();
                int Delta(Color32 p,Color32 q)=>Mathf.Max(Mathf.Abs(p.r-q.r),
                    Mathf.Max(Mathf.Abs(p.g-q.g),Mathf.Abs(p.b-q.b)));
                int peakX=0,peakY=0,edges=0,marked=0;
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
                    int i=x+y*W;
                    int dx=x>x0?Delta(surface[i],surface[i-1]):0;
                    int dy=y>y0?Delta(surface[i],surface[i-W]):0;
                    if(dx>=8||dy>=8)edges++;
                    if(Delta(surface[i],relief[i])>=8)marked++;
                    peakX=Mathf.Max(peakX,dx);
                    peakY=Mathf.Max(peakY,dy);
                }
                Debug.Log($"MARK-FLANK id=6 side={sign} framed=True plate={x1-x0}x{y1-y0} reliefPx={marked} bareEdgePx={edges} peakX={peakX} peakY={peakY}");
            }

            internal bool Capture(ValleyPlayer player,int id,string folder,bool save){
                var root=player.Equipment.WeaponRoot;
                var zone=FindMarks(player,root,id);
                var aim=zone.center;aim.x=0;
                float height=Mathf.Max(.054f,Mathf.Max(zone.size.y*1.55f,zone.size.z*.65f));
                float reach=Mathf.Abs(zone.center.x)+zone.extents.x+.5f*height/Mathf.Tan(.5f*lens.fieldOfView*Mathf.Deg2Rad);
                int surface=0,live=0;
                for(int col=0;col<2;col++){
                    int sign=col==0?-1:1;
                    var offset=root.TransformVector(new Vector3(sign,.082f,-.047f)*reach);
                    lens.transform.SetPositionAndRotation(root.TransformPoint(aim)+offset,Quaternion.LookRotation(-offset,root.up));
                    int held=Compare(col,true,out var contrast,out var peak);
                    int clean,clear,high;
                    try{
                        foreach(var r in body)r.forceRenderingOff=true;
                        clean=Compare(col,false,out clear,out high);
                        if(id==6&&atlas.Count>0)FlankEdges(root,sign);
                    }finally{
                        foreach(var r in body)r.forceRenderingOff=false;
                    }
                    live+=held;surface+=clean;
                    Debug.Log($"MARK-VIEW id={id} side={sign} heldPx={held} barePx={clean} edgePx={contrast}/{clear} peak={peak}/{high} hiddenParts={body.Count} occluded={held==0&&clean>0}");
                }
                sheet.Apply(false,false);
                bool range=FrameHasRange(sheet);
                if(save)System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,$"Mark-{id:D2}-both.png"),sheet.EncodeToPNG());
                bool valid=range&&letters.Count+atlas.Count>0&&surface>0;
                Debug.Log($"MARK-PAIR id={id} mesh={letters.Count} projected={atlas.Count} spanMm={zone.size.z*1000:F2} livePx={live} barePx={surface} range={range} sampled={valid}");
                return valid;
            }

            // Preserve the real camera pose, projection and both hands for
            // this sample. The visibility count uses the same reduced plate
            // as the side views. The accompanying screenshot is full size.
            internal int Inspect(ValleyPlayer player,int id,out int strong){
                strong=0;
                var eye=player.view;
                var gear=player.Equipment;
                var zone=FindMarks(player,gear.WeaponRoot,id);
                var center=eye.WorldToViewportPoint(gear.WeaponRoot.TransformPoint(zone.center));
                lens.transform.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
                try{
                    lens.nearClipPlane=eye.nearClipPlane;
                    lens.fieldOfView=eye.fieldOfView;
                    lens.projectionMatrix=eye.projectionMatrix;
                    int changed=Compare(-1,true,out strong,out int peak);
                    if(id is 6 or 25){
                        var a=player.hands.CurrentLeft;
                        var b=player.hands.CurrentRight;
                        float error=1000*Mathf.Max(a?.PalmError.magnitude??0,b?.PalmError.magnitude??0);
                        Debug.Log($"MARK-HOLD id={id} phase={gear.InspectPhase:F3} palmMm={error:F3} wristL={a?.ReviewWristBend??-1:F2} wristR={b?.ReviewWristBend??-1:F2} sleeveLmm={a?.ReviewSleeveGapMm??-1:F3} sleeveRmm={b?.ReviewSleeveGapMm??-1:F3}");
                    }
                    Debug.Log($"MARK-INSPECT id={id} phase={gear.InspectPhase:F3} center={center:F3} heldPx={changed} edgePx={strong} peak={peak} close={gear.eagle.HasCloseMesh}");
                    return changed;
                }finally{
                    lens.nearClipPlane=.003f;
                    lens.fieldOfView=26;
                    lens.ResetProjectionMatrix();
                }
            }

            public void Dispose(){
                lens.targetTexture=null;
                RenderTexture.ReleaseTemporary(plate);
                UnityEngine.Object.Destroy(ink);
                UnityEngine.Object.Destroy(basecoat);
                UnityEngine.Object.Destroy(sheet);
                UnityEngine.Object.Destroy(lens.gameObject);
            }
        }

        // Run only at completed display frames. The hands may temporarily
        // leave the grip during an inspection, report that separately.
        static void MarkGrip(ValleyPlayer user,int id,string phase){
            var gear=user.Equipment;
            void Read(ValleyHands.Chain hand,bool left){
                if(hand==null||!hand.frame||!hand.model||!hand.frame.gameObject.activeInHierarchy){
                    Debug.Log($"MARK-GRIP id={id} pose={phase} left={left} active=False");
                    return;
                }
                var eye=user.view.transform;
                var elbow=eye.InverseTransformPoint(hand.sleeveElbow)*1000;
                var wrist=eye.InverseTransformPoint(hand.frame.position)*1000;
                float palm=hand.ContactActive&&hand.GripLocked?hand.PalmError.magnitude*1000:-1;
                Debug.Log($"MARK-GRIP id={id} pose={phase} left={left} active={hand.ContactActive} locked={hand.GripLocked} wristDeg={hand.ReviewWristBend:F2} seamMm={hand.ReviewSleeveGapMm:F3} palmMm={palm:F3} wristMm={wrist:F2} elbowMm={elbow:F2}");
                new CartridgeSkinReview(id,phase,gear.WeaponRoot).Grip(hand,left,true);
            }
            Read(user.hands.CurrentLeft,true);
            Read(user.hands.CurrentRight,false);
        }

        IEnumerator ReviewMarks(string folder,int only,float dt,bool save){
            var frame=new WaitForEndOfFrame();
            var body=player.GetComponent<ValleyNajin>();
            var retry=player.Equipment.ReviewInsertionRetry;
            int count=0,missing=0,unseen=0;
            bool every=BattleRules.Has("--mark-every");
            bool detail=BattleRules.Has("--mark-turns");
            bool grip=BattleRules.Has("--mark-grip");
            if(body)body.ReviewStepSeconds=dt;
            try{
                using var sheet=new MarkSheet(player.view);
                foreach(int id in BenchIds){
                    if(id<6||id>29||only!=0&&id!=only)continue;
                    PrepareReadiness(id,dt,false);
                    yield return frame;
                    ++count;
                    var gear=player.Equipment;
                    bool ready=gear.Selected==id&&gear.Visible;
                    if(!ready||!sheet.Capture(player,id,folder,save))++missing;
                    if(ready&&grip)MarkGrip(player,id,"ready");
                    body?.RestoreDisplay();
                    if(!ready||!every&&id is not (21 or 22))continue;
                    // A hand over the static side camera is not evidence of
                    // missing lettering. Test the normal examine input too.
                    bool checkTaps=grip&&id==6&&BattleRules.Has("--mark-taps");
                    int tapViews=0;
                    int views=0,changed=0,seen=0;
                    int best=-1,bestStrong=-1;
                    float bestPhase=0;
                    // Keep every reverse-flank sample. On 25 the only
                    // marked face is the first one, before the wrist turn.
                    float[] keys=detail&&id==25?new[]{.213f,.253f,.304f,.355f,.548f,.61f,.662f,.712f,.758f}:
                        detail?new[]{.304f,.548f,.61f,.662f,.712f,.758f}:
                        every?new[]{.242f,.304f,.61f,.712f}:new[]{.304f,.662f};
                    for(float t=0;t<ValleyEquipment.Phrase(id).length+.06f;t+=dt){
                        float before=gear.InspectPhase;
                        player.Step(dt,new ValleyPlayer.Controls{examine=t==0});
                        float now=gear.InspectPhase;
                        bool lettering=views<keys.Length&&before<keys[views]&&now>=keys[views];
                        // The regular four views are taken on either side of the
                        // peak. Keep those independent of the contact samples.
                        int tap=checkTaps?(before<.271f&&now>=.271f?1:before<.351f&&now>=.351f?2:0):0;
                        if(!lettering&&tap==0)continue;
                        yield return frame;
                        if(tap!=0){
                            ++tapViews;
                            Debug.Log($"MARK-TAP id={id} tap={tap} phase={now:F4} travel={gear.TouchSample:F4}");
                            if(save)SaveIndexFrame(folder,$"Mark-{id:D2}-tap-{tap}",null);
                            MarkGrip(player,id,$"tap-{tap}");
                        }
                        if(!lettering){body?.RestoreDisplay();continue;}
                        ++views;
                        bool detailGrip=grip&&id==only;
                        if(save&&(!every||id is 21 or 22||detailGrip))SaveIndexFrame(folder,$"Mark-{id:D2}-inspect-{views}",null);
                        int amount=sheet.Inspect(player,id,out int strong);
                        if(detailGrip)MarkGrip(player,id,$"inspect-{views}");
                        // Keep the best real examine frame with both hands.
                        // Report weak-only differences separately so a few
                        // bright edges cannot masquerade as legible text.
                        if(strong>bestStrong||strong==bestStrong&&amount>best){
                            best=amount;bestStrong=strong;bestPhase=now;
                            if(every&&save)SaveIndexFrame(folder,$"Mark-{id:D2}-held",null);
                        }
                        if(amount>0)seen++;
                        changed+=amount;
                        body?.RestoreDisplay();
                    }
                    if(checkTaps)Debug.Log($"MARK-TAPS id={id} samples={tapViews}/2 complete={tapViews==2}");
                    bool visible=views==keys.Length&&seen>=(detail?3:1);
                    if(!visible)++unseen;
                    Debug.Log($"MARK-PLAY id={id} views={views} heldPx={changed} visible={visible} seen={seen} bestPx={best} strongPx={bestStrong} bestPhase={bestPhase:F3}");
                }
            }finally{
                if(body)body.ReviewStepSeconds=null;
                player.Equipment.ReviewInsertionRetry=retry;
            }
            Debug.Log($"MARK-END count={count} unsampled={missing} unseen={unseen}");
            Application.Quit(count==(only==0?22:1)&&missing==0&&unseen==0?0:1);
        }
    }
}
