using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// IAmbientEmitter for Unity's built-in AudioSource.
/// Owns two child AudioSources ("slots"). Both always play the same loop, sample-aligned;
/// a slot that isn't needed is muted, never stopped — so it can fade back in without restarting the loop.
/// </summary>
public class UnityNativeEmitter : MonoBehaviour, IAmbientEmitter
{
    [SerializeField] private AudioClip clip;
    [SerializeField] private AudioMixerGroup output;
    [SerializeField, Range(0f, 1f)] private float volume = 1f;

    [Header("3D attenuation")]
    [SerializeField] private AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;
    [SerializeField] private float minDistance = 1f;
    [SerializeField] private float maxDistance = 50f;

    private const int SlotCount = 2;

    /// <summary>Seconds ahead to schedule the start, so the audio thread can start both slots on the same sample.</summary>
    private const double ScheduleLeadTime = 0.1;

    private AudioSource[] slots;

    // ---------- Step 6c-2 ----------

    /// <summary>
    /// Create the slots on first use. Lazy on purpose: the zone may call Play() before this component's Awake has run.
    /// </summary>
    private void EnsureSlots()
    {
        if (slots != null) return;
        slots = new AudioSource[SlotCount];
        for (var i = 0; i < slots.Length; i++)
        {
            slots[i] = CreateSlot(i);
        }
    }

    // ReSharper disable Unity.PerformanceAnalysis
    /// <summary>
    /// New child GameObject "Slot {index}" with a looping, non-autoplaying, doppler-free AudioSource.
    /// </summary>
    private AudioSource CreateSlot(int index)
    {
        var o = new GameObject($"Slot {index}");
        o.transform.SetParent(transform, false);
        
        var source = o.AddComponent<AudioSource>();
        source.clip = clip;
        source.outputAudioMixerGroup = output;
        source.loop = true;
        source.playOnAwake = false;
        source.dopplerLevel = 0f;
        source.rolloffMode = rolloffMode;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.volume = 0f;
        return source;
    }

    public void Play()
    {
        EnsureSlots();
        
        var startTime = AudioSettings.dspTime + ScheduleLeadTime;
        foreach (var s in slots)
        {
            s.PlayScheduled(startTime);
        }
    }

    public void Stop()
    {
        if (slots == null) return;
        foreach (var s in slots)
        {
            s.Stop();
        }
    }

    /// <summary>
    /// Inside (sources.Count == 0): slot 0 plays 2D at full volume, slot 1 muted.
    /// Outside: slot i sits at sources[i].position with volume * sources[i].gain; slots beyond sources.Count muted.
    /// </summary>
    public void UpdateEmitters(IReadOnlyList<AmbientEmitterSource> sources, float spatialBlend)
    {
        EnsureSlots();
        if (sources.Count == 0) // Inside the polygon
        {
            slots[0].spatialBlend = spatialBlend;
            slots[0].volume = volume;

            slots[1].volume = 0f;

            return;
        }

        for (var i = 0; i < SlotCount; i++)
        {
            if (i < sources.Count)
            {
                var s = slots[i];
                var source = sources[i];
                s.transform.position = source.position;
                s.spatialBlend = spatialBlend;
                s.volume = volume * source.gain;
            }
            else
            {
                slots[i].volume = 0f;
            }
        }
    }
}
