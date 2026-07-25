using UnityEngine;
using TMPro;

namespace AccountDown.App
{
    /// <summary>
    /// Warps a TMP text into a free quad — drag its four corners to fake perspective
    /// (trapezoid / tilt), the way a paint tool's free-transform works. Each corner is
    /// an offset (canvas units) from the text rect's corner; a vertex is displaced by
    /// the bilinear blend of the four offsets. Runs in edit mode (<see cref="ExecuteAlways"/>)
    /// so the shape updates live in the prefab/scene without entering Play, and it
    /// re-applies whenever the text value changes.
    ///
    /// Corners are public so the custom editor can drag handles in the Scene view.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public sealed class UiCornerWarpText : MonoBehaviour
    {
        public Vector2 topLeft;
        public Vector2 topRight;
        public Vector2 bottomRight;
        public Vector2 bottomLeft;

        private TMP_Text _tmp;

        private void OnEnable()
        {
            _tmp = GetComponent<TMP_Text>();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextChanged);
            _tmp.ForceMeshUpdate();   // kicks a TEXT_CHANGED that we then warp
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextChanged);
            if (_tmp != null) _tmp.ForceMeshUpdate();   // restore the un-warped mesh
        }

        private void OnValidate()
        {
            if (isActiveAndEnabled && _tmp != null) _tmp.ForceMeshUpdate();
        }

        private void OnTextChanged(Object obj)
        {
            if (obj == _tmp) Warp();
        }

        /// <summary>Re-run the warp against the current generated mesh.</summary>
        public void Apply()
        {
            if (_tmp == null) _tmp = GetComponent<TMP_Text>();
            if (_tmp != null) _tmp.ForceMeshUpdate();
        }

        private void Warp()
        {
            if (_tmp == null) return;
            TMP_TextInfo info = _tmp.textInfo;
            if (info == null) return;
            Rect rect = _tmp.rectTransform.rect;

            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                Vector3[] verts = info.meshInfo[m].vertices;
                if (verts == null) continue;
                for (int v = 0; v < verts.Length; v++)
                {
                    float u = Mathf.InverseLerp(rect.xMin, rect.xMax, verts[v].x);
                    float t = Mathf.InverseLerp(rect.yMin, rect.yMax, verts[v].y);
                    Vector2 top = Vector2.Lerp(topLeft, topRight, u);
                    Vector2 bot = Vector2.Lerp(bottomLeft, bottomRight, u);
                    Vector2 off = Vector2.Lerp(bot, top, t);
                    verts[v].x += off.x;
                    verts[v].y += off.y;
                }
            }

            for (int m = 0; m < info.meshInfo.Length; m++)
            {
                info.meshInfo[m].mesh.vertices = info.meshInfo[m].vertices;
                _tmp.UpdateGeometry(info.meshInfo[m].mesh, m);
            }
        }
    }
}
