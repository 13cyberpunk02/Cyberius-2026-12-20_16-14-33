using UnityEngine;

namespace Cyberius
{
    /// <summary>Moves a flying car along a straight lane and wraps it around the city bounds.</summary>
    public class FlyingCar : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;
        public float speed = 30f;
        public float halfExtent = 350f;

        void Update()
        {
            Vector3 p = transform.position + direction * (speed * Time.deltaTime);
            if (Vector3.Dot(p, direction) > halfExtent)
                p -= direction * (2f * halfExtent);
            transform.position = p;
        }
    }
}
