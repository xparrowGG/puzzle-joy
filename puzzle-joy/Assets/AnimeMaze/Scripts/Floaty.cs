using UnityEngine;

namespace AnimeMaze
{
    /// <summary>Gentle bob + spin for collectibles.</summary>
    public class Floaty : MonoBehaviour
    {
        public float bobHeight = 0.25f;
        public float bobSpeed = 1.6f;
        public float spinSpeed = 60f;
        Vector3 basePos;
        float offset;

        void Start()
        {
            basePos = transform.localPosition;
            offset = Random.value * 10f;
        }

        void Update()
        {
            transform.localPosition = basePos + Vector3.up * Mathf.Sin((Time.time + offset) * bobSpeed) * bobHeight;
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }
    }
}
