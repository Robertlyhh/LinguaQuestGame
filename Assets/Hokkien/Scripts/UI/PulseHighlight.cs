using UnityEngine;

namespace Hokkien.UI
{
    public class PulseHighlight : MonoBehaviour
    {
        [SerializeField] private float pulseSpeed = 2f;
        [SerializeField] private float minScale = 0.95f;
        [SerializeField] private float maxScale = 1.05f;

        private Vector3 baseScale;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        private void OnEnable()
        {
            transform.localScale = baseScale;
        }

        private void Update()
        {
            float t = (Mathf.Sin(Time.unscaledTime * pulseSpeed) + 1f) * 0.5f;
            float scale = Mathf.Lerp(minScale, maxScale, t);
            transform.localScale = baseScale * scale;
        }

        private void OnDisable()
        {
            transform.localScale = baseScale;
        }
    }
}
