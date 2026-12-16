using UnityEngine;

namespace AudioCenter.Demo
{
    /// <summary>Follows the player without turning, so left on screen is always left in the headphones.</summary>
    [AddComponentMenu("")]
    public sealed class DemoEars : MonoBehaviour
    {
        [SerializeField] Transform follow;

        void LateUpdate() => transform.position = follow.position;
    }
}
