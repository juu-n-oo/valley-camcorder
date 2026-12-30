using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
 internal sealed partial class ValleyMapInteractions
 {
  // roadview.js / fenced() was baked into batches of identical topology.
  // One bay holds two 6-sided tubes and the post at its start, not the
  // adjacent bay's post. Preserve the original material and batch. Only
  // copy indices on the first hit, and keep later cuts in original order.
  sealed class RailStrip
  {
   internal const int Count=156*3;
   internal MeshFilter filter;
   internal int[] indices;
   internal bool[] removed;
   Mesh copy;
   List<int> remain;
   internal void Remove(int slot,HashSet<Mesh> owned)
   {
    if(!filter||removed[slot])return;
    if(!copy){
     var source=filter.sharedMesh;
     copy=Object.Instantiate(source);
     copy.name=source.name;
     owned.Add(copy);
     filter.sharedMesh=copy;
     remain=new List<int>(indices.Length);
    }
    removed[slot]=true;
    remain.Clear();
    for(int i=0;i<removed.Length;i++)if(!removed[i]){
     int start=i*Count;
     for(int j=start;j<start+Count;j++)remain.Add(indices[j]);
    }
    if(remain.Count==0)filter.GetComponent<Renderer>().enabled=false;
    copy.SetTriangles(remain,0,false);
   }
  }

  readonly HashSet<MeshFilter> separateRails=new();
  readonly List<ValleyBay> trailRails=new();
  void FitTrailRails(Dictionary<string,MeshFilter> models,IEnumerable<BoxCollider> originals)
  {
   var boxes=new List<BoxCollider>();
   foreach(var b in originals)if(b&&b.enabled&&Mathf.Abs(b.size.x-.105f)<.0001f&&
     (Mathf.Abs(b.size.y-1.03f)<.0001f||Mathf.Abs(b.size.y-1f)<.0001f))boxes.Add(b);
   var points=new List<Vector3>();
   void Link(int id)
   {
    if(!models.TryGetValue($"ValleyMesh-{id}-13",out var f))return;
    var mesh=f.sharedMesh;
    if(!mesh.isReadable||mesh.subMeshCount!=1||mesh.GetIndexCount(0)%RailStrip.Count!=0)return;
    var triangles=mesh.triangles;
    var rows=triangles.Length/RailStrip.Count;
    var strip=new RailStrip{filter=f,indices=triangles,removed=new bool[rows]};
    mesh.GetVertices(points);
    var fit=new List<(BoxCollider box,float low,float high,float rise,float post)>(rows);
    var transform=f.transform.localToWorldMatrix;
    for(int j=0;j<rows;j++){
     int offset=RailStrip.Count*j;
     Vector3 At(int n)=>transform.MultiplyPoint3x4(points[triangles[offset+n]]);
     var bounds=new Bounds(At(0),Vector3.zero);
     for(int i=1;i<72;i++)bounds.Encapsulate(At(i));
     var mid=bounds.center;
     int index=boxes.FindIndex(box=>{
      var expect=box.transform.position+Vector3.up*(.38f-.53f*(box.size.y-.15f));
      return (expect-mid).sqrMagnitude<.0001f;
     });
     if(index<0)return;
     var b=boxes[index];
     var inv=b.transform.worldToLocalMatrix;
     var start=new Bounds();var end=new Bounds();int left=0,right=0;
     for(int i=0;i<72;i++){
      var v=inv.MultiplyPoint3x4(At(i));
      if(v.z<0){if(left++==0)start=new Bounds(v,Vector3.zero);else start.Encapsulate(v);}
      else{if(right++==0)end=new Bounds(v,Vector3.zero);else end.Encapsulate(v);}
     }
     var post=new Bounds(inv.MultiplyPoint3x4(At(144)),Vector3.zero);
     for(int i=145;i<RailStrip.Count;i++)post.Encapsulate(inv.MultiplyPoint3x4(At(i)));
     if(left<6||right<6||Mathf.Abs(end.center.z-start.center.z-b.size.z)>.015f||
        Mathf.Abs(Mathf.Abs(post.center.z)-b.size.z*.5f)>.012f||post.size.y<.98f||post.size.z>.159f)return;
     float low=(end.center.y+start.center.y)*.5f;
     fit.Add((b,low,low+b.size.y-.15f-.38f,end.center.y-start.center.y,post.center.z));
    }
    separateRails.Add(f);
    for(int j=0;j<rows;j++){
     var v=fit[j];var post=v.box;
     float span=post.size.z,top=post.size.y-.15f;
     var bay=post.gameObject.AddComponent<ValleyBay>();
     int slot=j;
     bay.body=post;bay.kind="trail";bay.release=()=>strip.Remove(slot,damagedTiles);
     post.GetComponent<ValleySurface>().bank="outdoorWood";
     post.center=new Vector3(0,v.low-.38f+.54f*top+.5f*v.rise*Mathf.Sign(v.post),v.post);
     post.size=new(.109f,top+.19f,.109f);
     var beams=Create("Timber rails",post.transform.position,post.transform);
     beams.localRotation=Quaternion.Euler(-Mathf.Atan2(v.rise,span)*Mathf.Rad2Deg,0,0);
     var peer=beams.gameObject.AddComponent<ValleyBay>();
     peer.kind="trail";peer.owner=bay;
     beams.gameObject.AddComponent<ValleySurface>().bank="outdoorWood";
     var size=new Vector3(.083f,.078f,Mathf.Sqrt(span*span+v.rise*v.rise));
     var inv=Quaternion.Inverse(beams.localRotation);
     peer.body=beams.gameObject.AddComponent<BoxCollider>();
     peer.body.center=inv*(Vector3.up*v.low);peer.body.size=size;
     Shoe(peer,inv*(Vector3.up*v.high),size);
     trailRails.Add(peer);
    }
   }
   for(int key=4285;key<=4310;key++)Link(key);
   Link(4436);
   if(trailRails.Count!=boxes.Count)
    Debug.LogWarning($"TRAIL binding {trailRails.Count}/{boxes.Count} spans, {separateRails.Count} matched batches");
  }

  // roadview-lobby.js built one physical desk from a loose sill, two
  // windows, one sliding frame, a wall volume and several material batches.
  // The lower panel, desk trim, lower track and centre mullion go with it.
  // Leave the two full jambs, upper channel, tiled floor and lintel alone.
  internal readonly List<ValleyBay> receptionDesks=new(3);
  void FitDesks(Dictionary<string,MeshFilter> models,IEnumerable<BoxCollider> originals)
  {
   void Install(int fixture,params (string key,int count,int start,int length,int extra,int length2)[] groups)
   {
    if(indexed.Length<=fixture||!indexed[fixture]||indexed[fixture].kind!="sill")return;
    var sill=indexed[fixture];
    var tr=sill.transform;
    BoxCollider body=null;
    foreach(var b in originals){
     if(!b||!b.enabled||Mathf.Abs(b.size.x-.224f)>.001f||Mathf.Abs(b.size.y-1.105f)>.001f)continue;
     var p=tr.InverseTransformPoint(b.transform.position);
     if(Mathf.Abs(p.x)<.005f&&Mathf.Abs(p.z)<.04f&&Mathf.Abs(p.y-.5525f)<.004f){body=b;break;}
    }
    if(!body)return;
    var surfaces=new List<(MeshFilter f,List<int> keep,List<int> take)>();
    foreach(var spec in groups){
     if(!models.TryGetValue("ValleyMesh-"+spec.key,out var f)||!f.sharedMesh.isReadable||
        f.sharedMesh.subMeshCount!=1||f.sharedMesh.GetIndexCount(0)!=spec.count*3)return;
     var full=f.sharedMesh.triangles;
     var verts=f.sharedMesh.vertices;
     var toDesk=tr.worldToLocalMatrix*f.transform.localToWorldMatrix;
     var keep=new List<int>(full.Length);
     var take=new List<int>((spec.length+spec.length2)*3);
     for(int k=0;k<spec.count;k++){
      bool attached=k>=spec.start&&k<spec.start+spec.length||k>=spec.extra&&k<spec.extra+spec.length2;
      for(int j=k*3;j<k*3+3;j++){
       if(!attached){keep.Add(full[j]);continue;}
       var v=toDesk.MultiplyPoint3x4(verts[full[j]]);
       if(Mathf.Abs(v.x)>body.size.z*.5f+.01f||v.y<-.01f||v.y>1.97f||Mathf.Abs(v.z)>.156f)return;
       take.Add(full[j]);
      }
     }
     surfaces.Add((f,keep,take));
    }
    var parts=new List<ValleyFixture>(3);
    foreach(var item in indexed)if(item&&item.kind is ("door" or "glass")){
     var local=tr.InverseTransformPoint(item.transform.position);
     if(Mathf.Abs(local.x)<body.size.z*.5f&&Mathf.Abs(local.z)<.12f&&local.y>1.11f&&local.y<1.8f)
      parts.Add(item);
    }
    if(parts.Count!=3)return;
    var bay=body.gameObject.AddComponent<ValleyBay>();
    bay.kind="counter";bay.body=body;
    body.GetComponent<ValleySurface>().bank="indoorWood";
    var centre=body.transform.InverseTransformPoint(tr.TransformPoint(new Vector3(0,1.077f,0)));
    Shoe(bay,centre,new(.57f,.056f,body.size.z+.1f));
    foreach(var pair in surfaces){
     var src=pair.f;
     var original=src.sharedMesh;
     var kept=Instantiate(original);kept.name=original.name;
     kept.SetTriangles(pair.keep,0,true);src.sharedMesh=kept;
     damagedTiles.Add(kept);
     // Keep the panel in the same authored vertex space as its material
     // batch. Future cuts into adjacent walls cannot select the panel.
     var plate=Instantiate(original);
     plate.name="Reception "+original.name;
     plate.SetTriangles(pair.take,0,true);
     damagedTiles.Add(plate);
     var draw=Create("Counter facing",src.transform.position,src.transform.parent);
     draw.localRotation=src.transform.localRotation;draw.localScale=src.transform.localScale;
     draw.SetParent(body.transform,true);
     draw.gameObject.AddComponent<MeshFilter>().sharedMesh=plate;
     draw.gameObject.AddComponent<MeshRenderer>().sharedMaterial=src.GetComponent<MeshRenderer>().sharedMaterial;
    }
    bay.release=()=>{
     foreach(var pane in parts)if(pane&&!pane.Broken){
      if(pane.kind=="glass")pane.Break(pane.transform.position,false);
      else pane.Disable();
     }
     if(sill&&!sill.Broken)sill.Disable();
     if(NearbyDebris(body.transform.position)){
      Eject("splinter",body.transform.position+Vector3.up*.444f,body.transform.right,1.1f,body.size.z*.44f,12,body.transform.forward);
      Cue("wood-splinter",body.transform.position,.91f);
     }
    };
    receptionDesks.Add(bay);
   }
   // Existing FieldCourse/Retired removes 940 later lounge faces from each
   // of 4663 and 5126. Indices below precede the first removed triangle.
   Install(2189,("4661-25",9660,4220,184,4632,184),("4663-13",17164,3672,216,0,0));
   Install(2294,("4886-25",9552,4220,76,4524,184),("4889-15",24772,324,12960,0,0),
           ("4892-28",252,0,108,0,0));
   Install(2399,("5126-13",18284,3816,108,4248,756),("5127-25",9564,4220,76,4524,184));
   FitReceptionFurniture(models);
   if(receptionDesks.Count!=3)Debug.LogWarning($"RECEPTION matched {receptionDesks.Count}/3 counters");
  }

  // The reception models are fixed furniture. The scene builder only
  // auto-fits boxes to portable props. Use the actual top, drawers, legs
  // and pigeonholes in roadview-lobby.js, including its Z axis conversion.
  readonly Dictionary<ValleyFixture,List<MeshFilter>> roomNumbers=new();
  void FitReceptionFurniture(Dictionary<string,MeshFilter> filters)
  {
   foreach(var item in indexed){
    if(!item||item.kind is not ("desk" or "rack"))continue;
    bool rack=item.kind=="rack";
    if(Mathf.Abs(item.size.x-(rack?1.103f:1.67f))>.005f)continue;
    if(rack){
     var tags=new List<MeshFilter>();
     var range=new Bounds(item.transform.position+Vector3.up*.26f,new Vector3(1.46f,.58f,1.46f));
     foreach(var entry in filters)
      if(entry.Key.EndsWith("-23",System.StringComparison.Ordinal)&&entry.Value.TryGetComponent<Renderer>(out var renderer)&&
         renderer.bounds.Intersects(range))tags.Add(entry.Value);
     roomNumbers[item]=tags;
    }
    bool bound=false;
    foreach(var solid in item.GetComponentsInChildren<Collider>())
     if(!solid.isTrigger&&solid.GetComponentInParent<ValleyFixture>()==item){bound=true;break;}
    if(bound)continue;
    void Board(Vector3 at,Vector3 dimensions){
     var b=item.gameObject.AddComponent<BoxCollider>();b.center=at;b.size=dimensions;
    }
    if(rack){
     Board(new(0,.258f,.115f),new(1.103f,.516f,.052f));
     for(int j=-2;j<=2;j++)Board(new(j*.265f,.258f,0),new(.033f,.516f,.258f));
     for(int j=0;j<3;j++)Board(new(0,.025f+.236f*j,0),new(1.103f,.037f,.262f));
    }else{
     Board(new(0,.738f,0),new(1.67f,.068f,.74f));
     Board(new(.56f,.356f,.021f),new(.408f,.712f,.62f));
     Board(new(-.15f,.596f,.302f),new(1.24f,.219f,.042f));
     for(int j=-1;j<=1;j+=2)Board(new(-.73f,.354f,.287f*j),new(.068f,.707f,.069f));
    }
   }
  }
  void DropRoomNumbers(ValleyFixture item)
  {
   if(!roomNumbers.TryGetValue(item,out var tags))return;
   var t=item.transform;
   var area=new Bounds(t.TransformPoint(new Vector3(0,.26f,-.137f)),new Vector3(1.12f,.54f,.09f));
   foreach(var plate in tags)if(plate)pendingFinishes.Enqueue(new FinishCut(plate,area,t.rotation));
  }

  // Six variants per material. Keep old course assets as a fallback for
  // incomplete resource imports; one partial file must not mix families.
  int fractureVariants;
  void LoadBreaks()
  {
   string[] names={"splinter","plaque","bolt","brick","plaster","grit"};
   var bank=new Mesh[names.Length,6];
   foreach(var model in Resources.LoadAll<Mesh>("FieldCourse/Breaks")){
    var p=model.name.Split('-');
    if(p.Length!=3||!int.TryParse(p[1],out int index)||index<0||index/10>=names.Length||index%10>=6)return;
    bank[index/10,index%10]=model;
   }
   foreach(var m in bank)if(!m)return;
   for(int i=0;i<names.Length;i++){
    var list=new List<Mesh>(6);
    for(int j=0;j<6;j++)list.Add(bank[i,j]);
    rubbleParts[names[i]]=list;
    fractureVariants+=list.Count;
   }
   rubble=rubbleParts["grit"].ToArray();
  }

  void ThrowJoinery(ValleyFixture item,Vector3 point,Vector3 direction)
  {
   if(!NearbyDebris(point)||shards==null)return;
   var t=item.transform;
   var center=t.position+Vector3.up*Mathf.Max(.19f,item.size.y*.63f);
   var axis=t.right;
   float span=Mathf.Clamp(item.size.x*.46f,.19f,1.17f);
   bool metal=item.kind=="fridge";
   Eject(metal?"bolt":"splinter",center,direction,.93f,span,metal?12:16,axis);
   Eject(metal?"plaque":"bolt",point+Vector3.up*.12f,direction,.53f,.18f,3,axis);
  }

  void DeckRails(ValleyBay bay,Mesh source)
  {
   // tools/unity/field_course.py guard(). The last bay has both posts.
   float width=bay.body.size.z;
   bay.body.center=new(0,.38f,0);
   bay.body.size=new(.078f,.078f,width);
   Shoe(bay,new(0,1.01f,0),bay.body.size);
   void Post(float z){
    Shoe(bay,new(0,.56f,z),new(.105f,1.12f,.105f));
    Shoe(bay,new(0,.027f,z),new(.159f,.054f,.159f));
   }
   Post(-width*.5f);
   if(source.bounds.max.z>width*.5f+.04f)Post(width*.5f);
  }
 }
}
