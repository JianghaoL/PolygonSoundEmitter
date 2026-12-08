using UnityEngine;

/// <summary>
/// Middleware-agnostic "where is the listener".
/// Each audio backend (Unity / Wwise / FMOD) supplies its own implementation, so the zone measures distances
/// from the same listener the middleware uses for attenuation and panning — without the zone knowing which middleware it is.
/// </summary>
public interface IListenerProvider
{
    /// <summary>
    /// World position of the listener. False if there is no listener right now (e.g. not spawned yet).
    /// </summary>
    bool TryGetListenerPosition(out Vector3 position);
}
