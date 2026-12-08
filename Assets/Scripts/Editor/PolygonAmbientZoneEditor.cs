using UnityEditor;
using UnityEngine;

/// <summary>
/// Scene view editing for PolygonAmbientZone:
///  - drag a white dot to move that vertex (stays on the zone's plane),
///  - click a green dot in the middle of an edge to insert a vertex there,
///  - hold Ctrl (Cmd on macOS): vertices turn red, click one to delete it (a polygon keeps at least 3).
/// Every edit goes through SerializedProperty, so Undo / Redo and prefab overrides just work.
/// </summary>
[CustomEditor(typeof(PolygonAmbientZone))]
public class PolygonAmbientZoneEditor : Editor
{
    /// <summary>Must match the private serialized field name in PolygonAmbientZone.</summary>
    private const string VerticesField = "localVertices";

    private const int MinVertexCount = 3;
    private const float VertexHandleSize = 0.08f;   // fraction of HandleUtility.GetHandleSize
    private const float InsertHandleSize = 0.05f;
    private static readonly Color VertexColor = Color.white;
    private static readonly Color InsertColor = new Color(0.2f, 0.8f, 0.6f);
    private static readonly Color DeleteColor = new Color(1f, 0.3f, 0.3f);

    public override void OnInspectorGUI()
    {
        // During a domain reload / entering or leaving Play mode the inspected object can be gone for a frame.
        // Touching serializedObject then throws SerializedObjectNotCreatableException.
        if (target == null) return;

        EditorGUILayout.HelpBox(
            "Scene view:\n" +
            "• Drag a white dot to move a vertex\n" +
            "• Click a green dot on an edge to insert a vertex\n" +
            "• Hold Ctrl / Cmd and click a red dot to delete a vertex",
            MessageType.Info);
        DrawDefaultInspector();
    }

    private void OnSceneGUI()
    {
        if (target == null) return;   // same reason as in OnInspectorGUI

        var zone = (PolygonAmbientZone)target;
        var t = zone.transform;

        serializedObject.Update();
        var vertices = serializedObject.FindProperty(VerticesField);
        if (vertices == null) return;

        var deleteMode = EditorGUI.actionKey;   // Ctrl on Windows, Cmd on macOS
        var edited = deleteMode ? DrawDeleteHandles(vertices, t) : DrawMoveAndInsertHandles(vertices, t);

        if (serializedObject.ApplyModifiedProperties() || edited)
        {
            zone.RebuildPolygon();
        }

        // Holding / releasing Ctrl doesn't repaint on its own; do it so the handles switch mode immediately.
        var type = Event.current.type;
        if (type == EventType.KeyDown || type == EventType.KeyUp)
        {
            SceneView.RepaintAll();
        }
    }

    /// <summary>
    /// Move handle on every vertex, insert button on every edge midpoint. Returns true if something changed.
    /// </summary>
    private static bool DrawMoveAndInsertHandles(SerializedProperty vertices, Transform t)
    {
        var count = vertices.arraySize;

        for (var i = 0; i < count; ++i)
        {
            var element = vertices.GetArrayElementAtIndex(i);
            var world = LocalToWorld(t, element.vector2Value);
            var size = HandleUtility.GetHandleSize(world);

            Handles.color = VertexColor;
            EditorGUI.BeginChangeCheck();
            // Slider2D keeps the drag on the plane spanned by the zone's right / forward axes.
            var moved = Handles.Slider2D(world, t.up, t.right, t.forward, size * VertexHandleSize, Handles.DotHandleCap, Vector2.zero);
            if (EditorGUI.EndChangeCheck())
            {
                element.vector2Value = WorldToLocal(t, moved);
            }

            Handles.Label(world + Vector3.up * (size * 0.2f), i.ToString());
        }

        Handles.color = InsertColor;
        for (var i = 0; i < count; ++i)
        {
            var a = vertices.GetArrayElementAtIndex(i).vector2Value;
            var b = vertices.GetArrayElementAtIndex((i + 1) % count).vector2Value;
            var midLocal = (a + b) * 0.5f;
            var mid = LocalToWorld(t, midLocal);
            var size = HandleUtility.GetHandleSize(mid);

            if (Handles.Button(mid, Quaternion.identity, size * InsertHandleSize, size * InsertHandleSize, Handles.DotHandleCap))
            {
                vertices.InsertArrayElementAtIndex(i + 1);
                vertices.GetArrayElementAtIndex(i + 1).vector2Value = midLocal;
                return true;   // indices after i shifted — stop drawing this event
            }
        }

        return false;
    }

    /// <summary>
    /// Delete button on every vertex (only while more than MinVertexCount remain). Returns true if one was deleted.
    /// </summary>
    private static bool DrawDeleteHandles(SerializedProperty vertices, Transform t)
    {
        var count = vertices.arraySize;
        if (count <= MinVertexCount) return false;

        Handles.color = DeleteColor;
        for (var i = 0; i < count; ++i)
        {
            var world = LocalToWorld(t, vertices.GetArrayElementAtIndex(i).vector2Value);
            var size = HandleUtility.GetHandleSize(world);

            if (Handles.Button(world, Quaternion.identity, size * VertexHandleSize, size * VertexHandleSize, Handles.DotHandleCap))
            {
                vertices.DeleteArrayElementAtIndex(i);
                return true;   // indices after i shifted — stop drawing this event
            }
        }

        return false;
    }

    /// <summary>Same conversion as PolygonAmbientZone: local (x, z) → world.</summary>
    private static Vector3 LocalToWorld(Transform t, Vector2 xz)
    {
        return t.TransformPoint(new Vector3(xz.x, 0f, xz.y));
    }

    /// <summary>World → local (x, z), dropping the local height.</summary>
    private static Vector2 WorldToLocal(Transform t, Vector3 world)
    {
        var local = t.InverseTransformPoint(world);
        return new Vector2(local.x, local.z);
    }
}
