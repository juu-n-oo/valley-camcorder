using UnityEngine;

namespace ValleyCamcorder
{
    public sealed class ValleySurface : MonoBehaviour
    {
        public string bank = "outdoorStone";
        public bool stair;
        [System.NonSerialized] internal bool architecture;

        [System.NonSerialized] internal bool speedTable;
        internal static bool SpeedTable(Collider other) =>
            other is MeshCollider && other.TryGetComponent<ValleySurface>(out var road) && road.speedTable;
    }
}
