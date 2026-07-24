using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AccountDown.App
{
    /// <summary>
    /// In-game pause overlay: resume, master volume, and a way back to the title.
    ///
    /// Leaving to the title abandons the run, so it sits behind this panel rather
    /// than on a single board button — a stray click should not end a run.
    /// </summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private void Start()
        {
            SoundSettings.Apply();

            if (openButton != null) openButton.onClick.AddListener(Open);
            if (resumeButton != null) resumeButton.onClick.AddListener(Close);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(LeaveToMenu);

            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                volumeSlider.SetValueWithoutNotify(SoundSettings.Volume);
                volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            }

            if (panel != null) panel.SetActive(false);
        }

        private void Open()
        {
            if (panel == null) return;
            if (volumeSlider != null) volumeSlider.SetValueWithoutNotify(SoundSettings.Volume);
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        private void Close()
        {
            if (panel != null) panel.SetActive(false);
        }

        private void LeaveToMenu() => SceneManager.LoadScene(mainMenuSceneName);

        private void OnVolumeChanged(float v) => SoundSettings.Volume = v;
    }
}
