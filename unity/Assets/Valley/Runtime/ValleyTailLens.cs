using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ValleyCamcorder
{
    // Only the fitted optical surfaces have glass colliders. The reflective
    // trim on the bumper stays part of the deformable sheet-metal assembly.
    internal sealed class ValleyLampMount : MonoBehaviour
    {
        internal readonly HashSet<MeshFilter> optics=new();
    }

    // Four independent lamps per van. Keep the baked glass fixtures as the
    // damage owners, and leave the painted lamp beds on their original pivots.
    internal sealed class ValleyTailLens : MonoBehaviour
    {
        internal MeshRenderer red, clear;
        internal MeshCollider rubyHit, clearHit;
        internal ValleyFixture mount;

        void OnDisable() => SetVisible(false);
        void OnEnable() => SetVisible(true);
        void SetVisible(bool visible)
        {
            if(red)red.enabled=visible;
            if(clear)clear.enabled=visible;
        }

        internal static void Bind(ILookup<string,ValleyFixture> kinds)
        {
            foreach(var lens in kinds["glass"]){
                if(!lens.name.StartsWith("Starex glass tail ",StringComparison.Ordinal)||
                   lens.TryGetComponent<ValleyTailLens>(out _))continue;
                bool inner=lens.name.Contains(" inner ");
                bool left=lens.name.EndsWith(" left",StringComparison.Ordinal);
                ValleyFixture anchor=null;
                if(inner&&lens.transform.parent)anchor=lens.transform.parent.GetComponent<ValleyFixture>();
                if(!inner)anchor=AtOrigin(kinds["carBody"],"Starex body",lens.transform);
                if(!anchor||(inner&&anchor.name!="Starex tailgate"))continue;
                string group=inner?"Tail_":"Body_";
                string side=left?"_L":"_R";
                var ruby=anchor.transform.Find(group+"Ruby"+(inner&&!left?"":side));
                var white=anchor.transform.Find(group+"Clear"+side);
                var source=lens.GetComponentInChildren<MeshCollider>(true);
                if(!ruby||!white||!source||source.transform==lens.transform)continue;
                var redFilter=ruby.GetComponent<MeshFilter>();
                var clearFilter=white.GetComponent<MeshFilter>();
                if(!redFilter||!clearFilter)continue;
                var redMesh=redFilter.sharedMesh;
                var clearMesh=clearFilter.sharedMesh;
                if(!redMesh||!clearMesh)continue;
                if(!anchor.TryGetComponent<ValleyLampMount>(out var housing))
                    housing=anchor.gameObject.AddComponent<ValleyLampMount>();
                housing.optics.Add(redFilter);
                housing.optics.Add(clearFilter);

                // Old lens and socket soup included wedges inside the cargo area.
                // Their replacements have distinct red and clear mouldings, both
                // supported by the original glass event and its break sound.
                var socket=AtOrigin(kinds["carTrim"],lens.name.Replace(" glass "," socket "),lens.transform);
                if(socket)foreach(var r in socket.GetComponentsInChildren<MeshRenderer>(true))r.forceRenderingOff=true;
                foreach(var r in lens.GetComponentsInChildren<MeshRenderer>(true))r.forceRenderingOff=true;
                var pair=lens.gameObject.AddComponent<ValleyTailLens>();
                pair.mount=anchor;
                pair.red=ruby.GetComponent<MeshRenderer>();
                pair.clear=white.GetComponent<MeshRenderer>();
                pair.rubyHit=source;
                var proxy=source.transform;
                proxy.localPosition=lens.transform.InverseTransformPoint(ruby.position);
                proxy.localRotation=Quaternion.Inverse(lens.transform.rotation)*ruby.rotation;
                proxy.localScale=ruby.localScale;
                source.sharedMesh=redMesh;
                pair.clearHit=proxy.gameObject.AddComponent<MeshCollider>();
                pair.clearHit.sharedMesh=clearMesh;
                lens.SetLensSurfaces(source,pair.clearHit);
                pair.SetVisible(lens.gameObject.activeInHierarchy);
            }
        }

        // All four panes of a parked car can have identical translations.
        // Match the named socket on the same van, never by enumeration order.
        static ValleyFixture AtOrigin(IEnumerable<ValleyFixture> fixtures,string label,Transform origin)
        {
            foreach(var item in fixtures)
                if(item.name==label&&(item.transform.position-origin.position).sqrMagnitude<.00001f)
                    return item;
            return null;
        }
    }

    public sealed partial class ValleyFixture
    {
        internal void SetLensSurfaces(MeshCollider ruby,MeshCollider clear) => hitboxes=new Collider[]{ruby,clear};
    }
}
