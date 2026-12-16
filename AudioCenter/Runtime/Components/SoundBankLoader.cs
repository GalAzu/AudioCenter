using UnityEngine;

namespace AudioCenter
{
    /// <summary>Loads a sound bank with this object and frees it afterwards. Place one in each level.</summary>
    [AddComponentMenu("Audio Center/Sound Bank Loader")]
    public sealed class SoundBankLoader : MonoBehaviour
    {
        [SerializeField] SoundBank bank;
        [SerializeField] bool unloadWhenDestroyed = true;

        void Awake() { if (bank != null) bank.Load(); }
        void OnDestroy() { if (bank != null && unloadWhenDestroyed) bank.Unload(); }
    }
}
