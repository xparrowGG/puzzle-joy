using UnityEngine;

namespace AnimeMaze
{
    /// <summary>
    /// Fixed third-person camera: stays close behind the player, low enough that the hedges block the view,
    /// so nobody can look over the maze. The mouse / Q,E / touch only turn it around the player (small tilt range).
    /// The top-down map view is only switched on by the GameManager (10 s at the start, 5 s peeks every 2 minutes).
    /// </summary>
    public class OrbitCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 4.6f;
        public float yaw;
        public float pitch = 12f;
        public float minPitch = 2f;
        public float maxPitch = 20f;
        public float lookHeight = 1.5f;
        public float collisionRadius = 0.3f;
        public float mapHeight = 92f;
        [Tooltip("Set by the GameManager only")]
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
            if (!mapView && !menuOrbit && Time.timeScale > 0f)
            {
                Vector2 look = GameInput.Look();
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }

            float kAng = 1f - Mathf.Exp(-(GameManager.MouseCaptured ? 28f : 10f) * dt); // mouse look: responsive
            smoothYaw = Mathf.LerpAngle(smoothYaw, yaw, kAng);
            smoothPitch = Mathf.Lerp(smoothPitch, pitch, kAng);

            Quaternion rot = Quaternion.Euler(smoothPitch, smoothYaw, 0);
            Vector3 focus = target.position + Vector3.up * lookHeight;

            // keep the camera inside the corridor: pull it in when a hedge is between it and the player
            float want = distance;
            if (Physics.SphereCast(focus, collisionRadius, -(rot * Vector3.forward), out RaycastHit hit, distance,
                    ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(target))
                want = Mathf.Max(0.8f, hit.distance - 0.05f);
            smoothDist = want < smoothDist ? want : Mathf.Lerp(smoothDist, want, 1f - Mathf.Exp(-6f * dt));
            Vector3 followPos = focus - rot * Vector3.forward * smoothDist;

            mapBlend = Mathf.MoveTowards(mapBlend, mapView ? 1f : 0f, dt * 1.6f);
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

        /// <summary>Jump straight to the map view (used for the start overview, so it doesn't fly in from the menu).</summary>
        public void SnapToMap()
        {
            mapView = true; mapBlend = 1f;
        }

        public void SnapBehindTarget()
        {
            if (!target) return;
            yaw = smoothYaw = target.eulerAngles.y;
            pitch = smoothPitch = 12f;
            smoothDist = distance;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            transform.position = target.position + Vector3.up * lookHeight - rot * Vector3.forward * distance;
            transform.rotation = rot;
        }
    }
}
