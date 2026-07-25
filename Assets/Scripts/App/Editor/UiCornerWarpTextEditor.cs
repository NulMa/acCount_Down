using UnityEngine;
using UnityEditor;

namespace AccountDown.App.EditorTools
{
    /// <summary>
    /// Scene-view handles for <see cref="UiCornerWarpText"/>: drag the four corner dots
    /// to shape the text's perspective, paint-tool style. Values save onto the component
    /// (and its prefab).
    /// </summary>
    [CustomEditor(typeof(UiCornerWarpText))]
    public class UiCornerWarpTextEditor : Editor
    {
        private void OnSceneGUI()
        {
            var w = (UiCornerWarpText)target;
            var rt = w.transform as RectTransform;
            if (rt == null) return;
            Rect r = rt.rect;

            Vector2 tl = new Vector2(r.xMin, r.yMax);
            Vector2 tr = new Vector2(r.xMax, r.yMax);
            Vector2 br = new Vector2(r.xMax, r.yMin);
            Vector2 bl = new Vector2(r.xMin, r.yMin);

            // outline of the current warped quad
            Handles.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Vector3 wtl = rt.TransformPoint(tl + w.topLeft);
            Vector3 wtr = rt.TransformPoint(tr + w.topRight);
            Vector3 wbr = rt.TransformPoint(br + w.bottomRight);
            Vector3 wbl = rt.TransformPoint(bl + w.bottomLeft);
            Handles.DrawAAPolyLine(3f, wtl, wtr, wbr, wbl, wtl);

            w.topLeft     = Handle(w, rt, tl, w.topLeft);
            w.topRight    = Handle(w, rt, tr, w.topRight);
            w.bottomRight = Handle(w, rt, br, w.bottomRight);
            w.bottomLeft  = Handle(w, rt, bl, w.bottomLeft);
        }

        private Vector2 Handle(UiCornerWarpText w, RectTransform rt, Vector2 corner, Vector2 offset)
        {
            Vector3 world = rt.TransformPoint(corner + offset);
            float size = HandleUtility.GetHandleSize(world) * 0.08f;
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.CircleHandleCap);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(w, "Warp Corner");
                Vector2 local = rt.InverseTransformPoint(moved);
                offset = local - corner;
                EditorUtility.SetDirty(w);
                w.Apply();
            }
            return offset;
        }
    }
}
