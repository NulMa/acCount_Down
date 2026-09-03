using UnityEngine.EventSystems;

namespace AccountDown.App
{
    /// <summary>
    /// One answer to "did a finger do this?", shared by everything that has to behave
    /// differently for touch.
    ///
    /// It lives on its own because getting it wrong is expensive and invisible: the board
    /// once demanded two clicks to play a card, and the cause was a second, subtly
    /// different copy of this test. Any new touch-aware handler calls
    /// <see cref="IsTouch"/> rather than inventing its own.
    /// </summary>
    public static class PointerKind
    {
        /// <summary>
        /// Whether this pointer event came from a touchscreen.
        ///
        /// Not <c>pointerId >= 0</c>. That is the legacy StandaloneInputModule convention,
        /// where the mouse owns ids -1..-3; this project drives uGUI through
        /// InputSystemUIInputModule, which hands the mouse a non-negative id like anything
        /// else. Reading the id there classifies every mouse click as a tap.
        ///
        /// The Input System reports the real device on its own event type; the id check
        /// stays only as a fallback for a scene wired to the legacy module.
        /// </summary>
        public static bool IsTouch(PointerEventData eventData)
        {
            if (eventData == null) return false;
            if (eventData is UnityEngine.InputSystem.UI.ExtendedPointerEventData ext)
                return ext.pointerType == UnityEngine.InputSystem.UI.UIPointerType.Touch;
            return eventData.pointerId >= 0;
        }
    }
}
