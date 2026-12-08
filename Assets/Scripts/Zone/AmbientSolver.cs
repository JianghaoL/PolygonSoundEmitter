using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One source as the solver sees it: still on the 2D polygon plane, before the zone lifts it into the world.
/// </summary>
public struct AmbientSource2D
{
    public Vector2 point;
    public float distance;
    public float gain;
}

/// <summary>
/// Everything the zone decides per frame — inside/outside, 2D↔3D blend, source positions and gains —
/// as a plain C# object with no scene dependency, so boundary behaviour can be unit-tested.
/// Owns its buffers: no allocation per Solve().
/// </summary>
public class AmbientSolver
{
    /// <summary>See PolygonAmbientZone.innerBlendWidth. The zone overwrites this from the Inspector every frame.</summary>
    public float InnerBlendWidth = 2f;

    /// <summary>See PolygonAmbientZone.outerBlendWidth. The zone overwrites this from the Inspector every frame.</summary>
    public float OuterBlendWidth = 2f;

    /// <summary>Distances below this are clamped when splitting gain between sources (see AmbientMix.ComputeEnergyGains).</summary>
    public float MinGainDistance = 0.01f;

    public const int MaxSourceCount = 2;

    private readonly SourceCandidate[] candidates = new SourceCandidate[MaxSourceCount];
    private readonly float[] distanceBuffer = new float[MaxSourceCount];
    private readonly float[] gainBuffer = new float[MaxSourceCount];
    private readonly AmbientSource2D[] sources = new AmbientSource2D[MaxSourceCount];

    public bool Inside { get; private set; }
    public float SignedDistance { get; private set; }   // < 0 inside, > 0 outside
    public float SpatialBlend { get; private set; }     // 0 = 2D, 1 = 3D
    public int SourceCount { get; private set; }        // 0 = deep inside (pure 2D)

    public AmbientSource2D GetSource(int i) => sources[i];

    public void Solve(IReadOnlyList<Vector2> poly, int maxSources, Vector2 listener)
    {
        Inside = PolygonGeometry.ContainsPoint(poly, listener);

        if (Inside)
        {
            var edge = PolygonGeometry.ClosestPointOnBoundary(poly, listener, out var edgeDistance);
            SignedDistance = -edgeDistance;
            SpatialBlend = AmbientMix.TransitionBlend(SignedDistance, InnerBlendWidth, OuterBlendWidth);
            SourceCount = 0;

            if (SpatialBlend > 0f)
            {
                // The 3D part of the sound while inside the band.
                sources[0] = new AmbientSource2D { point = listener + (listener - edge), distance = edgeDistance, gain = 1f };
                SourceCount = 1;
            }
            return;
        }

        var count = PolygonGeometry.FindSources(poly, listener, candidates, maxSources);
        SignedDistance = count > 0 ? candidates[0].distance : 0f;
        SpatialBlend = AmbientMix.TransitionBlend(SignedDistance, InnerBlendWidth, OuterBlendWidth);

        for (var i = 0; i < count; i++)
        {
            distanceBuffer[i] = candidates[i].distance;
        }
        AmbientMix.ComputeEnergyGains(distanceBuffer, count, gainBuffer, MinGainDistance);

        for (var i = 0; i < count; i++)
        {
            sources[i] = new AmbientSource2D { point = candidates[i].point, distance = candidates[i].distance, gain = gainBuffer[i] };
        }
        SourceCount = count;
    }
}
