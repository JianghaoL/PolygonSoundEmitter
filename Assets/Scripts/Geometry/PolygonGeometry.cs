using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One ambient source position found on the polygon boundary.
/// </summary>
public struct SourceCandidate
{
    /// <summary>Point on the boundary (XZ plane as Vector2).</summary>
    public Vector2 point;

    /// <summary>Distance from the listener to <see cref="point"/>.</summary>
    public float distance;

    /// <summary>Index of the edge the point came from (edge i = v[i] → v[i+1]). Useful for gizmos / debugging.</summary>
    public int edgeIndex;
}

/// <summary>
/// Pure 2D geometry helpers for the polygon ambient zone.
/// Convention: the polygon lives on the world XZ plane, passed in as Vector2(x, z).
/// No MonoBehaviour / scene dependency, so everything here is unit-testable in EditMode.
/// </summary>
public static class PolygonGeometry
{
    /// <summary>Cross products with |value| below this are treated as 0 (collinear).</summary>
    public const float CollinearEps = 1e-6f;

    /// <summary>
    /// How far (world units) a boundary point is pulled toward the listener before the line-of-sight test.
    /// Must be clearly larger than <see cref="CollinearEps"/> so the pulled point is unambiguously off the edge.
    /// </summary>
    public const float VisibilityShrink = 1e-3f;

    /// <summary>
    /// Closest point to <paramref name="p"/> on segment AB.
    /// </summary>
    /// <param name="t">
    /// Where the closest point lies along AB: 0 = at A, 1 = at B, in between = on the edge interior.
    /// Later used to detect "closest point is a shared vertex" (t == 0 or 1).
    /// </param>
    public static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p, out float t)
    {
        var ab = b - a;
        var top = Vector2.Dot(p - a, ab);
        var bottom = Vector2.Dot(ab, ab);
        t = bottom >= 1e-12f ? Mathf.Clamp01(top / bottom) : 0;
        var q = a + t * (ab);
        return q;
    }

    // ---------- Step 2 ----------

    /// <summary>
    /// 2D cross product (z component of the 3D cross). &gt; 0: v is counter-clockwise (left turn) from u.
    /// </summary>
    public static float Cross(Vector2 u, Vector2 v)
    {
        var cross = u.x * v.y - u.y * v.x;
        return cross;
    }

    /// <summary>
    /// Shoelace formula. &gt; 0 = counter-clockwise winding (viewed from above, x right / z up), &lt; 0 = clockwise.
    /// </summary>
    public static float SignedArea(IReadOnlyList<Vector2> poly)
    {
        var area = 0f;
        for (var i = 0; i < poly.Count; ++i)
        {
            area += Cross(poly[i], poly[(i + 1) % poly.Count]);
        }

        return area * 0.5f;
    }

    /// <summary>
    /// True if every vertex turns the same way (collinear vertices ignored). Works for either winding.
    /// Fewer than 3 vertices = false. Assumes a simple (non self-intersecting) polygon.
    /// </summary>
    public static bool IsConvex(IReadOnlyList<Vector2> poly)
    {
        if (poly.Count < 3) return false;

        var pos = false;
        var neg = false;
        for (var i = 0; i < poly.Count; ++i)
        {
            var inEdge = poly[i] - poly[(i - 1 + poly.Count) % poly.Count];
            var outEdge = poly[(i + 1) % poly.Count] - poly[i];

            var cross = Cross(inEdge, outEdge);
            if (cross < -CollinearEps) neg = true;
            else if (cross > CollinearEps) pos = true;

            if (pos && neg) break;
        }

        return !(pos && neg);
    }

    // ---------- Step 3 ----------

    /// <summary>
    /// Point-in-polygon via ray casting (even-odd rule). Works for convex and concave simple polygons, either winding.
    /// Points within <paramref name="boundaryEps"/> of any edge count as inside (README assumption: boundary = inside).
    /// </summary>
    public static bool ContainsPoint(IReadOnlyList<Vector2> poly, Vector2 p, float boundaryEps = 1e-5f)
    {
        for (var i = 0; i < poly.Count; ++i)
        {
            var closest = ClosestPointOnSegment(poly[i], poly[(i + 1) % poly.Count], p, out _);
            var dis = (closest - p).sqrMagnitude;
            if (dis < boundaryEps * boundaryEps) return true;
        }

        int crossings = 0;
        for (var i = 0; i < poly.Count; ++i)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];

            if ((a.y > p.y) == (b.y > p.y)) continue;
            var x = a.x + (p.y - a.y) * (b.x - a.x) / (b.y - a.y);
            if (p.x < x) crossings++;
        }

        return crossings % 2 != 0;
    }

    // ---------- Step 4 ----------

    /// <summary>
    /// True if segment AB and segment CD share at least one point.
    /// Inclusive: touching at an endpoint, a T-junction, or collinear overlap all count as intersecting.
    /// </summary>
    public static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var d1 = Sign(Cross(b - a, c - a));
        var d2 = Sign(Cross(b - a, d - a));
        var d3 = Sign(Cross(d - c, a - c));
        var d4 = Sign(Cross(d - c, b - c));

        if (d1 * d2 < 0 && d3 * d4 < 0) return true;

        if (d1 == 0 && InBox(a, b, c)) return true;
        if (d2 == 0 && InBox(a, b, d)) return true;
        if (d3 == 0 && InBox(c, d, a)) return true;
        if (d4 == 0 && InBox(c, d, b)) return true;

        return false;
    }

    /// <summary>
    /// True if no two non-adjacent edges intersect (no self-intersection). Fewer than 3 vertices = false.
    /// O(n^2) — meant for editor validation, not per-frame use.
    /// </summary>
    public static bool IsSimple(IReadOnlyList<Vector2> poly)
    {
        if (poly.Count < 3) return false;

        for (var i = 0; i < poly.Count; ++i)
        {
            for (var j = i + 1; j < poly.Count; ++j)
            {
                if (j == i + 1) continue;
                if (i == 0 && j == poly.Count - 1) continue;

                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                var c = poly[j];
                var d = poly[(j + 1) % poly.Count];

                if (SegmentsIntersect(a, b, c, d)) return false;
            }
        }

        return true;
    }

    /// <summary>
    /// -1 / 0 / 1, with |v| below <see cref="CollinearEps"/> treated as 0.
    /// </summary>
    private static int Sign(float v)
    {
        return v switch
        {
            > CollinearEps => 1,
            < -CollinearEps => -1,
            _ => 0
        };
    }

    /// <summary>
    /// True if p lies inside the axis-aligned box spanned by A and B (with a small tolerance).
    /// Only meaningful when p is already known to be on line AB — then "in box" means "on segment".
    /// </summary>
    private static bool InBox(Vector2 a, Vector2 b, Vector2 p)
    {
        var inX = p.x >= Mathf.Min(a.x, b.x) - CollinearEps && p.x <= Mathf.Max(a.x, b.x) + CollinearEps;
        var inY = p.y >= Mathf.Min(a.y, b.y) - CollinearEps && p.y <= Mathf.Max(a.y, b.y) + CollinearEps;
        return inX && inY;
    }

    // ---------- Step 5a ----------

    /// <summary>
    /// Line of sight from listener <paramref name="p"/> (outside the polygon) to boundary point <paramref name="q"/>.
    /// False if the segment passes through the polygon on its way to q (e.g. q is on the far side, or behind another wall).
    /// q is first pulled <see cref="VisibilityShrink"/> toward p, so the edge q sits on doesn't count as a blocker.
    /// </summary>
    public static bool IsVisible(IReadOnlyList<Vector2> poly, Vector2 p, Vector2 q)
    {
        var toP = p - q;
        var len = toP.magnitude;

        if (len <= VisibilityShrink) return true;
        var qPulled = q + ((p - q) / (p - q).magnitude) * VisibilityShrink;

        for (var i = 0; i < poly.Count; ++i)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];
            if (SegmentsIntersect(p, qPulled, a, b)) return false;
        }

        return true;
    }

    // ---------- Step 5b ----------

    /// <summary>
    /// Ambient source positions for a listener outside the polygon, nearest first.
    /// Candidates = boundary points where the distance to <paramref name="p"/> is a local minimum along the boundary
    /// (a convex corner yields one point, not two), filtered by <see cref="IsVisible"/>.
    /// Writes into <paramref name="results"/> (no allocation) and returns how many were written.
    /// Returns 0 when the listener is inside (the zone plays 2D).
    /// </summary>
    /// <param name="maxSources">Caller passes 1 for convex polygons, 2 for concave. Clamped to results.Length.</param>
    public static int FindSources(IReadOnlyList<Vector2> poly, Vector2 p, SourceCandidate[] results, int maxSources)
    {
        if (ContainsPoint(poly, p)) return 0;
        if (maxSources > results.Length) maxSources = results.Length;

        int count = 0;
        for (var i = 0; i < poly.Count; i++)
        {
            var a = poly[i];
            var b = poly[(i + 1) % poly.Count];

            var closestPoint = ClosestPointOnSegment(a, b, p, out var t);
            if (t == 1f)
            {
                continue;
            }

            if (t == 0f)
            {
                _ = ClosestPointOnSegment(poly[(i - 1 + poly.Count) % poly.Count], a, p, out var tPrev);
                if (!Mathf.Approximately(tPrev, 1f)) continue;
            }

            if (!IsVisible(poly, p, closestPoint)) continue;

            var c = new SourceCandidate
            {
                point = closestPoint,
                distance = (p - closestPoint).magnitude,
                edgeIndex = i
            };

            if (count < maxSources)
            {
                count++;
            }
            else
            {
                if (c.distance > results[count - 1].distance) continue;
            }

            // Sort
            var k = count - 1;
            while (k > 0 && results[k - 1].distance > c.distance)
            {
                results[k] = results[k - 1];
                k--;
            }

            results[k] = c;
        }

        return count;
    }

    // ---------- Step 6a ----------

    /// <summary>
    /// True if vertex i is a reflex ("dented-in", interior angle &gt; 180°) corner.
    /// </summary>
    /// <param name="windingSign">+1 for counter-clockwise polygons, -1 for clockwise — i.e. Mathf.Sign(SignedArea(poly)). Passed in so callers can cache it.</param>
    public static bool IsReflexVertex(IReadOnlyList<Vector2> poly, int i, float windingSign)
    {
        var inEdge = poly[i] - poly[(i - 1 + poly.Count) % poly.Count];
        var outEdge = poly[(i + 1) % poly.Count] - poly[i];

        var reflex = Cross(inEdge, outEdge) * windingSign;
        return reflex < -CollinearEps;
    }

    // ---------- Step 6d ----------

    /// <summary>
    /// Nearest point on the whole boundary (any edge) to <paramref name="p"/>, inside or outside.
    /// Unlike FindSources there is no local-minimum or visibility filtering — just the single closest point.
    /// Used for the 2D↔3D transition band while the listener is still inside.
    /// </summary>
    public static Vector2 ClosestPointOnBoundary(IReadOnlyList<Vector2> poly, Vector2 p, out float distance)
    {
        var min = Mathf.Infinity;
        var best = Vector2.zero;
        for (var i = 0; i < poly.Count; i++)
        {
            var q = ClosestPointOnSegment(poly[i], poly[(i + 1) % poly.Count], p, out _);
            var dSq = (q - p).sqrMagnitude;
            if (dSq < min)
            {
                min = dSq;
                best = q;
            }
        }

        distance = Mathf.Sqrt(min);
        return best;
    }
}