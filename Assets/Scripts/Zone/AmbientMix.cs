using UnityEngine;

/// <summary>
/// Middleware-agnostic mixing math for the ambient zone. Pure functions, unit-testable.
/// </summary>
public static class AmbientMix
{
    // ---------- Step 6c-1 ----------

    /// <summary>
    /// Equal-power split across sources, weighted by inverse-square distance:
    /// w_i = 1 / max(d_i, minDistance)^2,  gain_i = sqrt(w_i / Σw).
    /// Guarantees Σ gain_i² = 1 (total power equals one source), and a far second source contributes little.
    /// </summary>
    /// <param name="distances">Listener-to-source distances; only the first <paramref name="count"/> are used.</param>
    /// <param name="gains">Output; first <paramref name="count"/> entries are written.</param>
    /// <param name="minDistance">Distances below this are clamped, so d → 0 can't blow the weight up to infinity.</param>
    public static void ComputeEnergyGains(float[] distances, int count, float[] gains, float minDistance)
    {
        var sum = 0f;
        for (var i = 0; i < count; i++)
        {
            var safeDistance = Mathf.Max(distances[i], minDistance);
            var weight = 1f / (safeDistance * safeDistance);
            
            gains[i] = weight;
            sum += weight;
        }

        for (var j = 0; j < count; j++)
        {
            var gain = Mathf.Sqrt(gains[j] / sum);
            gains[j] = gain;
        }
    }

    // ---------- Step 6d ----------

    /// <summary>
    /// spatialBlend (0 = 2D, 1 = 3D) across a band around the boundary, eased with smoothstep.
    /// signedDistance: negative inside (−distance to the nearest edge), positive outside (+distance to the nearest source).
    /// Fully 2D at ≤ −innerWidth, fully 3D at ≥ +outerWidth. Both widths 0 → hard switch (boundary itself counts as inside).
    /// </summary>
    public static float TransitionBlend(float signedDistance, float innerWidth, float outerWidth)
    {
        if (innerWidth == 0f && outerWidth == 0f)
        {
            return signedDistance > 0f ? 1f : 0f;
        }
        
        var x = (signedDistance + innerWidth) / (innerWidth + outerWidth);
        x = Mathf.Clamp01(x);

        var blend = Mathf.SmoothStep(0, 1, x);
        return blend;
    }
}
