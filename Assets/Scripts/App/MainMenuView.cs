using AccountDown.Core;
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

        /// <summary>Resume the stored run instead of rolling a new seed.</summary>
        public const int ModeContinue = 2;

        /// <summary>Ascension level the next run starts at. Read once by the board.</summary>
        public const string AscensionKey = "acd.ascension.selected";

        [Header("Scene")]
        [SerializeField] private string gameSceneName = "Game";

        [Header("Root buttons")]
        [SerializeField] private Button startButton;
        [Tooltip("Optional. Shown only when a run is saved; starting a new run overwrites it.")]
        [SerializeField] private Button continueButton;
        [SerializeField] private Button settingsButton;
        [Tooltip("Optional. Hidden in browser builds, where quitting is the tab's job.")]
        [SerializeField] private Button quitButton;

        [Header("Tutorial prompt")]
        [SerializeField] private GameObject tutorialPrompt;
        [SerializeField] private Button promptTutorialButton;
        [SerializeField] private Button promptSkipButton;
        [SerializeField] private Toggle dontAskAgainToggle;

        [Header("Settings")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Toggle askOnStartToggle;
        [SerializeField] private Slider bgmSlider;
        [SerializeField] private Slider sfxSlider;
        [Tooltip("Optional. Off gives the player their own OS cursor back (S-11).")]
        [SerializeField] private Toggle handCursorToggle;
        [SerializeField] private Button settingsBackButton;

        [Header("Ascension")]
        [Tooltip("Optional. The whole row hides itself until a run has been cleared.")]
        [SerializeField] private GameObject ascensionRow;
        [SerializeField] private TMPro.TMP_Text ascensionLabel;
        [SerializeField] private Button ascensionDownButton;
        [SerializeField] private Button ascensionUpButton;

        [Header("Credits")]
        [SerializeField] private Button creditsButton;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private Button creditsBackButton;

        private void Start()
        {
            SoundSettings.Apply();

            if (startButton != null) startButton.onClick.AddListener(OnStart);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);

            // Only offer the resume when there is something valid to resume into — a
            // dead button on the title screen reads as a broken game.
            if (continueButton != null)
            {
                bool resumable = RunSaveStore.HasSave;
                continueButton.gameObject.SetActive(resumable);
                if (resumable) continueButton.onClick.AddListener(() => Launch(ModeContinue));
            }

            if (quitButton != null)
            {
                // Application.Quit is a no-op in a browser, so the button would be a lie.
                bool canQuit = Application.platform != RuntimePlatform.WebGLPlayer;
                quitButton.gameObject.SetActive(canQuit);
                if (canQuit) quitButton.onClick.AddListener(Quit);
            }

            if (promptTutorialButton != null) promptTutorialButton.onClick.AddListener(() => Launch(ModeTutorial));
            if (promptSkipButton != null) promptSkipButton.onClick.AddListener(() => Launch(ModeRun));

            if (settingsBackButton != null) settingsBackButton.onClick.AddListener(CloseSettings);
            if (askOnStartToggle != null) askOnStartToggle.onValueChanged.AddListener(OnAskOnStartChanged);
            if (handCursorToggle != null)
                handCursorToggle.onValueChanged.AddListener(v => CursorSettings.UseHandCursor = v);

            if (creditsButton != null) creditsButton.onClick.AddListener(OpenCredits);
            if (creditsBackButton != null) creditsBackButton.onClick.AddListener(CloseCredits);
            if (creditsPanel != null) creditsPanel.SetActive(false);

            Bind(bgmSlider, SoundSettings.Bgm, v => SoundSettings.Bgm = v);
            Bind(sfxSlider, SoundSettings.Sfx, v => SoundSettings.Sfx = v);

            if (tutorialPrompt != null) tutorialPrompt.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);

            if (ascensionDownButton != null) ascensionDownButton.onClick.AddListener(() => StepAscension(-1));
            if (ascensionUpButton != null) ascensionUpButton.onClick.AddListener(() => StepAscension(+1));
            RefreshAscension();
        }

        /// <summary>
        /// The difficulty picker stays hidden until there is a choice to make.
        ///
        /// A first-time player has nothing unlocked, so a row reading "승급 0 ◀ ▶" with
        /// both arrows dead would only raise a question the game cannot answer yet. It
        /// appears the moment clearing a run opens the next rung.
        /// </summary>
        private void RefreshAscension()
        {
            int unlocked = MetaProgress.HighestUnlocked;
            bool show = unlocked > Ascension.None;

            if (ascensionRow != null) ascensionRow.SetActive(show);
            if (!show)
            {
                // Nothing unlocked means nothing to choose; make sure a stale preference
                // cannot start a run above what the player has earned.
                PlayerPrefs.SetInt(AscensionKey, Ascension.None);
                return;
            }

            int selected = Mathf.Clamp(
                PlayerPrefs.GetInt(AscensionKey, Ascension.None),
                Ascension.None, unlocked);
            PlayerPrefs.SetInt(AscensionKey, selected);

            if (ascensionLabel != null)
                ascensionLabel.text = Loc.T("ui.menu.ascension", selected);
            if (ascensionDownButton != null)
                ascensionDownButton.interactable = selected > Ascension.None;
            if (ascensionUpButton != null)
                ascensionUpButton.interactable = selected < unlocked;
        }

        private void StepAscension(int delta)
        {
            int unlocked = MetaProgress.HighestUnlocked;
            int next = Mathf.Clamp(PlayerPrefs.GetInt(AscensionKey, 0) + delta,
                                   Ascension.None, unlocked);
            PlayerPrefs.SetInt(AscensionKey, next);
            PlayerPrefs.Save();
            RefreshAscension();
        }

        private static void Bind(Slider slider, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            if (slider == null) return;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChanged);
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

        /// <summary>Leave the game. In the editor, stop play mode instead.</summary>
        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OpenSettings()
        {
            if (settingsPanel == null) return;
            if (askOnStartToggle != null) askOnStartToggle.isOn = ShouldAsk;
            if (handCursorToggle != null)
                handCursorToggle.SetIsOnWithoutNotify(CursorSettings.UseHandCursor);
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(SoundSettings.Bgm);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(SoundSettings.Sfx);
            settingsPanel.SetActive(true);
        }

        private void CloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }

        private void OpenCredits()
        {
            if (creditsPanel != null) creditsPanel.SetActive(true);
        }

        private void CloseCredits()
        {
            if (creditsPanel != null) creditsPanel.SetActive(false);
        }

        /// <summary>Settings phrases it positively ("ask me"), the pref stores the opposite.</summary>
        private void OnAskOnStartChanged(bool ask)
        {
            PlayerPrefs.SetInt(SkipPromptKey, ask ? 0 : 1);
            PlayerPrefs.Save();
        }
    }
}
