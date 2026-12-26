using UnityEngine;

namespace Limbbound.Locomotion
{
    /// <summary>
    /// Put this on any environment object to change how hands interact with it.
    /// Objects without it are grippable with default strength.
    /// </summary>
    public class SurfaceProfile : MonoBehaviour
    {
        [Tooltip("Hands can grab and pull off this surface. Turn off for ice-like surfaces.")]
        public bool grippable = true;

        [Tooltip("Multiplier on pull strength while gripping. Higher means snappier climbing.")]
        [Range(0f, 3f)]
        public float grabStrength = 1f;

        [Tooltip("Speed in m/s added away from the surface when a grip is released. Use for bouncy pads.")]
        public float releaseBoost = 0f;
    }
}
