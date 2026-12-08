using UnityEngine;

/// <summary>
/// IListenerProvider for Unity's built-in audio.
/// Uses <see cref="overrideTarget"/> if set, otherwise the first AudioListener in the scene (cached after the first lookup).
/// One provider can be shared by every zone in the scene.
/// </summary>
public class UnityAudioListenerProvider : MonoBehaviour, IListenerProvider
{
    [Tooltip("Optional. Use this transform as the listener instead of searching for an AudioListener.")]
    [SerializeField] private Transform overrideTarget;

    private Transform cachedListener;

    public bool TryGetListenerPosition(out Vector3 position)
    {
        if (overrideTarget)
        {
            position = overrideTarget.position;
            return true;
        }

        if (!cachedListener)
        {
            var l = FindAnyObjectByType<AudioListener>();
            if (l) cachedListener = l.transform;
        }

        if (!cachedListener)
        {
            position = default;
            return false;
        }

        position = cachedListener.position;
        return true;
    }
}
