using UnityEngine;

namespace Cyberia
{
    /// <summary>A hologram whale shark or koi circling over the towers (buildKoi() in world.ts).</summary>
    [ExecuteAlways]
    public class FishSwim : MonoBehaviour
    {
        public float radius = 150, height = 150, angular = .022f, phase, bob = 9, scale = 4.2f;

        void Update()
        {
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            float a = phase + angular * t;
            var pos = new Vector3(Mathf.Cos(a) * radius, height + Mathf.Sin(t * .3f + phase) * bob, Mathf.Sin(a) * radius);
            // head (+Z) along the direction of travel, banking into the turn
            var rot = ThreeSpace.Euler(Mathf.Cos(t * .3f + phase) * .08f, Mathf.Atan2(-Mathf.Sin(a) * angular, Mathf.Cos(a) * angular), -Mathf.Sign(angular) * .14f);
            ThreeSpace.Place(transform, pos, rot, Vector3.one * scale, false); // hierarchy models import mirrored in z like the world
        }
    }
}
