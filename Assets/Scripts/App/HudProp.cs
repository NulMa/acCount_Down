using TMPro;
using UnityEngine;

namespace AccountDown.App
{
    /// <summary>
    /// Root of a desk-prop HUD widget: an object sprite (Body) plus a value label,
    /// grouped under one RectTransform so the whole thing moves — or tilts, for
    /// looks — as a unit. Drop the art onto Body in the prefab; push the live value
    /// through <see cref="SetText"/>. The board can hold a <see cref="HudProp"/>
    /// reference instead of a bare label so relocating the prop needs no rewiring.
    /// </summary>
    public sealed class HudProp : MonoBehaviour
    {
        [Tooltip("The label that shows this prop's value (e.g. the balance on the calculator).")]
        [SerializeField] private TMP_Text value;

        public TMP_Text Value => value;

        public void SetText(string s)
        {
            if (value != null) value.text = s;
        }
    }
}
