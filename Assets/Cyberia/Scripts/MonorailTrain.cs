using UnityEngine;

namespace Cyberia
{
    /// <summary>
    /// The maglev train on the monorail loop (monorail() in world.ts). Each car rides on two bogies at 36 % of its
    /// length from the centre; the body follows the chord between them and banks a little in the curves.
    /// The path and all maths stay in three.js coordinates and are converted when placing the cars.
    /// </summary>
    [ExecuteAlways]
    public class MonorailTrain : MonoBehaviour
    {
        public Vector3[] path;       // three.js coordinates, closed loop
        public Transform[] cars;     // holders; the models inside are already turned for the import mirror
        public float[] lengths;
        public float speed = 14f, gap = .5f, height = 27.35f;

        float[] arc; float total;

        void OnEnable() => BuildArc();

        void BuildArc()
        {
            if (path == null || path.Length < 2) return;
            arc = new float[path.Length + 1];
            for (int i = 1; i <= path.Length; i++) arc[i] = arc[i - 1] + Vector3.Distance(path[i - 1], path[i % path.Length]);
            total = arc[path.Length];
        }

        Vector3 At(float s)
        {
            s = ((s % total) + total) % total;
            int i = System.Array.BinarySearch(arc, s);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, path.Length - 1);
            float u = (s - arc[i]) / Mathf.Max(1e-5f, arc[i + 1] - arc[i]);
            return Vector3.Lerp(path[i], path[(i + 1) % path.Length], u);
        }

        Vector3 Tan(float s) => (At(s + .5f) - At(s - .5f)).normalized;

        void Update()
        {
            if (arc == null) BuildArc();
            if (cars == null || arc == null) return;
            float t = Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartupAsDouble % 1000.0);
            float s = t * speed;
            for (int i = 0; i < cars.Length; i++)
            {
                float len = lengths[i], mid = s - len / 2, half = len * .36f;
                Vector3 pa = At(mid + half), pb = At(mid - half);
                Vector3 pos = new Vector3((pa.x + pb.x) / 2, height, (pa.z + pb.z) / 2);
                float yaw = Mathf.Atan2(pa.x - pb.x, pa.z - pb.z);
                Vector3 ta = Tan(mid + half), tb = Tan(mid - half);
                float turn = Mathf.Atan2(ta.x * tb.z - ta.z * tb.x, ta.x * tb.x + ta.z * tb.z);
                ThreeSpace.Place(cars[i], pos, ThreeSpace.Euler(0, yaw, -turn * .12f, "YXZ"), Vector3.one, false);
                s -= len + gap;
            }
        }
    }
}
