using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AccountDown.App
{
    /// <summary>
    /// Title screen. Owns the decision of *how* the game scene starts and hands it
    /// over through <see cref="StartModeKey"/>, so the board itself has no menu state.
    ///
    /// START asks whether to run the tutorial, unless the player ticked "don't ask
    /// again" — which Settings can undo, so opting out is never permanent.
    /// </summary>
    public sealed class MainMenuView : MonoBehaviour
    {
        /// <summary>0 = normal run, 1 = tutorial. Read once by the board on load.</summary>
        public const string StartModeKey = "acd.startMode";

        /// <summary>1 = skip the tutorial prompt and go straight to a run.</summary>
        public const string SkipPromptKey = "acd.skipTutorialPrompt";

        public const int ModeRun = 0;
        public const int ModeTutorial = 1;

        [Header("Scene")]
        [SerializeField] private string gameSceneName = "Game";

        [Header("Root buttons")]
        [SerializeField] private Button startButton;
        [SerializeField] private Button settingsButton;

        [Header("Tutorial prompt")]
        [SerializeField] private GameObject tutorialPrompt;
        [SerializeField] private Button promptTutorialButton;
        [SerializeField] private Button promptSkipButton;
        [SerializeField] private Toggle dontAskAgainToggle;

        [Header("Settings")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Toggle askOnStartToggle;
        [SerializeField] private Button settingsBackButton;

        private void Start()
        {
            if (startButton != null) startButton.onClick.AddListener(OnStart);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);

            if (promptTutorialButton != null) promptTutorialButton.onClick.AddListener(() => Launch(ModeTutorial));
            if (promptSkipButton != null) promptSkipButton.onClick.AddListener(() => Launch(ModeRun));

            if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettings);
            if (askOnStartToggle != null) askOnStartToggle.onValueChanged.AddListener(OnAskOnStartChanged);

            if (tutorialPrompt != null) tutorialPrompt.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        private static bool ShouldAsk => PlayerPrefs.GetInt(SkipPromptKey, 0) == 0;

        private void OnStart()
        {
            // Opted out earlier: honour it and go straight to a run.
            if (!ShouldAsk) { Launch(ModeRun); return; }

            if (tutorialPrompt == null) { Launch(ModeRun); return; }
            if (dontAskAgainToggle != null) dontAskAgainToggle.isOn = false;
            tutorialPrompt.SetActive(true);
        }

        private void Launch(int mode)
        {
            // The tick applies to whichever button dismissed the prompt.
            if (dontAskAgainToggle != null && dontAskAgainToggle.isOn)
                PlayerPrefs.SetInt(SkipPromptKey, 1);

            PlayerPrefs.SetInt(StartModeKey, mode);
            PlayerPrefs.Save();
            SceneManager.LoadScene(gameSceneName);
        }

        private void OpenSettings()
        {
            if (settingsPanel == null) return;
            if (askOnStartToggle != null) askOnStartToggle.isOn = ShouldAsk;
            settingsPanel.SetActive(true);
        }

        private void CloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        /// <summary>Settings phrases it positively ("ask me"), the pref stores the opposite.</summary>
        private void OnAskOnStartChanged(bool ask)
        {
            PlayerPrefs.SetInt(SkipPromptKey, ask ? 0 : 1);
            PlayerPrefs.Save();
        }
    }
}
