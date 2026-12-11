using UnityEngine;

namespace AnimeMaze
{
    /// <summary>Third-person orbit camera with zoom and a top-down "map view" toggle (M / Tab).</summary>
    public class OrbitCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 9f;
        public float minDistance = 4f;
        public float maxDistance = 18f;
        public float yaw;
        public float pitch = 42f;
        public float minPitch = 22f;
        public float maxPitch = 80f;
        public float lookHeight = 1.1f;
        public float mapHeight = 92f;
        public bool mapView;

        float mapBlend;
        float smoothYaw, smoothPitch, smoothDist;

        void Start()
        {
            if (target) yaw = target.eulerAngles.y;
            smoothYaw = yaw; smoothPitch = pitch; smoothDist = distance;
        }

        void LateUpdate()
        {
            if (!target) return;
            float dt = Time.deltaTime;

            if (GameInput.MapToggle()) mapView = !mapView;
            if (!mapView)
            {
                Vector2 look = GameInput.Look();
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
                distance = Mathf.Clamp(distance - GameInput.Zoom() * 1.2f, minDistance, maxDistance);
            }

            float k = 1f - Mathf.Exp(-10f * dt);
            smoothYaw = Mathf.LerpAngle(smoothYaw, yaw, k);
            smoothPitch = Mathf.Lerp(smoothPitch, pitch, k);
            smoothDist = Mathf.Lerp(smoothDist, distance, k);

            Quaternion rot = Quaternion.Euler(smoothPitch, smoothYaw, 0);
            Vector3 focus = target.position + Vector3.up * lookHeight;
            Vector3 followPos = focus - rot * Vector3.forward * smoothDist;

            mapBlend = Mathf.MoveTowards(mapBlend, mapView ? 1f : 0f, dt * 1.4f);
            float b = Mathf.SmoothStep(0f, 1f, mapBlend);
            Vector3 mapPos = new Vector3(0, mapHeight, -mapHeight * 0.12f);
            Quaternion mapRot = Quaternion.LookRotation(-mapPos.normalized, Vector3.forward);

            transform.position = Vector3.Lerp(followPos, mapPos, b);
            transform.rotation = Quaternion.Slerp(rot, mapRot, b);
        }

        public void SnapBehindTarget()
        {
            if (!target) return;
            yaw = smoothYaw = target.eulerAngles.y;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            transform.position = target.position + Vector3.up * lookHeight - rot * Vector3.forward * distance;
            transform.rotation = rot;
        }
    }
}
