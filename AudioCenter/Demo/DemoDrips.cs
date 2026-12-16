using UnityEngine;

namespace AudioCenter.Demo
{
    /// <summary>Water drops at random moments around one place.</summary>
    [AddComponentMenu("")]
    public sealed class DemoDrips : MonoBehaviour
    {
        [SerializeField] SoundEvent sound;
        [SerializeField] Vector2 interval = new Vector2(0.5f, 2f);

        float wait;

        void Update()
        {
            if ((wait -= Time.deltaTime) > 0f) return;
            wait = Random.Range(interval.x, interval.y);
            var off = Random.insideUnitCircle * 2f;
            sound.Play(transform.position + (sound.space == SpaceMode.World2D ? new Vector3(off.x, off.y) : new Vector3(off.x, 0f, off.y)));
        }
    }
}
