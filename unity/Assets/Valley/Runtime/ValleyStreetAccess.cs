using System.Collections.Generic;
using UnityEngine;

namespace ValleyCamcorder
{
    internal sealed partial class ValleyQuarter
    {
        // A removed footprint is an invitation to recheck nearby routes.
        // Keep the offline safety and turn rules in force for other cells.
        readonly List<Bounds> openings=new(64);
        internal int AccessRevision {get;private set;}
        internal IReadOnlyList<Bounds> Openings=>openings;
        internal void OpenPassage(Bounds oldFootprint)
        {
            if(oldFootprint.size.sqrMagnitude<=.0001f)return;
            openings.Add(oldFootprint);
            AccessRevision++;
        }
        internal void ClearPassages()
        {
            openings.Clear();
            AccessRevision++;
        }
    }
}
