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

            if (menuBlend < 0f) menuBlend = menuOrbit ? 1f : 0f;
            if (!menuOrbit && Time.timeScale > 0f && GameInput.MapToggle()) mapView = !mapView;
            if (!mapView && !menuOrbit && Time.timeScale > 0f)
            {
                Vector2 look = GameInput.Look();
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
                distance = Mathf.Clamp(distance - GameInput.Zoom() * 1.2f, minDistance, maxDistance);
            }

            float k = 1f - Mathf.Exp(-10f * dt);
            float kAng = 1f - Mathf.Exp(-(GameManager.MouseCaptured ? 28f : 10f) * dt); // mouse look: responsive
            smoothYaw = Mathf.LerpAngle(smoothYaw, yaw, kAng);
            smoothPitch = Mathf.Lerp(smoothPitch, pitch, kAng);
            smoothDist = Mathf.Lerp(smoothDist, distance, k);

            Quaternion rot = Quaternion.Euler(smoothPitch, smoothYaw, 0);
            Vector3 focus = target.position + Vector3.up * lookHeight;
            Vector3 followPos = focus - rot * Vector3.forward * smoothDist;

            mapBlend = Mathf.MoveTowards(mapBlend, mapView ? 1f : 0f, dt * 1.4f);
            float b = Mathf.SmoothStep(0f, 1f, mapBlend);
            Vector3 mapPos = new Vector3(0, mapHeight, -mapHeight * 0.12f);
            Quaternion mapRot = Quaternion.LookRotation(-mapPos.normalized, Vector3.forward);

            Vector3 pos = Vector3.Lerp(followPos, mapPos, b);
            Quaternion finalRot = Quaternion.Slerp(rot, mapRot, b);

            // main-menu fly-around: slow orbit over the maze, eases into the follow camera on Play
            menuBlend = Mathf.MoveTowards(menuBlend, menuOrbit ? 1f : 0f, Time.unscaledDeltaTime * 0.6f);
            if (menuBlend > 0f)
            {
                menuAngle += Time.unscaledDeltaTime * 4f;
                float a = menuAngle * Mathf.Deg2Rad;
                Vector3 mPos = new Vector3(Mathf.Cos(a) * menuRadius, menuHeight, Mathf.Sin(a) * menuRadius);
                Quaternion mRot = Quaternion.LookRotation(new Vector3(0, 2f, 0) - mPos);
                float mb = Mathf.SmoothStep(0f, 1f, menuBlend);
                pos = Vector3.Lerp(pos, mPos, mb);
                finalRot = Quaternion.Slerp(finalRot, mRot, mb);
            }
            transform.position = pos;
            transform.rotation = finalRot;
        }

        [Header("Main menu orbit")]
        public bool menuOrbit;
        public float menuRadius = 62f;
        public float menuHeight = 34f;
        float menuBlend = -1f, menuAngle = 250f;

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
