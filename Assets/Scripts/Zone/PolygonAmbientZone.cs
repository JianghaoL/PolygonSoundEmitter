using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Polygon-shaped ambient zone. Listener inside: 2D. Outside: 3D from the nearest boundary point(s).
/// Vertices are stored in this GameObject's local XZ plane as Vector2(x, z), so the zone moves / rotates with it.
/// Assumes the GameObject is only rotated around Y (the polygon stays horizontal).
/// </summary>
public class PolygonAmbientZone : MonoBehaviour
{
    [Tooltip("Polygon vertices in local space, as (x, z). Clockwise or counter-clockwise both work.")]
    [SerializeField] private List<Vector2> localVertices = new List<Vector2>();

    [Tooltip("Any component implementing IListenerProvider (e.g. UnityAudioListenerProvider). Leave empty to use the first one found in the scene.")]
    [SerializeField] private MonoBehaviour listenerProviderBehaviour;

    [Tooltip("Any component implementing IAmbientEmitter (e.g. UnityNativeEmitter). Leave empty to use the one on this GameObject.")]
    [SerializeField] private MonoBehaviour emitterBehaviour;

    [Header("2D ↔ 3D transition")]
    [Tooltip("How far inside the boundary the blend toward 3D starts (m). 0 = no inner band.")]
    [SerializeField, Min(0f)] private float innerBlendWidth = 2f;
    [Tooltip("How far outside the boundary the sound becomes fully 3D (m). 0 = no outer band.")]
    [SerializeField, Min(0f)] private float outerBlendWidth = 2f;

    private const float GizmoVertexRadius = 0.15f;
    private static readonly Color ValidEdgeColor = new Color(0.2f, 0.8f, 0.6f);
    private static readonly Color InvalidEdgeColor = Color.red;
    private static readonly Color ConvexVertexColor = Color.white;
    private static readonly Color ReflexVertexColor = new Color(1f, 0.6f, 0.1f);
    private static readonly Color ListenerInsideColor = new Color(0.3f, 0.8f, 1f);
    private static readonly Color ListenerOutsideColor = Color.white;
    private static readonly Color SourceColor = new Color(1f, 0.45f, 0.3f);
    private const float GizmoListenerRadius = 0.3f;

    // ---------- Cached world-space polygon, filled by RebuildPolygon() ----------
    private readonly List<Vector2> worldPolygon = new List<Vector2>();
    private bool isValid;       // >= 3 vertices and no self-intersection
    private bool isConvex;
    private int maxSources;     // 1 for convex, 2 for concave
    private float windingSign;  // +1 CCW, -1 CW — Mathf.Sign(SignedArea)

    public IReadOnlyList<Vector2> WorldPolygon => worldPolygon;
    public bool IsValid => isValid;
    public bool IsConvex => isConvex;
    public int MaxSources => maxSources;

    // ---------- Per-frame listener state, filled by UpdateListenerState() ----------
    // Inside/outside, blend, source positions and gains live in the solver (plain C#, unit-tested in AmbientSolverTests).
    private readonly AmbientSolver solver = new AmbientSolver();
    private Vector2 listenerXZ;
    private Vector3 listenerPosition;

    // Resolved listener provider. The MonoBehaviour is kept alongside the interface so Unity's
    // destroyed-object check (== null) still works — an interface reference can't do that.
    private MonoBehaviour resolvedProviderBehaviour;
    private IListenerProvider listenerProvider;

    // Resolved emitter — same MonoBehaviour + interface pairing as the listener provider.
    private MonoBehaviour resolvedEmitterBehaviour;
    private IAmbientEmitter emitter;

    // Reused every frame when handing sources to the emitter (no per-frame allocation).
    private readonly List<AmbientEmitterSource> emitterSources = new List<AmbientEmitterSource>(2);

    public bool ListenerInside => solver.Inside;
    public int SourceCount => solver.SourceCount;
    public float SpatialBlend => solver.SpatialBlend;
    public AmbientSolver Solver => solver;

    // ---------- Step 6a ----------

    /// <summary>
    /// Unity calls this when the component is first added (or "Reset" from the ⋮ menu). Fill a default 10 m square.
    /// </summary>
    private void Reset()
    {
        localVertices.Clear();
        localVertices.Add(new Vector2(-5f, -5f));
        localVertices.Add(new Vector2(5f, -5f));
        localVertices.Add(new Vector2(5f, 5f));
        localVertices.Add(new Vector2(-5f, 5f));
        RebuildPolygon();
    }

    private void Awake()
    {
        RebuildPolygon();
    }

    /// <summary>
    /// Editor only: called whenever a value changes in the Inspector.
    /// </summary>
    private void OnValidate()
    {
        RebuildPolygon();

        if (localVertices.Count >= 3 && !isValid)
        {
            Debug.LogWarning("Invalid vertices. Check setup.", this);
        }

        resolvedProviderBehaviour = null;
        if (listenerProviderBehaviour && listenerProviderBehaviour is not IListenerProvider)
        {
            Debug.LogWarning("Listener provider behaviour is invalid.", this);
            listenerProviderBehaviour = null;
        }

        resolvedEmitterBehaviour = null;
        if (emitterBehaviour && emitterBehaviour is not IAmbientEmitter)
        {
            Debug.LogWarning("Emitter provider behaviour is invalid.", this);
            emitterBehaviour = null;
        }
    }

    /// <summary>
    /// localVertices → world XZ (worldPolygon), then cache isValid / isConvex / maxSources / windingSign.
    /// Reuses the same list, so no allocation after the first call.
    /// </summary>
    public void RebuildPolygon()
    {
        worldPolygon.Clear();
        foreach (var vertex in localVertices)
        {
            var local = ToWorld(vertex, 0f);
            var world = transform.TransformPoint(local);
            var world2d = ToXZ(world);
            worldPolygon.Add(world2d);
        }
        isValid = worldPolygon.Count >= 3 && PolygonGeometry.IsSimple(worldPolygon);

        if (!isValid)
        {
            isConvex = false;
            maxSources = 0;
            windingSign = 1;
            return;
        }
        
        isConvex = PolygonGeometry.IsConvex(worldPolygon);
        maxSources = isConvex ? 1 : 2;
        windingSign = Mathf.Sign(PolygonGeometry.SignedArea(worldPolygon));
    }

    /// <summary>
    /// World position → polygon plane (drops the height).
    /// </summary>
    public static Vector2 ToXZ(Vector3 world)
    {
        return new Vector2(world.x, world.z);
    }

    /// <summary>
    /// Polygon plane → world position at height <paramref name="y"/>.
    /// </summary>
    public static Vector3 ToWorld(Vector2 xz, float y)
    {
        return new Vector3(xz.x, y, xz.y);
    }

    /// <summary>
    /// Scene view drawing: edges (green = valid, red = invalid), vertex spheres (white = convex, orange = reflex).
    /// </summary>
    private void OnDrawGizmos()
    {
        RebuildPolygon();
        if (worldPolygon.Count < 2) return;
        
        var y = transform.position.y;
        for (var i = 0; i < worldPolygon.Count; i++)
        {
            var inPoint = worldPolygon[i];
            var outPoint = worldPolygon[(i + 1) % worldPolygon.Count];
            
            Gizmos.color = isValid ? ValidEdgeColor : InvalidEdgeColor;
            Gizmos.DrawLine(ToWorld(inPoint, y), ToWorld(outPoint, y));
            
            Gizmos.color = isValid && PolygonGeometry.IsReflexVertex(worldPolygon, i, windingSign) ?  ReflexVertexColor : ConvexVertexColor;
            Gizmos.DrawSphere(ToWorld(worldPolygon[i], y), GizmoVertexRadius);
        }
        
        DrawListenerGizmos();
    }

    // ---------- Step 6b ----------

    /// <summary>
    /// Fill resolvedProviderBehaviour / listenerProvider: the assigned component if it implements IListenerProvider,
    /// otherwise the first IListenerProvider found in the scene. Does nothing if a live provider is already cached.
    /// The zone never names a concrete middleware here — that's the whole point.
    /// </summary>
    private void ResolveListenerProvider()
    {
        if (resolvedProviderBehaviour) return;

        listenerProvider = null;
        if (listenerProviderBehaviour is IListenerProvider)
        {
            listenerProvider = listenerProviderBehaviour as IListenerProvider;
            resolvedProviderBehaviour = listenerProviderBehaviour;
            return;
        }

        var m = FindObjectsByType<MonoBehaviour>();
        foreach (var listener in m)
        {
            if (listener is IListenerProvider)
            {
                listenerProvider = listener as IListenerProvider;
                resolvedProviderBehaviour = listener;
                return;
            }
        }
    }

    private void Update()
    {
        if (transform.hasChanged)
        {
            RebuildPolygon();
            transform.hasChanged = false;
        }

        if (UpdateListenerState() && resolvedEmitterBehaviour) PushToEmitter();
    }

    /// <summary>
    /// provider → listenerPosition → listenerXZ → solver.Solve (inside/outside, blend, sources, gains).
    /// Shared by Update (play mode) and OnDrawGizmos (edit mode preview).
    /// Returns false if there is nothing to compute (invalid polygon, no provider, or provider has no listener right now).
    /// </summary>
    private bool UpdateListenerState()
    {
        if (!isValid) return false;

        ResolveListenerProvider();
        if (listenerProvider == null) return false;

        if (!listenerProvider.TryGetListenerPosition(out listenerPosition)) return false;
        listenerXZ = ToXZ(listenerPosition);

        solver.InnerBlendWidth = innerBlendWidth;
        solver.OuterBlendWidth = outerBlendWidth;
        solver.Solve(worldPolygon, maxSources, listenerXZ);
        return true;
    }

    /// <summary>
    /// Listener marker (blue = inside, white = outside), lines to each source, distance labels.
    /// Call this at the end of OnDrawGizmos.
    /// </summary>
    private void DrawListenerGizmos()
    {
        if (!UpdateListenerState()) return;

        Gizmos.color = solver.Inside ? ListenerInsideColor : ListenerOutsideColor;
        Gizmos.DrawWireSphere(listenerPosition, GizmoListenerRadius);

        for (var i = 0; i < solver.SourceCount; i++)
        {
            var source = solver.GetSource(i);
            var p = ToWorld(source.point, listenerPosition.y);
            Gizmos.color = solver.Inside ? ListenerInsideColor : SourceColor;
            Gizmos.DrawLine(listenerPosition, p);
#if UNITY_EDITOR
            Handles.Label(p, $"{source.distance:0.00} m · gain {source.gain:0.00}");
#endif
        }

#if UNITY_EDITOR
        Handles.Label(listenerPosition + Vector3.up * 0.5f, $"blend {solver.SpatialBlend:0.00}");
#endif
    }

    // ---------- Step 6c-3 ----------

    /// <summary>
    /// Fill resolvedEmitterBehaviour / emitter: the assigned component if it implements IAmbientEmitter,
    /// otherwise the IAmbientEmitter on this GameObject. Does nothing if a live emitter is already cached.
    /// </summary>
    private void ResolveEmitter()
    {
        if (resolvedEmitterBehaviour) return;

        if (emitterBehaviour is IAmbientEmitter ambientEmitter)
        {
            emitter = ambientEmitter;
            resolvedEmitterBehaviour = emitterBehaviour;
            return;
        }

        var e = GetComponent<IAmbientEmitter>();
        emitter = e;
        resolvedEmitterBehaviour = e as MonoBehaviour;
    }

    private void OnEnable()
    {
        ResolveEmitter();
        emitter.Play();
    }

    private void OnDisable()
    {
        if (!resolvedEmitterBehaviour) return;
        emitter.Stop();
    }

    /// <summary>
    /// Current listener state → AmbientEmitterSource list (world position, distance, energy gain) → emitter.
    /// Lifts the solver's 2D sources to world positions at the listener's height and hands them over with the solver's blend.
    /// </summary>
    private void PushToEmitter()
    {
        emitterSources.Clear();
        for (var i = 0; i < solver.SourceCount; i++)
        {
            var source = solver.GetSource(i);
            emitterSources.Add(new AmbientEmitterSource(
                ToWorld(source.point, listenerPosition.y),
                source.distance,
                source.gain));
        }
        emitter.UpdateEmitters(emitterSources, solver.SpatialBlend);
    }
}
