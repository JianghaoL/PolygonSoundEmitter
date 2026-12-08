using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class PolygonGeometryTests
{
    const float Eps = 1e-4f;

    static void AssertVec(Vector2 expected, Vector2 actual)
    {
        Assert.That(actual.x, Is.EqualTo(expected.x).Within(Eps), $"x: expected {expected}, got {actual}");
        Assert.That(actual.y, Is.EqualTo(expected.y).Within(Eps), $"y: expected {expected}, got {actual}");
    }

    // ---------- Step 1: ClosestPointOnSegment ----------

    [Test]
    public void ClosestPoint_ProjectsOntoEdgeInterior()
    {
        var q = PolygonGeometry.ClosestPointOnSegment(new Vector2(0, 0), new Vector2(10, 0), new Vector2(3, 5), out float t);
        AssertVec(new Vector2(3, 0), q);
        Assert.That(t, Is.EqualTo(0.3f).Within(Eps));
    }

    [Test]
    public void ClosestPoint_BeforeA_ClampsToA()
    {
        var q = PolygonGeometry.ClosestPointOnSegment(new Vector2(0, 0), new Vector2(10, 0), new Vector2(-4, 2), out float t);
        AssertVec(new Vector2(0, 0), q);
        Assert.That(t, Is.EqualTo(0f).Within(Eps));
    }

    [Test]
    public void ClosestPoint_AfterB_ClampsToB()
    {
        var q = PolygonGeometry.ClosestPointOnSegment(new Vector2(0, 0), new Vector2(10, 0), new Vector2(15, -3), out float t);
        AssertVec(new Vector2(10, 0), q);
        Assert.That(t, Is.EqualTo(1f).Within(Eps));
    }

    [Test]
    public void ClosestPoint_DiagonalSegment()
    {
        var q = PolygonGeometry.ClosestPointOnSegment(new Vector2(0, 0), new Vector2(4, 4), new Vector2(4, 0), out float t);
        AssertVec(new Vector2(2, 2), q);
        Assert.That(t, Is.EqualTo(0.5f).Within(Eps));
    }

    [Test]
    public void ClosestPoint_PointAlreadyOnSegment_ReturnsItself()
    {
        var q = PolygonGeometry.ClosestPointOnSegment(new Vector2(0, 0), new Vector2(10, 0), new Vector2(7, 0), out float t);
        AssertVec(new Vector2(7, 0), q);
        Assert.That(t, Is.EqualTo(0.7f).Within(Eps));
    }

    [Test]
    public void ClosestPoint_DegenerateSegment_ReturnsAWithoutNaN()
    {
        var a = new Vector2(2, 3);
        var q = PolygonGeometry.ClosestPointOnSegment(a, a, new Vector2(5, 7), out float t);
        Assert.That(float.IsNaN(q.x) || float.IsNaN(q.y) || float.IsNaN(t), Is.False, "result must not be NaN");
        AssertVec(a, q);
        Assert.That(t, Is.EqualTo(0f).Within(Eps));
    }

    // ---------- Step 2: Cross / SignedArea / IsConvex ----------

    static readonly Vector2[] SquareCCW = { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
    static readonly Vector2[] SquareCW  = { new(0, 0), new(0, 1), new(1, 1), new(1, 0) };
    static readonly Vector2[] Triangle  = { new(0, 0), new(4, 0), new(0, 3) };
    // L shape, CCW, area 3
    static readonly Vector2[] LShape    = { new(0, 0), new(2, 0), new(2, 1), new(1, 1), new(1, 2), new(0, 2) };
    // U shape (notch open at the top), CCW
    static readonly Vector2[] UShape    = { new(0, 0), new(3, 0), new(3, 2), new(2, 2), new(2, 1), new(1, 1), new(1, 2), new(0, 2) };
    // Square with an extra collinear vertex on the bottom edge
    static readonly Vector2[] SquareWithCollinear = { new(0, 0), new(1, 0), new(2, 0), new(2, 2), new(0, 2) };

    [Test]
    public void Cross_Signs()
    {
        Assert.That(PolygonGeometry.Cross(new Vector2(1, 0), new Vector2(0, 1)), Is.EqualTo(1f).Within(Eps));
        Assert.That(PolygonGeometry.Cross(new Vector2(0, 1), new Vector2(1, 0)), Is.EqualTo(-1f).Within(Eps));
        Assert.That(PolygonGeometry.Cross(new Vector2(2, 2), new Vector2(3, 3)), Is.EqualTo(0f).Within(Eps));
        Assert.That(PolygonGeometry.Cross(new Vector2(3, 1), new Vector2(2, 5)), Is.EqualTo(13f).Within(Eps));
    }

    [Test]
    public void SignedArea_SquareCCW_IsPositiveOne()
        => Assert.That(PolygonGeometry.SignedArea(SquareCCW), Is.EqualTo(1f).Within(Eps));

    [Test]
    public void SignedArea_SquareCW_IsNegativeOne()
        => Assert.That(PolygonGeometry.SignedArea(SquareCW), Is.EqualTo(-1f).Within(Eps));

    [Test]
    public void SignedArea_Triangle()
        => Assert.That(PolygonGeometry.SignedArea(Triangle), Is.EqualTo(6f).Within(Eps));

    [Test]
    public void SignedArea_LShape()
        => Assert.That(PolygonGeometry.SignedArea(LShape), Is.EqualTo(3f).Within(Eps));

    [Test]
    public void IsConvex_ConvexShapes_BothWindings()
    {
        Assert.That(PolygonGeometry.IsConvex(SquareCCW), Is.True, "square CCW");
        Assert.That(PolygonGeometry.IsConvex(SquareCW), Is.True, "square CW");
        Assert.That(PolygonGeometry.IsConvex(Triangle), Is.True, "triangle");
    }

    [Test]
    public void IsConvex_ConcaveShapes()
    {
        Assert.That(PolygonGeometry.IsConvex(LShape), Is.False, "L shape");
        Assert.That(PolygonGeometry.IsConvex(UShape), Is.False, "U shape");
        Assert.That(PolygonGeometry.IsConvex(new List<Vector2>(LShape).ToArrayReversed()), Is.False, "L shape CW");
    }

    [Test]
    public void IsConvex_IgnoresCollinearVertex()
        => Assert.That(PolygonGeometry.IsConvex(SquareWithCollinear), Is.True);

    [Test]
    public void IsConvex_TooFewVertices_IsFalse()
        => Assert.That(PolygonGeometry.IsConvex(new[] { new Vector2(0, 0), new Vector2(1, 0) }), Is.False);

    [Test]
    public void IsConvex_IgnoresCollinearVertex_CW()
    {
        var cw = (Vector2[])SquareWithCollinear.Clone();
        System.Array.Reverse(cw);
        Assert.That(PolygonGeometry.IsConvex(cw), Is.True);
    }

    // ---------- Step 3: ContainsPoint ----------

    static readonly Vector2[] Square2 = { new(0, 0), new(2, 0), new(2, 2), new(0, 2) };
    // Diamond: a horizontal ray through its middle passes exactly through vertices (0,1) and (2,1)
    static readonly Vector2[] Diamond = { new(1, 0), new(2, 1), new(1, 2), new(0, 1) };

    [TestCase(1f, 1f, true,   TestName = "Contains_Square_Center")]
    [TestCase(3f, 1f, false,  TestName = "Contains_Square_Right")]
    [TestCase(-1f, 1f, false, TestName = "Contains_Square_Left")]
    [TestCase(1f, 3f, false,  TestName = "Contains_Square_Above")]
    public void Contains_Square(float x, float y, bool expected)
        => Assert.That(PolygonGeometry.ContainsPoint(Square2, new Vector2(x, y)), Is.EqualTo(expected));

    [Test]
    public void Contains_SquareCW_Center()
    {
        var cw = (Vector2[])Square2.Clone();
        System.Array.Reverse(cw);
        Assert.That(PolygonGeometry.ContainsPoint(cw, new Vector2(1, 1)), Is.True);
    }

    [TestCase(1.5f, 1.5f, false, TestName = "Contains_U_InNotch_IsOutside")]
    [TestCase(1.5f, 0.5f, true,  TestName = "Contains_U_BottomBar")]
    [TestCase(0.5f, 1.5f, true,  TestName = "Contains_U_LeftArm")]
    [TestCase(2.5f, 1.5f, true,  TestName = "Contains_U_RightArm")]
    [TestCase(1.5f, 3f, false,   TestName = "Contains_U_AboveNotch")]
    [TestCase(0.5f, 1f, true,    TestName = "Contains_U_RayRunsAlongNotchFloor")]
    public void Contains_UShape(float x, float y, bool expected)
        => Assert.That(PolygonGeometry.ContainsPoint(UShape, new Vector2(x, y)), Is.EqualTo(expected));

    [TestCase(0.5f, 1f, true,  TestName = "Contains_Diamond_RayThroughVertex_Inside")]
    [TestCase(-1f, 1f, false,  TestName = "Contains_Diamond_RayThroughTwoVertices_Outside")]
    public void Contains_Diamond(float x, float y, bool expected)
        => Assert.That(PolygonGeometry.ContainsPoint(Diamond, new Vector2(x, y)), Is.EqualTo(expected));

    [TestCase(1f, 0f,   TestName = "Contains_OnEdge_IsInside")]
    [TestCase(0f, 0f,   TestName = "Contains_OnVertex_IsInside")]
    public void Contains_Boundary_Square(float x, float y)
        => Assert.That(PolygonGeometry.ContainsPoint(Square2, new Vector2(x, y)), Is.True);

    [Test]
    public void Contains_OnNotchWall_IsInside()
        => Assert.That(PolygonGeometry.ContainsPoint(UShape, new Vector2(1f, 1.5f)), Is.True);

    // ---------- Step 4: SegmentsIntersect / IsSimple ----------

    // Each case is also checked with the two segments swapped and with both segments reversed.
    static void AssertIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool expected)
    {
        Assert.That(PolygonGeometry.SegmentsIntersect(a, b, c, d), Is.EqualTo(expected), "AB vs CD");
        Assert.That(PolygonGeometry.SegmentsIntersect(c, d, a, b), Is.EqualTo(expected), "CD vs AB (swapped)");
        Assert.That(PolygonGeometry.SegmentsIntersect(b, a, d, c), Is.EqualTo(expected), "BA vs DC (reversed)");
    }

    [Test] public void Intersect_XCross()
        => AssertIntersect(new(0, 0), new(2, 2), new(0, 2), new(2, 0), true);

    [Test] public void Intersect_Parallel_NoHit()
        => AssertIntersect(new(0, 0), new(2, 0), new(0, 1), new(2, 1), false);

    [Test] public void Intersect_CDStraddlesLineAB_ButABTooShort()
        => AssertIntersect(new(0, 0), new(2, 0), new(3, -1), new(3, 1), false);

    [Test] public void Intersect_BothOnSameSide_NoHit()
        => AssertIntersect(new(0, 0), new(2, 0), new(1, 1), new(1, 0.5f), false);

    [Test] public void Intersect_TJunction_Touches()
        => AssertIntersect(new(0, 0), new(2, 0), new(1, 0), new(1, 1), true);

    [Test] public void Intersect_SharedEndpoint_Touches()
        => AssertIntersect(new(0, 0), new(1, 0), new(1, 0), new(1, 1), true);

    [Test] public void Intersect_CollinearOverlap()
        => AssertIntersect(new(0, 0), new(2, 0), new(1, 0), new(3, 0), true);

    [Test] public void Intersect_CollinearDisjoint()
        => AssertIntersect(new(0, 0), new(1, 0), new(2, 0), new(3, 0), false);

    static readonly Vector2[] Bowtie    = { new(0, 0), new(2, 2), new(2, 0), new(0, 2) };
    static readonly Vector2[] Pentagram = { new(0, 3), new(1.8f, -2.4f), new(-2.9f, 0.9f), new(2.9f, 0.9f), new(-1.8f, -2.4f) };

    [Test]
    public void IsSimple_ValidShapes()
    {
        Assert.That(PolygonGeometry.IsSimple(Square2), Is.True, "square");
        Assert.That(PolygonGeometry.IsSimple(Triangle), Is.True, "triangle");
        Assert.That(PolygonGeometry.IsSimple(LShape), Is.True, "L shape");
        Assert.That(PolygonGeometry.IsSimple(UShape), Is.True, "U shape");
    }

    [Test]
    public void IsSimple_SelfIntersecting()
    {
        Assert.That(PolygonGeometry.IsSimple(Bowtie), Is.False, "bowtie");
        Assert.That(PolygonGeometry.IsSimple(Pentagram), Is.False, "pentagram");
    }

    [Test]
    public void IsSimple_TooFewVertices_IsFalse()
        => Assert.That(PolygonGeometry.IsSimple(new[] { new Vector2(0, 0), new Vector2(1, 0) }), Is.False);

    // ---------- Step 5a: IsVisible ----------

    [Test] public void Visible_Square_NearEdge()
        => Assert.That(PolygonGeometry.IsVisible(Square2, new Vector2(1, -1), new Vector2(1, 0)), Is.True);

    [Test] public void Visible_Square_FarEdge_IsBlocked()
        => Assert.That(PolygonGeometry.IsVisible(Square2, new Vector2(1, -1), new Vector2(1, 2)), Is.False);

    [Test] public void Visible_Square_Corner()
        => Assert.That(PolygonGeometry.IsVisible(Square2, new Vector2(3, 3), new Vector2(2, 2)), Is.True);

    [Test] public void Visible_Square_AlongEdgeExtension()
        => Assert.That(PolygonGeometry.IsVisible(Square2, new Vector2(3, 0), new Vector2(2, 0)), Is.True);

    [Test] public void Visible_ListenerAlmostOnBoundary()
        => Assert.That(PolygonGeometry.IsVisible(Square2, new Vector2(1, -0.0005f), new Vector2(1, 0)), Is.True);

    // Listener standing in the U's notch
    [TestCase(1f, 1.7f, true,    TestName = "Visible_UNotch_LeftWall")]
    [TestCase(2f, 1.7f, true,    TestName = "Visible_UNotch_RightWall")]
    [TestCase(1.4f, 1f, true,    TestName = "Visible_UNotch_Floor")]
    [TestCase(1.4f, 0f, false,   TestName = "Visible_UNotch_OuterBottom_IsBlocked")]
    [TestCase(3f, 1.7f, false,   TestName = "Visible_UNotch_OuterRight_IsBlocked")]
    public void Visible_UNotch(float qx, float qy, bool expected)
        => Assert.That(PolygonGeometry.IsVisible(UShape, new Vector2(1.4f, 1.7f), new Vector2(qx, qy)), Is.EqualTo(expected));

    // Listener in the L's outer (concave) corner sees both walls
    [TestCase(1.6f, 1f)]
    [TestCase(1f, 1.5f)]
    public void Visible_LCorner_BothWalls(float qx, float qy)
        => Assert.That(PolygonGeometry.IsVisible(LShape, new Vector2(1.6f, 1.5f), new Vector2(qx, qy)), Is.True);

    // ---------- Step 5b: FindSources ----------

    // Runs FindSources and checks count, then each point and distance in order (nearest first).
    static void AssertSources(Vector2[] poly, Vector2 p, int maxSources, params (float x, float y, float dist)[] expected)
    {
        var results = new SourceCandidate[3];
        var count = PolygonGeometry.FindSources(poly, p, results, maxSources);
        Assert.That(count, Is.EqualTo(expected.Length), "source count");
        for (var i = 0; i < expected.Length; ++i)
        {
            AssertVec(new Vector2(expected[i].x, expected[i].y), results[i].point);
            Assert.That(results[i].distance, Is.EqualTo(expected[i].dist).Within(Eps), $"distance of source {i}");
        }
    }

    [Test] public void Sources_Inside_IsZero()
        => AssertSources(Square2, new Vector2(1, 1), 2);

    [Test] public void Sources_Square_BelowEdge_FarEdgeExcluded()
        => AssertSources(Square2, new Vector2(1, -1), 2, (1f, 0f, 1f));

    [Test] public void Sources_Square_ConvexCorner_MergedIntoOne()
        => AssertSources(Square2, new Vector2(3, 3), 2, (2f, 2f, Mathf.Sqrt(2f)));

    [Test] public void Sources_Square_AlongEdgeExtension_IsVertex()
        => AssertSources(Square2, new Vector2(3, 0), 2, (2f, 0f, 1f));

    [Test] public void Sources_UNotch_TwoWalls_NearestFirst()
        => AssertSources(UShape, new Vector2(1.4f, 1.7f), 2, (1f, 1.7f, 0.4f), (2f, 1.7f, 0.6f));

    [Test] public void Sources_UNotch_Max3_AlsoFindsFloor()
        => AssertSources(UShape, new Vector2(1.4f, 1.7f), 3, (1f, 1.7f, 0.4f), (2f, 1.7f, 0.6f), (1.4f, 1f, 0.7f));

    [Test] public void Sources_UNotch_Max1_KeepsOnlyNearest()
        => AssertSources(UShape, new Vector2(1.4f, 1.7f), 1, (1f, 1.7f, 0.4f));

    [Test] public void Sources_U_FromBelow_NotchFloorBlocked()
        => AssertSources(UShape, new Vector2(1.5f, -1f), 2, (1.5f, 0f, 1f));

    [Test] public void Sources_LOuterCorner_TwoWalls()
        => AssertSources(LShape, new Vector2(1.6f, 1.5f), 2, (1.6f, 1f, 0.5f), (1f, 1.5f, 0.6f));

    [Test]
    public void Sources_MaxClampedToResultsLength()
    {
        var results = new SourceCandidate[1];
        var count = PolygonGeometry.FindSources(UShape, new Vector2(1.4f, 1.7f), results, 2);
        Assert.That(count, Is.EqualTo(1));
        AssertVec(new Vector2(1f, 1.7f), results[0].point);
    }

    // ---------- Step 6a: IsReflexVertex ----------

    // Checks every vertex; only the listed indices may be reflex.
    static void AssertReflex(Vector2[] poly, params int[] reflexIndices)
    {
        var winding = Mathf.Sign(PolygonGeometry.SignedArea(poly));
        for (var i = 0; i < poly.Length; ++i)
        {
            var expected = System.Array.IndexOf(reflexIndices, i) >= 0;
            Assert.That(PolygonGeometry.IsReflexVertex(poly, i, winding), Is.EqualTo(expected), $"vertex {i} {poly[i]}");
        }
    }

    [Test] public void Reflex_Square_None() => AssertReflex(Square2);

    [Test] public void Reflex_LShape_InnerCornerOnly() => AssertReflex(LShape, 3);

    [Test]
    public void Reflex_LShape_CW_SameCorner()
    {
        var cw = (Vector2[])LShape.Clone();
        System.Array.Reverse(cw);
        AssertReflex(cw, 2); // (1,1) moves to index 2 after reversing
    }

    [Test] public void Reflex_UShape_NotchBottomCorners() => AssertReflex(UShape, 4, 5);

    [Test] public void Reflex_CollinearVertex_IsNotReflex() => AssertReflex(SquareWithCollinear);

    // ---------- Step 6d: ClosestPointOnBoundary ----------

    [Test]
    public void Boundary_InsideNearBottomEdge()
    {
        var q = PolygonGeometry.ClosestPointOnBoundary(Square2, new Vector2(1f, 0.3f), out var d);
        AssertVec(new Vector2(1f, 0f), q);
        Assert.That(d, Is.EqualTo(0.3f).Within(Eps));
    }

    [Test]
    public void Boundary_OutsideBelow()
    {
        var q = PolygonGeometry.ClosestPointOnBoundary(Square2, new Vector2(1f, -0.5f), out var d);
        AssertVec(new Vector2(1f, 0f), q);
        Assert.That(d, Is.EqualTo(0.5f).Within(Eps));
    }

    [Test]
    public void Boundary_OutsideCorner()
    {
        var q = PolygonGeometry.ClosestPointOnBoundary(Square2, new Vector2(2.5f, 2.5f), out var d);
        AssertVec(new Vector2(2f, 2f), q);
        Assert.That(d, Is.EqualTo(Mathf.Sqrt(0.5f)).Within(Eps));
    }

    [Test]
    public void Boundary_Center_DistanceOnly()
    {
        // All four edges are 1 away — which point wins is unspecified, the distance is not.
        PolygonGeometry.ClosestPointOnBoundary(Square2, new Vector2(1f, 1f), out var d);
        Assert.That(d, Is.EqualTo(1f).Within(Eps));
    }

    [Test]
    public void Boundary_InsideUArm_NearestIsOuterWall()
    {
        var q = PolygonGeometry.ClosestPointOnBoundary(UShape, new Vector2(0.3f, 1.5f), out var d);
        AssertVec(new Vector2(0f, 1.5f), q);
        Assert.That(d, Is.EqualTo(0.3f).Within(Eps));
    }
}

static class TestListExtensions
{
    public static Vector2[] ToArrayReversed(this List<Vector2> list)
    {
        var copy = list.ToArray();
        System.Array.Reverse(copy);
        return copy;
    }
}
