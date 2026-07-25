using UnityEngine;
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
