using UnityEngine;

namespace AnimeMaze
{
    /// <summary>Camera-relative third-person movement with run and jump, driving the chibi animation.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public float walkSpeed = 4.2f;
        public float runSpeed = 7.2f;
        public float jumpHeight = 1.2f;
        public float gravity = -22f;
        public float turnSpeed = 14f;
        public float boundaryRadius = 62f;
        public Transform cameraTransform;
        public bool canMove = true;

        CharacterController cc;
        ChibiCharacter chibi;
        Vector3 planarVel;
        float vy, stepTimer;
        Vector3 spawnPos;
        Quaternion spawnRot;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            chibi = GetComponent<ChibiCharacter>();
            spawnPos = transform.position;
            spawnRot = transform.rotation;
        }

        void Start()
        {
            if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 input = canMove ? GameInput.Move() : Vector2.zero;

            Vector3 fwd = cameraTransform ? Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 0.0001f && cameraTransform) fwd = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 wish = Vector3.ClampMagnitude(fwd * input.y + right * input.x, 1f);

            float speed = canMove && GameInput.Run() ? runSpeed : walkSpeed;
            planarVel = Vector3.MoveTowards(planarVel, wish * speed, 40f * dt);

            if (wish.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(wish), 1f - Mathf.Exp(-turnSpeed * dt));

            bool grounded = cc.isGrounded;
            if (grounded && vy < 0f) vy = -2f;
            if (grounded && canMove && GameInput.Jump()) { vy = Mathf.Sqrt(2f * jumpHeight * -gravity); GameAudio.Jump(); }
            vy += gravity * dt;

            cc.Move((planarVel + Vector3.up * vy) * dt);

            // footsteps: faster when running
            float spd = planarVel.magnitude;
            if (grounded && spd > 0.8f)
            {
                stepTimer -= dt * spd;
                if (stepTimer <= 0f) { stepTimer = 2.3f; GameAudio.Step(); }
            }
            else stepTimer = 0.4f;

            Vector3 p = transform.position;
            Vector3 flat = new Vector3(p.x, 0, p.z);
            if (flat.magnitude > boundaryRadius)
            {
                flat = flat.normalized * boundaryRadius;
                Teleport(new Vector3(flat.x, p.y, flat.z), transform.rotation);
            }
            if (p.y < -20f) Teleport(spawnPos, spawnRot);

            if (chibi)
            {
                chibi.moveAmount = planarVel.magnitude / runSpeed;
                chibi.grounded = cc.isGrounded;
                chibi.verticalVelocity = vy;
            }
        }

        public void Teleport(Vector3 pos, Quaternion rot)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            cc.enabled = true;
            planarVel = Vector3.zero;
            vy = 0f;
        }
    }
}
