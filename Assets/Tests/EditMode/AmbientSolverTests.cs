using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Boundary behaviour: put the listener a hair outside and a hair inside the same edge,
/// and check that nothing the emitter receives jumps — blend, 3D direction, per-slot gain.
/// </summary>
public class AmbientSolverTests
{
    const float Hair = 0.01f;   // distance from the edge on either side

    static readonly Vector2[] Square2 = { new(0, 0), new(2, 0), new(2, 2), new(0, 2) };
    static readonly Vector2[] Square10 = { new(-5, -5), new(5, -5), new(5, 5), new(-5, 5) };
    static readonly Vector2[] UShape = { new(0, 0), new(3, 0), new(3, 2), new(2, 2), new(2, 1), new(1, 1), new(1, 2), new(0, 2) };

    // Fresh solver with default settings, solved at p.
    static AmbientSolver Solve(Vector2[] poly, Vector2 p)
    {
        var solver = new AmbientSolver();
        solver.Solve(poly, PolygonGeometry.IsConvex(poly) ? 1 : 2, p);
        return solver;
    }

    // Direction the listener hears source i from.
    static Vector2 Dir(AmbientSolver s, Vector2 listener, int i) => (s.GetSource(i).point - listener).normalized;

    // Gain the emitter would give slot i (0 if the slot is unused).
    static float SlotGain(AmbientSolver s, int i) => i < s.SourceCount ? s.GetSource(i).gain : 0f;

    // ---------- sanity: the two ends of the band ----------

    [Test]
    public void DeepInside_IsPure2D()
    {
        var s = Solve(Square10, Vector2.zero);
        Assert.That(s.Inside, Is.True);
        Assert.That(s.SpatialBlend, Is.EqualTo(0f));
        Assert.That(s.SourceCount, Is.EqualTo(0));
    }

    [Test]
    public void FarOutside_IsPure3D()
    {
        var s = Solve(Square2, new Vector2(1f, -5f));
        Assert.That(s.Inside, Is.False);
        Assert.That(s.SpatialBlend, Is.EqualTo(1f).Within(1e-4f));
        Assert.That(s.SourceCount, Is.EqualTo(1));
    }

    // ---------- crossing an edge: out = a hair outside, in = a hair inside ----------

    [Test]
    public void Crossing_SquareEdge_BlendIsContinuous()
    {
        var outS = Solve(Square2, new Vector2(1f, -Hair));
        var inS = Solve(Square2, new Vector2(1f, Hair));
        Assert.That(Mathf.Abs(outS.SpatialBlend - inS.SpatialBlend), Is.LessThan(0.02f));
    }

    [Test]
    public void Crossing_SquareEdge_3DDirectionDoesNotFlip()
    {
        var pOut = new Vector2(1f, -Hair);
        var pIn = new Vector2(1f, Hair);
        var outS = Solve(Square2, pOut);
        var inS = Solve(Square2, pIn);
        Assert.That(inS.SourceCount, Is.GreaterThan(0), "inside the band there must be a 3D part");
        var dot = Vector2.Dot(Dir(outS, pOut, 0), Dir(inS, pIn, 0));
        Assert.That(dot, Is.GreaterThan(0.9f), $"outside hears it from {Dir(outS, pOut, 0)}, inside from {Dir(inS, pIn, 0)}");
    }

    [Test]
    public void Crossing_UOuterWall_3DDirectionDoesNotFlip()
    {
        // The U sits to the listener's right; walk right through its left outer wall (x = 0).
        var pOut = new Vector2(-Hair, 1f);
        var pIn = new Vector2(Hair, 1f);
        var outS = Solve(UShape, pOut);
        var inS = Solve(UShape, pIn);
        Assert.That(inS.SourceCount, Is.GreaterThan(0), "inside the band there must be a 3D part");
        var dot = Vector2.Dot(Dir(outS, pOut, 0), Dir(inS, pIn, 0));
        Assert.That(dot, Is.GreaterThan(0.9f), $"outside hears it from {Dir(outS, pOut, 0)}, inside from {Dir(inS, pIn, 0)}");
    }

    [Test]
    public void Crossing_FromUNotchIntoArm_SlotGainsAreContinuous()
    {
        // Outside in the notch, right next to its left wall (x = 1): two sources (left wall + notch floor).
        // Step through that wall into the left arm: one source. The second slot must already be ~silent.
        var outS = Solve(UShape, new Vector2(1f + Hair, 1.5f));
        var inS = Solve(UShape, new Vector2(1f - Hair, 1.5f));
        Assert.That(outS.SourceCount, Is.EqualTo(2), "precondition: both notch walls are heard from outside");
        for (var slot = 0; slot < AmbientSolver.MaxSourceCount; ++slot)
        {
            Assert.That(Mathf.Abs(SlotGain(outS, slot) - SlotGain(inS, slot)), Is.LessThan(0.05f),
                $"slot {slot}: outside gain {SlotGain(outS, slot):0.000}, inside gain {SlotGain(inS, slot):0.000}");
        }
    }
}
