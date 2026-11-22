using UnityEngine;

namespace Stormfall
{
    public struct WindowOpening
    {
        public Vector3 sill,outward;
    }

    // Openings come from the same facade dimensions as the visible walls and colliders.
    public class BuildingTraversal : MonoBehaviour
    {
        public WindowOpening[] windows;
    }
}
