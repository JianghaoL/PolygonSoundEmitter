using System.Collections.Generic;
using UnityEngine;

public interface IAmbientEmitter
{
    /// <summary>
    /// Play the associated audio event.
    /// </summary>
    void Play();
    
    /// <summary>
    /// Stop the associated audio event.
    /// </summary>
    void Stop();
    
    /// <summary>
    /// Update the emitters.
    /// </summary>
    /// <param name="sources">0 when deep inside (pure 2D); 1 inside the transition band (nearest edge point); 1 or 2 outside</param>
    /// <param name="spatialBlend">0 = 2D, 1 = 3D</param>
    void UpdateEmitters(IReadOnlyList<AmbientEmitterSource> sources, float spatialBlend);
}

public readonly struct AmbientEmitterSource
{
    public readonly Vector3 position;
    public readonly float distance;

    /// <summary>
    /// Linear gain (0..1) for this source, computed by the zone so every backend splits energy the same way.
    /// Applied on top of the middleware's own distance attenuation.
    /// </summary>
    public readonly float gain;

    public AmbientEmitterSource(Vector3 position, float distance, float gain)
    {
        this.position = position;
        this.distance = distance;
        this.gain = gain;
    }
}