using UnityEngine;

namespace Cyberia
{
    /// <summary>An advertising airship circling the city, its searchlight cone swaying and its banner scrolling (buildAirships()).</summary>
    [ExecuteAlways]
    public class AirshipFlight : MonoBehaviour
    {
        public float radius = 170, height = 96, angular = .02f, phase;
        public int index;
        public Transform cone;
        public Material banner;

        void Update()
        {
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            float a = phase + angular * t;
            var pos = new Vector3(Mathf.Cos(a) * radius, height + Mathf.Sin(t * .3f + phase) * 1.5f, Mathf.Sin(a) * radius);
            ThreeSpace.Place(transform, pos, ThreeSpace.Euler(0, Mathf.Atan2(-Mathf.Sin(a) * angular, Mathf.Cos(a) * angular), 0), Vector3.one, false);
            if (cone)
            {
                var local = ThreeSpace.Euler(.28f + Mathf.Sin(t * .25f + index) * .12f, 0, Mathf.Sin(t * .18f + index * 2) * .15f);
                cone.localRotation = ThreeSpace.Q(local, false);
            }
            if (banner) banner.SetFloat("_Off", (t * .02f) % 1f);
        }
    }
}
