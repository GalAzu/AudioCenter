using UnityEngine;

namespace AudioCenter.Demo
{
    /// <summary>A pickup that comes back after a few seconds.</summary>
    [AddComponentMenu("")]
    public sealed class DemoCoin : MonoBehaviour
    {
        [SerializeField] SoundEvent sound;
        [SerializeField] Transform visual;
        [SerializeField] float returnAfter = 4f;

        Vector3 fullSize;
        float hiddenFor;
        bool taken;

        void Awake() => fullSize = visual.localScale;

        void Take(Component other)
        {
            if (taken || !other.CompareTag("Player")) return;
            taken = true;
            hiddenFor = 0f;
            sound.Play(transform.position);
        }

        void OnTriggerEnter(Collider other) => Take(other);
        void OnTriggerEnter2D(Collider2D other) => Take(other);

        void Update()
        {
            if (taken && (hiddenFor += Time.deltaTime) > returnAfter) taken = false;
            visual.localScale = Vector3.Lerp(visual.localScale, taken ? Vector3.zero : fullSize, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }
    }
}
