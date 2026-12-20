using UnityEngine;

namespace Cyberia
{
    /// <summary>The ringed gas giant with its moons and orbital habitat, slowly turning (halo.rotation.z in world.ts).</summary>
    [ExecuteAlways]
    public class SkyPlanet : MonoBehaviour
    {
        void Update()
        {
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            ThreeSpace.Place(transform, new Vector3(-471, 802, -1341), ThreeSpace.Euler(0, 0, .1f + t * .01f), Vector3.one * 3.3f, false); // hierarchy models import mirrored in z like the world
        }
    }
}
