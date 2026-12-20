using System.Collections.Generic;
using UnityEngine;

namespace Cyberia
{
    /// <summary>
    /// Moving parts of the landmarks (world.ts "Landmarks"): the hub spire's halos and orb, the Archive's crystal,
    /// data rings and orbiting holo panels, the signal tower's dishes, radar, emitter and expanding signal waves.
    /// Parts are found by node name in the imported model. Their local frames are mirrored in x by the import,
    /// so a three.js turn about y becomes the opposite turn here.
    /// </summary>
    [ExecuteAlways]
    public class LandmarkAnimator : MonoBehaviour
    {
        public enum Kind { Spire, Archive, Signal }
        public Kind kind;
        public Transform model;
        public Transform[] panels;      // Archive holo panels (three.js space children of this object)
        public Transform[] waves, skyWaves;
        public Material[] waveMats, skyWaveMats;

        readonly Dictionary<string, (Transform t, Quaternion r, Vector3 p, Vector3 s)> parts = new Dictionary<string, (Transform, Quaternion, Vector3, Vector3)>();

        void OnEnable() => Collect();

        void Collect()
        {
            parts.Clear();
            if (model == null) return;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (!parts.ContainsKey(t.name)) parts[t.name] = (t, t.localRotation, t.localPosition, t.localScale);
        }

        void SpinY(string name, float a)
        {
            if (parts.TryGetValue(name, out var p) && p.t) p.t.localRotation = p.r * Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
        }

        void Update()
        {
            if (parts.Count == 0) Collect();
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            const float b = 0;
            switch (kind)
            {
                case Kind.Spire:
                    SpinY("halo_1", t * .4f); SpinY("halo_2", -t * .65f);
                    if (parts.TryGetValue("orb", out var orb) && orb.t)
                    {
                        orb.t.localPosition = new Vector3(orb.p.x, 99 + Mathf.Sin(t * .8f) * .7f, orb.p.z);
                        orb.t.localRotation = orb.r * Quaternion.Euler(0, -t * .5f * Mathf.Rad2Deg, 0);
                        orb.t.localScale = orb.s * (1 + b * .35f + Mathf.Sin(t * 2.4f) * .05f);
                    }
                    break;
                case Kind.Archive:
                    if (parts.TryGetValue("crystal", out var cr) && cr.t)
                    {
                        cr.t.localRotation = cr.r * Quaternion.Euler(0, -t * .6f * Mathf.Rad2Deg, 0);
                        cr.t.localPosition = new Vector3(cr.p.x, 38 + Mathf.Sin(t * .9f) * .8f, cr.p.z);
                    }
                    SpinY("orbit_1", t * .35f); SpinY("orbit_2", -t * .5f); SpinY("orbit_3", t * .8f);
                    for (int i = 0; panels != null && i < panels.Length; i++)
                    {
                        float a = t * .18f + i * Mathf.PI * 2 / 3;
                        var pos = new Vector3(Mathf.Cos(a) * 13, 15 + i * 3.5f + Mathf.Sin(t * .7f + i) * .6f, Mathf.Sin(a) * 13);
                        panels[i].localPosition = ThreeSpace.P(pos);
                        panels[i].localRotation = ThreeSpace.Q(ThreeSpace.Euler(0, -a + Mathf.PI / 2, 0), false);
                    }
                    break;
                case Kind.Signal:
                    SpinY("dishes", t * .12f); SpinY("radar", -t * .8f);
                    if (parts.TryGetValue("emit", out var em) && em.t)
                    {
                        em.t.localRotation = em.r * Quaternion.Euler(0, -t * .3f * Mathf.Rad2Deg, 0);
                        em.t.localScale = em.s * (1 + b * .12f + Mathf.Sin(t * 2.2f) * .03f);
                    }
                    for (int i = 0; waves != null && i < waves.Length; i++)
                    {
                        float k = (t * .35f + i / 3f) % 1f;
                        waves[i].localScale = Vector3.one * (9 + k * 36);
                        waveMats[i].SetFloat("_Opacity", (1 - k) * .8f);
                    }
                    for (int i = 0; skyWaves != null && i < skyWaves.Length; i++)
                    {
                        float k = (t * .5f + i / 2f) % 1f;
                        skyWaves[i].localScale = Vector3.one * (4.5f + k * 16);
                        skyWaveMats[i].SetFloat("_Opacity", (1 - k) * .6f * (.6f + b));
                    }
                    break;
            }
        }
    }
}
