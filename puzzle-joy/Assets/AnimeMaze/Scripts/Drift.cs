using UnityEngine;

namespace AnimeMaze
{
    /// <summary>Slowly orbits an object around the world origin (clouds).</summary>
    public class Drift : MonoBehaviour
    {
        public float degreesPerSecond = 0.5f;
        void Update() { transform.RotateAround(Vector3.zero, Vector3.up, degreesPerSecond * Time.deltaTime); }
    }
}
