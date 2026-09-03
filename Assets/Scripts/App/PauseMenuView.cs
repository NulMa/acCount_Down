using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AccountDown.App
{
    /// <summary>
    /// In-game pause overlay: resume, BGM/SFX volume, and a way back to the title.
    ///
    /// Leaving to the title abandons the run, so it sits behind this panel rather
    /// than on a single board button — a stray click should not end a run.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton;
        [Tooltip("Restart-account button (the board restarts; this just closes the panel).")]
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private void Start()
        {
            SoundSettings.Apply();

            if (openButton != null) openButton.onClick.AddListener(Open);
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (restartButton != null) restartButton.onClick.AddListener(Close);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(LeaveToMenu);

            Bind(bgmSlider, SoundSettings.Bgm, v => SoundSettings.Bgm = v);
            Bind(sfxSlider, SoundSettings.Sfx, v => SoundSettings.Sfx = v);

            if (panel != null) panel.SetActive(false);
        }

        private static void Bind(Slider slider, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            if (slider == null) return;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChanged);
        }

        /// <summary>
        /// Escape opens and closes the pause panel.
        ///
        /// There was no keyboard route in at all — the panel could only be reached by
        /// clicking its button, which is not what anyone expects of a PC game and counts
        /// against Steam Deck too. Reading the device directly rather than through the
        /// .inputactions asset because nothing else in the project binds that asset yet;
        /// this is one key, not the start of an input rebinding layer.
        ///
        /// Keyboard.current is null on a touch-only device, so the guard is load-bearing
        /// for the browser build.
        /// </summary>
        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;

            if (panel != null && panel.activeSelf) Close();
            else Open();
        }

        private void Open()
        {
            if (panel == null) return;
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(SoundSettings.Bgm);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(SoundSettings.Sfx);
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        private void Close()
        {
            if (panel != null) panel.SetActive(false);
        }

        private void LeaveToMenu() => SceneManager.LoadScene(mainMenuSceneName);
    }
}
