using System.Collections.Generic;
using AccountDown.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DG.Tweening;

namespace AccountDown.App
{
    /// <summary>
    /// Scene-side driver. Owns a <see cref="RunManager"/> (roguelite: a master seed
    /// yields a sequence of solver-verified accounts) and a per-account
    /// <see cref="GameSession"/>, and reflects both onto in-scene uGUI. On a win it
    /// advances the run; on a loss it starts a fresh run under a new seed.
    /// All UI is authored in the scene; this only reads/animates existing objects.
    /// </summary>
    public sealed class GameBoardView : MonoBehaviour
    {
        [Header("Run (roguelite)")]
        [SerializeField] private bool useGeneratedRun = true;
        [Tooltip("A run is this many audits, each of accountsPerAudit accounts.")]
        [SerializeField] private int auditsPerRun = 3;
        [SerializeField] private int accountsPerAudit = 5;
        [Tooltip("0 = fresh random run each launch; non-zero = reproducible run.")]
        [SerializeField] private int masterSeed = 0;

        [Header("Fixed account (debugging — turn Use Generated Run off to reach it)")]
        [Tooltip("One hand-authored account, played on its own. For reproducing a bug " +
                 "without fighting the generator; it is checked against the solver on load.")]
        [SerializeField] private AccountDown.Data.AccountDefinition account;

        [Header("UI references — wire in scene")]
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text turnsText;
        [SerializeField] private TMP_Text interestPopText;   // pre-placed floating "+interest"
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text progressText;      // "ACCOUNT n/m"
        // Removed: an "upcoming draws" strip. Draws are chosen from a steered pool, not
        // taken in pile order, so listing the next few cards in the pile would name cards
        // the player will not get. The deck strip (DEF/AGG lists) is the honest version of
        // the same information. The scene still holds the old PreviewHeader/Preview0/1
        // objects — they are unreferenced now and should be deleted.
        [SerializeField] private TMP_Text interestTelegraphText; // "+N next" enemy telegraph
        [SerializeField] private TMP_Text winBandText;       // "land on 0" / "land within -2..+2"
        [SerializeField] private CardButtonView[] cardSlots;
        [Tooltip("Stamp props on the desk. Optional — leave empty and stamps simply do not appear.")]
        [SerializeField] private StampButtonView[] stampSlots;
        [SerializeField] private Button contextButton;       // Restart / Next Account / New Run
        [SerializeField] private TMP_Text contextButtonLabel;

        [Header("Item offer (between-account pick)")]
        [SerializeField] private GameObject itemOfferPanel;
        [Tooltip("Panel heading. Switches between the core and stamp pick.")]
        [SerializeField] private TMP_Text offerTitle;
        [SerializeField] private Button[] itemOfferButtons;
        [SerializeField] private TMP_Text[] itemOfferNames;
        [SerializeField] private TMP_Text[] itemOfferDescs;
        [Tooltip("Per-offer artwork Image (Offer0/1/2 → Pic). Sprite is looked up by the item's Id in Resources/Cores.")]
        [SerializeField] private UnityEngine.UI.Image[] itemOfferPics;

        [Header("Event node (between-account 2-choice)")]
        [SerializeField] private GameObject eventPanel;
        [SerializeField] private TMP_Text eventTitle;
        [SerializeField] private TMP_Text eventFlavor;
        [SerializeField] private Button[] eventButtons;
        [SerializeField] private TMP_Text[] eventButtonLabels;
        [SerializeField] private TMP_Text[] eventButtonDetails;

        [Header("Controls: steer / discard / deck view")]
        [SerializeField] private Button[] steerButtons;      // 0=Defensive 1=Random 2=Aggressive
        [SerializeField] private Button discardButton;
        [Tooltip("Restart-account button that lives in the pause menu (off the board, so it isn't fat-fingered while playing envelopes).")]
        [SerializeField] private Button pauseRestartButton;
        [Header("End popup (shown after the win/lose reveal)")]
        [SerializeField] private Button endMenuButton;
        [SerializeField] private Button endRetryButton;
        [Tooltip("Popup headline. Win and loss share one popup, so the line is set per outcome.")]
        [SerializeField] private TMP_Text endTitle;
        [SerializeField] private TMP_Text endRetryLabel;
        [SerializeField] private TMP_Text discardLabel;
        [SerializeField] private TMP_Text deckDefText;       // remaining cards <= threshold
        [SerializeField] private TMP_Text deckAggText;       // remaining cards > threshold
        [SerializeField] private TMP_Text deckThresholdText;
        [Tooltip("Hand-box tooltip: how many cards are still to play vs already spent this account.")]
        [SerializeField] private TMP_Text handCountText;

        [Header("Menu / tutorial")]
        [Tooltip("Scene loaded when the tutorial finishes. Pausing is PauseMenuView's job.")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [Tooltip("Coaching line shown only during the tutorial account.")]
        [SerializeField] private TMP_Text tutorialText;
        [Tooltip("Cores picked so far. The build is the point of the item system, so it has to be visible.")]
        [SerializeField] private TMP_Text loadoutText;

        [Header("Cast (art slots — drop sprites in the scene)")]
        [Tooltip("Stage: the detective. Gets angrier per account.")]
        [SerializeField] private Image detectiveImage;
        [Tooltip("Optional: one sprite per account, angriest last. Shorter arrays clamp.")]
        [SerializeField] private Sprite[] detectiveStages;
        [Tooltip("Optional: per-account tint. Draw the art white and the mood is just colour.")]
        [SerializeField] private Color[] detectiveTints;
        [Tooltip("Stage: the boss (snake). The frog is the player — shown as first-person hands, not on stage.")]
        [SerializeField] private Image snakeImage;
        [Tooltip("First-person frog left hand resting on the desk (bottom-left). The right hand is the pointer, see PointerHand.")]
        [SerializeField] private Image leftHandImage;
        [Tooltip("Applied to any cast slot that has a sprite. Slots start as faint grey placeholders, and that grey would multiply into the art and wash it out.")]
        [SerializeField] private Color castTint = new Color(0.16f, 0.14f, 0.12f, 1f);

        [Header("Audio")]
        [SerializeField] private BoardSfx sfx;
        [SerializeField] private MusicPlayer music;

        [Header("Layout")]
        [Tooltip("Horizontal gap between hand slots; the hand re-centres as it shrinks.")]
        [SerializeField] private float cardSpacing = 220f;

        [Header("Colors")]
        [SerializeField] private Color balanceNormal = new Color(0.90f, 0.95f, 1f);
        [SerializeField] private Color winColor = new Color(0.45f, 0.95f, 0.55f);
        [SerializeField] private Color loseColor = new Color(0.95f, 0.35f, 0.35f);
        [SerializeField] private Color dangerColor = new Color(1f, 0.55f, 0.25f);       // balance: no safe play
        [SerializeField] private Color countdownNormal = new Color(1f, 0.75f, 0.35f);
        [SerializeField] private Color countdownDanger = new Color(0.95f, 0.35f, 0.35f); // turns <= 2
        [SerializeField] private Color steerActive = new Color(1f, 0.85f, 0.4f);
        [SerializeField] private Color steerInactive = new Color(0.16f, 0.19f, 0.26f);

        private enum ButtonAction { RestartAccount, NextAccount, NewRun, BackToMenu }

        private static readonly DrawMode[] SteerOrder = { DrawMode.Defensive, DrawMode.Random, DrawMode.Aggressive };

        /// <summary>
        /// Hand-authored tutorial account: interest off, an obvious line (10+4+6+5=25)
        /// and spare turns, so a first-timer cannot lose while learning the verbs.
        /// Four cards, not three — one lesson lands per card played, and a shorter
        /// account would end before the discard lesson could be read.
        /// ShuffleDeck=false keeps the draw order predictable for the coaching text.
        /// </summary>
        private static AccountConfig TutorialAccount()
            => new AccountConfig(25, 0.0, 6, 3, new[] { 10, 4, 6, 3, 7, 5, 2 }, false);

        /// <summary>One line per card played — the verbs, in the order they matter.
        /// Keys only; the lookup happens at use time since the string table loads at
        /// runtime and this array is initialized before that.</summary>
        private static readonly string[] TutorialStepKeys =
        {
            "ui.tutorial.1",
            "ui.tutorial.2",
            "ui.tutorial.3",
            "ui.tutorial.4",
        };

        [Header("Finale")]
        [Tooltip("Reveal played when the whole run is cleared (win): HUD fades, siren, snake out, frog, dog, victory voice.")]
        [SerializeField] private StagedReveal finaleReveal;
        [Tooltip("Full lose ending, only when the loss happens in the final audit: siren, snake, dog, defeat voice.")]
        [SerializeField] private StagedReveal loseReveal;
        [Tooltip("HUD group faded for the bare mid-run fail (no full ending).")]
        [SerializeField] private CanvasGroup hudGroup;
        [Tooltip("The end popup, raised directly for a mid-run fail.")]
        [SerializeField] private GameObject endPopup;

        private GameSession _session;
        private RunManager _run;
        private ButtonAction _buttonAction = ButtonAction.RestartAccount;
        private Vector3 _interestPopHome;
        private IReadOnlyList<ItemDefinition> _currentOffer;

        /// <summary>Cores and stamps share one pick panel; this says which is on it.</summary>
        private enum OfferMode { Item, Stamp }
        private OfferMode _offerMode = OfferMode.Item;
        private IReadOnlyList<StampDefinition> _currentStampOffer;

        /// <summary>Longer than a double-click, short enough not to feel like a locked button.</summary>
        private const float OfferPickCooldown = 0.45f;
        private float _offerShownAt = float.NegativeInfinity;
        private EventDefinition _currentEvent;
        private DrawMode _steer = DrawMode.Random;
        private bool _discardMode;
        private bool _tutorial;
        private int _tutorialStep;
        private bool _intermissionAdvance;   // audit-boundary item pick advances; the start pick does not

        /// <summary>The stamp about to be pressed, or null. Cleared by playing and by a new account.</summary>
        private StampDefinition _selectedStamp;

        /// <summary>
        /// Hand slot a second tap would play, or -1. Touch only — a mouse click commits
        /// straight away, so this stays -1 for a player using one.
        /// </summary>
        private int _armedCard = -1;

        /// <summary>Turns this account was dealt, so telemetry can report the slack left.</summary>
        private int _accountStartTurns;

        /// <summary>Account number for the log — 0 outside a generated run.</summary>
        private int AccountNumberForLog() => (useGeneratedRun && _run != null) ? _run.AccountNumber : 0;

        private void Awake()
        {
            if (interestPopText != null)
            {
                _interestPopHome = interestPopText.rectTransform.anchoredPosition;
                interestPopText.alpha = 0f;
            }
        }

        private void Start()
        {
            if (contextButton != null)
                contextButton.onClick.AddListener(OnContextButton);

            if (itemOfferButtons != null)
            {
                for (int i = 0; i < itemOfferButtons.Length; i++)
                {
                    int idx = i;
                    if (itemOfferButtons[i] != null)
                        itemOfferButtons[i].onClick.AddListener(() => OnOfferPicked(idx));
                }
            }
            if (itemOfferPanel != null) itemOfferPanel.SetActive(false);

            if (eventButtons != null)
            {
                for (int i = 0; i < eventButtons.Length; i++)
                {
                    int idx = i;
                    if (eventButtons[i] != null)
                        eventButtons[i].onClick.AddListener(() => ChooseEvent(idx));
                }
            }
            if (eventPanel != null) eventPanel.SetActive(false);

            if (steerButtons != null)
            {
                for (int i = 0; i < steerButtons.Length; i++)
                {
                    int idx = i;
                    if (steerButtons[i] != null)
                        steerButtons[i].onClick.AddListener(() => SetSteer(idx < SteerOrder.Length ? SteerOrder[idx] : DrawMode.Random));
                }
            }
            if (discardButton != null)
                discardButton.onClick.AddListener(ToggleDiscard);
            if (pauseRestartButton != null)
                pauseRestartButton.onClick.AddListener(RestartAccount);
            if (endMenuButton != null) endMenuButton.onClick.AddListener(EndToMenu);
            if (endRetryButton != null) endRetryButton.onClick.AddListener(EndRetry);

            // The title scene decides how we start; the board just obeys.
            if (PlayerPrefs.GetInt(MainMenuView.StartModeKey, MainMenuView.ModeRun) == MainMenuView.ModeTutorial)
                StartTutorial();
            else
            {
                _tutorial = false;
                BeginRun();
            }
        }

        private void BackToMainMenu()
        {
            if (sfx != null) sfx.UiClick();
            SceneManager.LoadScene(mainMenuSceneName);
        }

        /// <summary>End-of-run popup → main menu.</summary>
        public void EndToMenu() => BackToMainMenu();

        /// <summary>End-of-run popup → start a fresh run (reload the board, resetting the reveal).</summary>
        public void EndRetry()
        {
            if (sfx != null) sfx.UiClick();
            // Failing the tutorial should retry the tutorial, not drop a new player
            // straight into a real run.
            PlayerPrefs.SetInt(MainMenuView.StartModeKey,
                _tutorial ? MainMenuView.ModeTutorial : MainMenuView.ModeRun);
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void StartTutorial()
        {
            _tutorial = true;
            _tutorialStep = 0;
            _run = null;
            BindSession(TutorialAccount());
        }

        private void RefreshTutorialText()
        {
            if (tutorialText == null) return;
            if (!_tutorial)
            {
                tutorialText.gameObject.SetActive(false);
                return;
            }
            tutorialText.gameObject.SetActive(true);
            int i = Mathf.Clamp(_tutorialStep, 0, TutorialStepKeys.Length - 1);
            tutorialText.text = Loc.T(TutorialStepKeys[i]);
        }

        // ---- Run / account lifecycle ----

        private void BeginRun()
        {
            RunTelemetry.BeginRun();
            if (useGeneratedRun)
            {
                RunManager resumed = TryResumeRun();
                // "Has the run started" is the position, not the build. A run restarted
                // after a loss carries no cores until its first audit boundary, so testing
                // the build alone would rewind such a save to account 1 and then overwrite
                // it — losing the progress the player pressed Continue to get back.
                if (resumed != null && (resumed.AccountIndex > 0 || resumed.Items.Count > 0))
                {
                    // Mid-run resume: the opening pick is behind them, so drop the player
                    // straight back on the account they were on.
                    _run = resumed;
                    LoadCurrentAccount();
                    return;
                }

                // Either no save, or one taken before the starting core was picked (which
                // would otherwise strand the player with no build and no chance to pick
                // one). Keep the saved seed if we have it so the run is still the one
                // they were promised.
                int seed = resumed?.MasterSeed
                           ?? (masterSeed != 0 ? masterSeed : Random.Range(1, int.MaxValue));
                // A resumed-but-unstarted save keeps its own level; otherwise take what
                // the title screen selected, clamped to what has actually been unlocked.
                int ascension = resumed?.AscensionLevel
                                ?? Mathf.Min(PlayerPrefs.GetInt(MainMenuView.AscensionKey, Ascension.None),
                                             MetaProgress.HighestUnlocked);
                _run = new RunManager(seed, auditsPerRun, accountsPerAudit, ascension);
                LoadCurrentAccount();       // show account 1 behind the offer
                BeginIntermission(false);   // ...then pick a starting core (no event, no advance)
                return;
            }
            LoadCurrentAccount();
        }

        /// <summary>
        /// The stored run, but only when the title screen actually asked to continue.
        /// Returns null otherwise — including when the save is missing, stale or
        /// corrupt, in which case the caller falls through to a fresh run.
        /// </summary>
        private RunManager TryResumeRun()
        {
            int mode = PlayerPrefs.GetInt(MainMenuView.StartModeKey, MainMenuView.ModeRun);
            return mode == MainMenuView.ModeContinue ? RunSaveStore.Load() : null;
        }

        /// <summary>
        /// Between-audit stop: an event (at boundaries only) then an item pick. The
        /// start-of-run pick has no event and must not advance — it just re-generates
        /// account 1 with the chosen core. Boundary picks advance to the next audit.
        /// </summary>
        private void BeginIntermission(bool advanceAfter)
        {
            _intermissionAdvance = advanceAfter;
            if (music != null) music.PlayIntermission();
            if (advanceAfter && _run.BoundaryHasEvent) ShowEvent();
            else ShowItemOffer();
        }

        private void LoadCurrentAccount()
        {
            BindSession(ResolveConfig());

            // Every path that starts an account funnels through here, and item picks and
            // event choices have already been applied to _run by this point — so this is
            // the single place the run needs persisting. Accounts are regenerated from
            // the seed, so the save stays a few hundred bytes.
            if (!_tutorial && useGeneratedRun && _run != null)
                RunSaveStore.Save(_run);
        }

        /// <summary>
        /// Which account to play. The run is the real answer; the rest are for debugging.
        ///
        /// Every branch here has to yield a clearable account, because that promise is
        /// what the whole generator exists to keep — a board that can hand out an
        /// unwinnable puzzle through a side door makes the fairness gate decorative. The
        /// run and the tutorial are verified by construction; the two below are not, so
        /// they are checked here.
        /// </summary>
        private AccountConfig ResolveConfig()
        {
            if (_tutorial) return TutorialAccount();
            if (useGeneratedRun && _run != null)
            {
                AccountConfig generated = _run.CurrentAccount();
                if (generated != null) return generated;
            }

            if (account != null)
            {
                AccountConfig authored = account.ToConfig();
                // Hand-authored numbers are exactly where an unclearable account creeps
                // in: nothing regenerates them when the rules move under their feet.
                if (!AccountSolver.IsSolvable(authored, null))
                    Debug.LogError($"[acd] AccountDefinition '{account.name}' cannot be cleared " +
                                   "under the current rules. Playing it anyway — fix the asset.", account);
                return authored;
            }

            // No run and no asset: the board is misconfigured. Generating is better than
            // the hardcoded numbers that used to live here, because the generator only
            // returns accounts it has verified — a silent fallback that is also solvable.
            Debug.LogWarning("[acd] No run and no AccountDefinition; generating a stand-in account.", this);
            return AccountGenerator.Generate(1, 0);
        }

        private void BindSession(AccountConfig config)
        {
            Unsubscribe();
            // CurrentMods, not Loadout: the account was generated against the build *plus*
            // whatever one-shot event effect is queued for it, and playing under anything
            // else means the solver verified an account the player is not being given.
            ItemModifiers mods = (useGeneratedRun && _run != null) ? _run.CurrentMods : null;
            // Stamps come along per account and recharge with it; the tutorial runs
            // without any so a first-timer meets one system at a time.
            IReadOnlyList<StampDefinition> stamps =
                (!_tutorial && useGeneratedRun && _run != null) ? _run.Stamps : null;
            _session = new GameSession(config, null, mods, stamps);
            _selectedStamp = null;   // a new account starts with nothing picked up
            _armedCard = -1;
            _accountStartTurns = _session.TurnsLeft;
            Subscribe();

            if (itemOfferPanel != null) itemOfferPanel.SetActive(false);
            if (eventPanel != null) eventPanel.SetActive(false);
            if (contextButton != null) contextButton.gameObject.SetActive(true);

            ClearTransientUI();
            SetButton(ButtonAction.RestartAccount);
            UpdateProgress();
            if (music != null) music.PlayAudit((useGeneratedRun && _run != null) ? _run.CurrentAudit : 0);
            RefreshCast();
            RefreshTutorialText();
            RefreshLoadout();
            RefreshAll();
        }

        private void Subscribe()
        {
            _session.CardSpent += OnCardSpent;
            _session.InterestApplied += OnInterestApplied;
            _session.TurnCountChanged += OnTurnCountChanged;
            _session.Won += OnWon;
            _session.Overshoot += OnOvershoot;
            _session.Lost += OnLost;
        }

        private void Unsubscribe()
        {
            if (_session == null) return;
            _session.CardSpent -= OnCardSpent;
            _session.InterestApplied -= OnInterestApplied;
            _session.TurnCountChanged -= OnTurnCountChanged;
            _session.Won -= OnWon;
            _session.Overshoot -= OnOvershoot;
            _session.Lost -= OnLost;
        }

        // ---- Context button ----

        private void SetButton(ButtonAction action)
        {
            _buttonAction = action;
            // During play the action is "Restart", which now lives in the pause menu —
            // hide the board button so it can't be hit while playing cards. It reappears
            // only for the post-round actions (Next / New Run / Menu).
            if (contextButton != null) contextButton.gameObject.SetActive(action != ButtonAction.RestartAccount);
            if (contextButtonLabel == null) return;
            switch (action)
            {
                case ButtonAction.NextAccount: contextButtonLabel.text = Loc.T("ui.button.next_account"); break;
                case ButtonAction.NewRun: contextButtonLabel.text = Loc.T("ui.button.new_run"); break;
                case ButtonAction.BackToMenu: contextButtonLabel.text = Loc.T("ui.button.menu"); break;
                default: contextButtonLabel.text = Loc.T("ui.button.restart"); break;
            }
        }

        private void OnContextButton()
        {
            if (sfx != null) sfx.UiClick();
            switch (_buttonAction)
            {
                case ButtonAction.NextAccount:
                    // Guarded like the case below it. Every path that sets this action
                    // today runs inside a `_run != null` branch, so this is unreachable —
                    // but the next one guards, and code that disagrees with itself about
                    // its own invariant is where the eventual crash comes from.
                    if (_run != null) _run.Advance();
                    LoadCurrentAccount();
                    break;
                case ButtonAction.NewRun:
                    if (_run != null) _run.RestartRun(Random.Range(1, int.MaxValue));
                    RunTelemetry.BeginRun();
                    LoadCurrentAccount();
                    // RestartRun empties the build, so a fresh run needs the same opening
                    // core pick BeginRun gives one. Without it the retry ran coreless all
                    // the way to the first audit boundary.
                    BeginIntermission(false);
                    break;
                case ButtonAction.BackToMenu:
                    BackToMainMenu();
                    break;
                default:
                    DoRestartAccount();
                    break;
            }
        }

        /// <summary>Restart the current account. Wired to the pause-menu Restart button.</summary>
        public void RestartAccount()
        {
            if (sfx != null) sfx.UiClick();
            DoRestartAccount();
        }

        private void DoRestartAccount()
        {
            _session.Reset();
            // Reset deals a new hand, so anything pointing into the old one is stale.
            // BindSession clears these; a restart does not go through it, and a held
            // slot index stays in range because the hand is the same size — so slot 3
            // would arrive already armed and play on the first tap.
            _armedCard = -1;
            _selectedStamp = null;
            ClearTransientUI();
            SetButton(ButtonAction.RestartAccount);
            RefreshAll();
        }

        // ---- Input ----

        private void OnCardClicked(int handIndex)
        {
            if (_session.IsOver) return;
            _armedCard = -1;   // the hold is spent by the play it led to
            if (_discardMode && _session.CanDiscard)
            {
                _session.DiscardCard(handIndex, _steer);
                _discardMode = false;
                if (sfx != null) sfx.Discard();
            }
            else
            {
                _discardMode = false;
                // The selected stamp rides along with this one play and is spent by it.
                _session.PlayCard(handIndex, _steer, false, _selectedStamp);
                _selectedStamp = null;
            }
            RefreshAll();
        }

        /// <summary>
        /// First tap on a card: hold it and show what it would do, so a touch player gets
        /// to read the consequence before committing. The second tap plays it, and tapping
        /// a different card moves the hold there.
        /// </summary>
        private void OnCardArm(int handIndex)
        {
            if (_session == null || _session.IsOver) return;

            _armedCard = (_armedCard == handIndex) ? -1 : handIndex;
            ApplyArmedCard();
        }

        /// <summary>Reflect <see cref="_armedCard"/> onto the slots and their previews.</summary>
        private void ApplyArmedCard()
        {
            if (cardSlots == null) return;
            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] == null) continue;
                bool on = i == _armedCard;
                cardSlots[i].SetArmed(on);
                // Reuse the hover path so armed and hovered show exactly the same number.
                if (on) OnCardHover(i, true);
                else cardSlots[i].HidePreview();
            }
        }

        /// <summary>
        /// Picking a stamp does not play anything — it re-prints the hand. Every card face
        /// switches to what it would spend under that stamp, so choosing a card is still
        /// one click and the arithmetic is already done on screen.
        /// Clicking the selected stamp again puts it back down.
        /// </summary>
        private void OnStampClicked(int slot)
        {
            if (_session == null || _session.IsOver || _run == null) return;
            if (slot < 0 || slot >= _run.Stamps.Count) return;

            StampDefinition picked = _run.Stamps[slot];
            _selectedStamp = (_selectedStamp != null && _selectedStamp.Id == picked.Id) ? null : picked;

            // A stamp and a discard are different verbs; picking one drops the other.
            _discardMode = false;
            if (sfx != null) sfx.UiClick();
            RefreshAll();
        }

        /// <summary>
        /// Hovering a card answers "what happens if I play this" in place. The game is
        /// perfect-information by design, so making the player do the arithmetic — and
        /// the interest — in their head was the wrong kind of difficulty.
        /// </summary>
        private void OnCardHover(int handIndex, bool entering)
        {
            if (cardSlots == null || handIndex < 0 || handIndex >= cardSlots.Length) return;
            CardButtonView slot = cardSlots[handIndex];
            if (slot == null) return;

            // A tap fires Exit right after Click, so an armed card would lose the preview
            // the tap just put up. The hold outranks the pointer leaving.
            if (!entering && handIndex == _armedCard) return;

            if (!entering || _session.IsOver || _discardMode)
            {
                slot.HidePreview();
                return;
            }

            PlayPreview p = _session.PreviewPlay(handIndex, _selectedStamp);
            switch (p.Outcome)
            {
                case PlayOutcome.Win:
                    slot.ShowPreview(Loc.T("ui.preview.win", MoneyFormat.Full(p.Balance)), winColor);
                    break;
                case PlayOutcome.Overshoot:
                    slot.ShowPreview(Loc.T("ui.preview.overshoot", MoneyFormat.Full(p.Balance)), loseColor);
                    break;
                case PlayOutcome.OutOfTurns:
                    slot.ShowPreview(Loc.T("ui.preview.out_of_turns", MoneyFormat.Full(p.Balance)), loseColor);
                    break;
                default:
                    slot.ShowPreview(p.Interest > 0
                        ? Loc.T("ui.preview.continue_interest", MoneyFormat.Full(p.Balance), MoneyFormat.Full(p.Interest))
                        : $"{MoneyFormat.Full(p.Balance)}",
                                     balanceNormal);
                    break;
            }
        }

        // ---- Art-event hooks → juice ----

        private void OnCardSpent(CardSpentInfo info)
        {
            if (sfx != null) sfx.CardPlay();
            if (_tutorial)
            {
                _tutorialStep++;      // one lesson per card played
                RefreshTutorialText();
            }
            if (balanceText != null)
            {
                balanceText.transform.DOKill();
                balanceText.transform.localScale = Vector3.one;
                balanceText.transform.DOPunchScale(Vector3.one * 0.18f, 0.22f, 6, 0.7f);
            }
        }

        private void OnInterestApplied(InterestInfo info)
        {
            if (sfx != null) sfx.Interest();
            if (balanceText != null)  // interest "hit" — shake the balance
                balanceText.transform.DOShakePosition(0.3f, new Vector3(12f, 6f, 0f), 14, 90, false, true);

            if (interestPopText == null) return;

            interestPopText.text = $"+{MoneyFormat.Full(info.Amount)}";
            interestPopText.color = loseColor;
            interestPopText.alpha = 1f;

            RectTransform rt = interestPopText.rectTransform;
            rt.DOKill();
            rt.anchoredPosition = _interestPopHome;

            Sequence seq = DOTween.Sequence();
            seq.Append(rt.DOAnchorPosY(_interestPopHome.y + 60f, 0.7f).SetEase(Ease.OutCubic));
            seq.Join(DOVirtual.Float(1f, 0f, 0.7f, v =>
            {
                if (interestPopText != null) interestPopText.alpha = v;
            }));
        }

        private void OnTurnCountChanged(int turnsLeft)
        {
            if (sfx != null && turnsLeft > 0 && turnsLeft <= 2) sfx.Tick();  // clock pressure
            if (turnsText == null) return;
            turnsText.transform.DOKill();
            turnsText.transform.localScale = Vector3.one;
            turnsText.transform.DOPunchScale(Vector3.one * 0.15f, 0.2f, 6, 0.7f);
        }

        private void OnWon()
        {
            if (!_tutorial) RunTelemetry.AccountEnded(AccountNumberForLog(), _session, _accountStartTurns);
            if (sfx != null) sfx.Win();
            if (balanceText != null)
            {
                balanceText.color = winColor;
                balanceText.transform.DOKill();
                balanceText.transform.localScale = Vector3.one;
                balanceText.transform.DOPunchScale(Vector3.one * 0.5f, 0.55f, 8, 0.6f);  // "0!" burst
            }

            if (_tutorial)
            {
                if (tutorialText != null) tutorialText.gameObject.SetActive(false);
                SetStatus(Loc.T("ui.status.tutorial_done"), winColor);
                SetButton(ButtonAction.BackToMenu);
                return;
            }

            if (useGeneratedRun && _run != null)
            {
                // Where this account came to rest, before any boundary event is offered —
                // Revolving Credit's "Roll It Over" carries exactly this number forward.
                // Zero unless a core widened the win band, which is the intent.
                _run.RecordLanding(_session.Balance);

                if (_run.AccountNumber >= _run.AccountsPerRun)
                {
                    // Run cleared: police arrive (siren) but the frog is relaxed (croak).
                    // If a finale reveal is wired, let it stage the siren/door/detective
                    // itself; otherwise fall back to the bare SFX.
                    SetEndPopupCopy(true);
                    if (finaleReveal != null) finaleReveal.Play();
                    else if (sfx != null) { sfx.Siren(); sfx.FrogCroak(); }
                    SetStatus(Loc.T("ui.status.run_clear"), winColor);
                    SetButton(ButtonAction.NewRun);
                    RunSaveStore.Clear();   // a finished run is not something to resume into
                    RunTelemetry.EndRun(true);
                    // Clearing a level opens the next rung — the reason to start again.
                    MetaProgress.RecordCleared(_run.AscensionLevel);
                }
                else if (_run.AtAuditEnd)   // last account of an audit (not the last audit)
                {
                    SetStatus(Loc.T("ui.status.audit_passed", _run.AuditOrdinal), winColor, fade: true);
                    BeginIntermission(true);
                }
                else
                {
                    SetStatus(Loc.T("ui.status.next_account"), winColor, fade: true);
                    SetButton(ButtonAction.NextAccount);
                }
            }
            else
            {
                SetStatus(Loc.T("ui.status.exact"), winColor, fade: true);
                SetButton(ButtonAction.RestartAccount);
            }
        }

        private void OnOvershoot()
        {
            // Audio + staging are handled by OnLost (which fires right after).
            if (balanceText != null) balanceText.color = loseColor;
            SetStatus(Loc.T("ui.status.overshoot"), loseColor);
            SetLossButton();
        }

        private void OnLost()
        {
            if (!_tutorial)
            {
                RunTelemetry.AccountEnded(AccountNumberForLog(), _session, _accountStartTurns);
                RunTelemetry.EndRun(false);
            }

            // Losing ends the run — there is no resuming a dead one, and leaving the
            // save behind would offer Continue on a run the player already lost.
            if (!_tutorial && useGeneratedRun && _run != null)
                RunSaveStore.Clear();

            // The full lose ending (siren + dog raid) only plays if you go down in the
            // final audit; failing earlier just hisses and drops the fail popup.
            bool finalAudit = useGeneratedRun && _run != null && _run.CurrentAudit >= _run.AuditsPerRun - 1;
            SetEndPopupCopy(false);
            // Overshoot already set a richer message; only fill the turn-exhaustion case.
            if (statusText != null && string.IsNullOrEmpty(statusText.text))
                SetStatus(Loc.T("ui.status.out_of_turns"), loseColor);
            if (finalAudit && loseReveal != null)
            {
                loseReveal.Play();  // its popup step deactivates the status line
            }
            else
            {
                if (sfx != null) sfx.SnakeHiss();
                if (hudGroup != null)
                {
                    // Deactivate on completion like StagedReveal does — a faded-but-live
                    // HUD would still swallow clicks meant for the popup.
                    hudGroup.DOKill();
                    hudGroup.blocksRaycasts = false;
                    hudGroup.DOFade(0f, 0.6f)
                            .OnComplete(() => hudGroup.gameObject.SetActive(false));
                }
                // The board status would sit on top of the popup — drop it in the bare fail.
                if (statusText != null) statusText.gameObject.SetActive(false);
                if (endPopup != null) endPopup.SetActive(true);
            }
            SetLossButton();
        }

        /// <summary>
        /// Win and loss share one end popup, so its headline and retry label are set
        /// per outcome right before the reveal that raises it.
        /// </summary>
        private void SetEndPopupCopy(bool won)
        {
            if (endTitle != null)
                endTitle.text = Loc.T(won ? "ui.end.title.win" : "ui.end.title.lose");
            if (endRetryLabel != null)
                endRetryLabel.text = Loc.T(won ? "ui.end.retry.win" : "ui.end.retry.lose");
        }

        private void SetLossButton()
        {
            // Losing the tutorial should not start a real run — just let them retry it.
            if (_tutorial) { SetButton(ButtonAction.RestartAccount); return; }
            SetButton(useGeneratedRun && _run != null ? ButtonAction.NewRun : ButtonAction.RestartAccount);
        }

        // ---- Item offer (between-account pick) ----

        /// <summary>
        /// One panel serves both picks, so the button routes on the current mode.
        ///
        /// The guard is there because the core pick hands straight over to the stamp pick
        /// on the same three buttons in the same places. Without it a double-click — an
        /// ordinary impulse, and the panel gives no hint that the second click now means
        /// something else — takes the core and then silently spends one of the run's three
        /// stamp picks on whatever landed under the cursor.
        /// </summary>
        private void OnOfferPicked(int index)
        {
            if (Time.unscaledTime - _offerShownAt < OfferPickCooldown) return;

            if (_offerMode == OfferMode.Stamp) PickStamp(index);
            else PickItem(index);
        }

        private void ShowItemOffer()
        {
            if (itemOfferPanel == null || itemOfferButtons == null)
            {
                // No offer UI wired — fall back to a plain advance.
                SetButton(ButtonAction.NextAccount);
                return;
            }

            _offerMode = OfferMode.Item;
            _currentOffer = _run.OfferItems(itemOfferButtons.Length);

            for (int i = 0; i < itemOfferButtons.Length; i++)
            {
                bool has = _currentOffer != null && i < _currentOffer.Count;
                if (itemOfferButtons[i] != null) itemOfferButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                ItemDefinition item = _currentOffer[i];
                if (itemOfferNames != null && i < itemOfferNames.Length && itemOfferNames[i] != null)
                    itemOfferNames[i].text = item.Name;
                if (itemOfferDescs != null && i < itemOfferDescs.Length && itemOfferDescs[i] != null)
                    itemOfferDescs[i].text = DescribeItem(item);
                if (itemOfferPics != null && i < itemOfferPics.Length && itemOfferPics[i] != null)
                {
                    // Art is named by item Id under Resources/Cores (so it survives the build).
                    Sprite pic = Resources.Load<Sprite>("Cores/" + item.Id);
                    itemOfferPics[i].sprite = pic;
                    itemOfferPics[i].enabled = pic != null;
                }
            }

            if (contextButton != null) contextButton.gameObject.SetActive(false);
            itemOfferPanel.SetActive(true);
            itemOfferPanel.transform.SetAsLastSibling();   // modal: sit above the board UI (pointer re-asserts on top)
            _offerShownAt = Time.unscaledTime;
            if (offerTitle != null) offerTitle.text = Loc.T("ui.board.offer_title");
        }

        private void PickItem(int index)
        {
            if (_currentOffer == null || index < 0 || index >= _currentOffer.Count) return;

            if (sfx != null) sfx.UiClick();

            ItemDefinition picked = _currentOffer[index];
            int before = _run.Items.Count;
            _run.AddItem(picked);
            _currentOffer = null;

            // A gamble needs a moment where it pays off. The envelope resolves silently
            // inside AddItem, so without this the player picks "mystery" and is returned
            // to the board with no idea what they won.
            if (picked.ResolvesToRandomItem && _run.Items.Count > before)
                SetStatus(Loc.T("ui.item.mystery_result", _run.Items[_run.Items.Count - 1].Name),
                          Color.white, fade: true);

            // The stamp pick rides on the same intermission rather than adding another
            // stop: a run is fifteen accounts long and every extra screen between them is
            // paid for fourteen times.
            if (ShowStampOffer()) return;

            if (itemOfferPanel != null) itemOfferPanel.SetActive(false);
            if (_intermissionAdvance) _run.Advance();   // boundary pick moves to the next audit
            LoadCurrentAccount();                        // start pick just re-generates account 1
        }

        /// <summary>
        /// Offer a stamp right after the core. Returns false when there is nothing to
        /// offer — no slots left, or nothing unowned — and the caller then finishes the
        /// intermission as it always did.
        /// </summary>
        private bool ShowStampOffer()
        {
            if (_tutorial || _run == null || itemOfferPanel == null || itemOfferButtons == null) return false;
            if (_run.StampSlotsFull) return false;

            _currentStampOffer = _run.OfferStamps(itemOfferButtons.Length);
            if (_currentStampOffer == null || _currentStampOffer.Count == 0) return false;

            _offerMode = OfferMode.Stamp;

            for (int i = 0; i < itemOfferButtons.Length; i++)
            {
                bool has = i < _currentStampOffer.Count;
                if (itemOfferButtons[i] != null) itemOfferButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                StampDefinition stamp = _currentStampOffer[i];
                if (itemOfferNames != null && i < itemOfferNames.Length && itemOfferNames[i] != null)
                    itemOfferNames[i].text = stamp.Symbol + "   " + stamp.Name;
                if (itemOfferDescs != null && i < itemOfferDescs.Length && itemOfferDescs[i] != null)
                    itemOfferDescs[i].text = stamp.Desc;
                if (itemOfferPics != null && i < itemOfferPics.Length && itemOfferPics[i] != null)
                {
                    // No stamp art yet; the glyph in the name carries it.
                    Sprite pic = Resources.Load<Sprite>("Stamps/" + stamp.Id);
                    itemOfferPics[i].sprite = pic;
                    itemOfferPics[i].enabled = pic != null;
                }
            }

            if (contextButton != null) contextButton.gameObject.SetActive(false);
            itemOfferPanel.SetActive(true);
            itemOfferPanel.transform.SetAsLastSibling();
            _offerShownAt = Time.unscaledTime;
            // After SetActive: the title carries a LocalizedText that rewrites itself in
            // OnEnable, so setting it earlier would be undone.
            if (offerTitle != null) offerTitle.text = Loc.T("ui.board.stamp_offer_title");
            return true;
        }

        private void PickStamp(int index)
        {
            if (_currentStampOffer == null || index < 0 || index >= _currentStampOffer.Count) return;

            if (sfx != null) sfx.UiClick();
            _run.AddStamp(_currentStampOffer[index]);
            _currentStampOffer = null;
            _offerMode = OfferMode.Item;

            if (itemOfferPanel != null) itemOfferPanel.SetActive(false);
            if (offerTitle != null) offerTitle.text = Loc.T("ui.board.offer_title");

            if (_intermissionAdvance) _run.Advance();
            LoadCurrentAccount();
        }

        /// <summary>Just the mechanical effects, for the offer card and the loadout list.</summary>
        private static string EffectSummary(ItemDefinition it)
        {
            var parts = new List<string>();
            if (it.WinLow != 0 || it.WinHigh != 0) parts.Add(Loc.T("ui.item.win_band", it.WinLow, it.WinHigh));
            if (it.HandSizeDelta != 0) parts.Add(Loc.T("ui.item.hand", Signed(it.HandSizeDelta)));
            if (it.TurnsDelta != 0) parts.Add(Loc.T("ui.item.turns", Signed(it.TurnsDelta)));
            if (System.Math.Abs(it.InterestRateMul - 1.0) > 0.001) parts.Add(Loc.T("ui.item.interest", it.InterestRateMul.ToString("0.##")));
            if (it.LastTurnAutoDeduct != 0) parts.Add(Loc.T("ui.item.last_turn_deduct", it.LastTurnAutoDeduct));
            return string.Join("   ", parts);
        }

        private static string DescribeItem(ItemDefinition it)
        {
            // A gamble has no numbers to summarise — EffectSummary reads the modifier
            // fields, and the whole point of these two is that the fields are empty until
            // something is rolled. Their rule is written out instead, or the card would
            // come up blank.
            string effect = it.ResolvesToRandomItem || it.IsCoinFlip
                ? Loc.T("item." + it.Id + ".effect")
                : EffectSummary(it);
            return string.IsNullOrEmpty(it.Flavor) ? effect : effect + "\n\n" + it.Flavor;
        }

        private static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        // ---- Event node (between-account 2-choice) ----

        private void ShowEvent()
        {
            if (eventPanel == null || eventButtons == null)
            {
                SetButton(ButtonAction.NextAccount);
                return;
            }

            _currentEvent = _run.OfferEvent();
            if (eventTitle != null) eventTitle.text = _currentEvent.Name;
            if (eventFlavor != null) eventFlavor.text = _currentEvent.Flavor;

            EventChoice[] choices = { _currentEvent.A, _currentEvent.B };
            for (int i = 0; i < eventButtons.Length; i++)
            {
                bool has = i < choices.Length;
                if (eventButtons[i] != null) eventButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                if (eventButtonLabels != null && i < eventButtonLabels.Length && eventButtonLabels[i] != null)
                    eventButtonLabels[i].text = choices[i].Label;
                if (eventButtonDetails != null && i < eventButtonDetails.Length && eventButtonDetails[i] != null)
                    eventButtonDetails[i].text = choices[i].Detail;
            }

            if (contextButton != null) contextButton.gameObject.SetActive(false);
            eventPanel.SetActive(true);
            eventPanel.transform.SetAsLastSibling();   // modal: sit above the board UI (pointer re-asserts on top)
        }

        private void ChooseEvent(int index)
        {
            if (_currentEvent == null) return;

            if (sfx != null) sfx.UiClick();
            EventChoice choice = index == 0 ? _currentEvent.A : _currentEvent.B;
            _run.ApplyEventChoice(choice);
            // Retire it here rather than when it was shown: OfferEvent has to stay
            // repeatable so re-entering the node shows the same event, not a new one.
            _run.MarkEventSeen(_currentEvent);
            _currentEvent = null;
            if (eventPanel != null) eventPanel.SetActive(false);

            ShowItemOffer();   // an event is always followed by the audit's item pick
        }

        // ---- Rendering ----

        private void SetStatus(string text, Color color, bool fade = false)
        {
            if (statusText == null) return;
            statusText.DOKill();
            statusText.text = text;
            statusText.color = color;
            statusText.alpha = 1f;
            // Account/audit-clear banners flash then fade so they don't linger over the
            // board; terminal messages (loss / run clear) are left up.
            if (fade)
                statusText.DOFade(0f, 0.6f).SetDelay(1.5f).SetEase(Ease.InQuad);
        }

        private void ClearTransientUI()
        {
            if (statusText != null) statusText.text = string.Empty;
            if (balanceText != null) balanceText.color = balanceNormal;
            if (interestPopText != null)
            {
                interestPopText.rectTransform.DOKill();
                interestPopText.rectTransform.anchoredPosition = _interestPopHome;
                interestPopText.alpha = 0f;
            }
        }

        private void UpdateProgress()
        {
            if (progressText == null) return;
            if (_tutorial) { progressText.text = Loc.T("ui.progress.tutorial"); return; }
            progressText.text = (useGeneratedRun && _run != null)
                ? Loc.T("ui.progress.audit", _run.AuditOrdinal.ToUpper(), _run.AccountInAudit, _run.AccountsPerAudit)
                : string.Empty;
        }

        /// <summary>
        /// Advance the detective's mood with the run. Silently no-ops until sprites
        /// are assigned, so the board works before the art exists.
        /// </summary>
        private void RefreshCast()
        {
            // Mood tracks the audit (0/1/2), not the account, so it matches the three
            // detective stages and the three BGM tracks.
            int audit = (useGeneratedRun && _run != null) ? _run.CurrentAudit : 0;

            if (detectiveImage != null)
            {
                if (detectiveStages != null && detectiveStages.Length > 0)
                {
                    Sprite s = detectiveStages[Mathf.Clamp(audit, 0, detectiveStages.Length - 1)];
                    if (s != null) detectiveImage.sprite = s;
                }
                // Mono art drawn white: the mood can be pure tint, no extra sprites needed.
                if (detectiveTints != null && detectiveTints.Length > 0)
                    detectiveImage.color = detectiveTints[Mathf.Clamp(audit, 0, detectiveTints.Length - 1)];
                else
                    TintIfArt(detectiveImage);
            }

            TintIfArt(snakeImage);
            TintIfArt(leftHandImage);
        }

        /// <summary>
        /// Slots ship as faint grey placeholders so the layout is visible before the
        /// art exists. Image.color multiplies, so that grey would wash out any sprite
        /// dropped in — swap to the real tint as soon as one is assigned.
        /// </summary>
        private void TintIfArt(Image slot)
        {
            if (slot != null && slot.sprite != null) slot.color = castTint;
        }

        /// <summary>
        /// List the cores picked this run. Without this the build is invisible: a
        /// widened win band shows up in the band label, but "Hand +1" or "Interest
        /// x0.5" leave no trace on the board at all.
        /// </summary>
        private void RefreshLoadout()
        {
            if (loadoutText == null) return;

            if (!useGeneratedRun || _run == null || _run.Items.Count == 0)
            {
                loadoutText.text = string.Empty;
                return;
            }

            var lines = new List<string>();
            foreach (ItemDefinition it in _run.Items)
                lines.Add($"{it.Name}\n<size=72%>{EffectSummary(it)}</size>");

            loadoutText.text = Loc.T("ui.loadout.header") + "\n\n" + string.Join("\n\n", lines);
        }

        private void RefreshAll()
        {
            if (balanceText != null) balanceText.text = MoneyFormat.Full(_session.Balance);
            if (turnsText != null) turnsText.text = _session.TurnsLeft.ToString();
            RefreshStamps();   // before the hand: the selection decides what the faces read
            RefreshHand();
            RefreshDeck();
            RefreshWinBand();
            RefreshTelegraph();
            RefreshDanger();
            RefreshDiscardButton();
            UpdateSteerButtons();
        }

        private void SetSteer(DrawMode mode)
        {
            if (sfx != null && _steer != mode) sfx.Steer();
            _steer = mode;
            UpdateSteerButtons();
        }

        private void UpdateSteerButtons()
        {
            if (steerButtons == null) return;
            for (int i = 0; i < steerButtons.Length; i++)
            {
                if (steerButtons[i] == null || steerButtons[i].image == null) continue;
                bool active = i < SteerOrder.Length && SteerOrder[i] == _steer;
                steerButtons[i].image.color = active ? steerActive : steerInactive;
            }
        }

        private void ToggleDiscard()
        {
            _discardMode = _session.CanDiscard && !_discardMode;
            if (sfx != null) sfx.UiClick();

            // Discarding and stamping are different verbs, and OnStampClicked already
            // drops discard mode for the same reason. Without the reverse, a hand still
            // showing stamped faces (a $18 card reading $9 in blue) would be discarded on
            // the number it is not — and discard mode suppresses the hover preview that
            // would otherwise correct it.
            if (_discardMode) _selectedStamp = null;
            RefreshAll();
        }

        private void RefreshDiscardButton()
        {
            if (!_session.CanDiscard) _discardMode = false;
            if (discardButton != null) discardButton.interactable = _session.CanDiscard;
            if (discardLabel != null)
                discardLabel.text = _discardMode
                    ? Loc.T("ui.discard.choose", _session.DiscardsLeftThisAccount)
                    : Loc.T("ui.discard.label", _session.DiscardsLeftThisAccount);
        }

        private void RefreshDeck()
        {
            int th = _session.DrawThreshold;
            if (deckThresholdText != null) deckThresholdText.text = Loc.T("ui.deck.threshold", th);

            var low = new List<int>();
            var high = new List<int>();
            foreach (Card c in _session.DrawPile)
            {
                if (c.Value <= th) low.Add(c.Value); else high.Add(c.Value);
            }
            low.Sort(); high.Sort();
            // Formatted for the DEF/AGG tray tooltips: what the steer does, then the
            // cards still in that half of the deck.
            string lowList = string.Join("  ", low.ConvertAll(v => MoneyFormat.Short(v)));
            string highList = string.Join("  ", high.ConvertAll(v => MoneyFormat.Short(v)));
            if (deckDefText != null) deckDefText.text = Loc.T("ui.deck.def", MoneyFormat.Short(th), lowList);
            if (deckAggText != null) deckAggText.text = Loc.T("ui.deck.agg", MoneyFormat.Short(th), highList);

            // Hand box: cards you still hold or can still draw vs cards already spent this
            // account. The deck recycles — spent cards reshuffle in when the draw pile runs
            // dry — so this reads as "left to play / used", not a one-way countdown.
            if (handCountText != null)
            {
                int inHand = _session.Hand.Count;
                int toDraw = _session.DrawPileCount;
                int spent = _session.DiscardPileCount;
                int total = inHand + toDraw + spent;
                handCountText.text =
                    Loc.T("ui.hand.count", inHand, toDraw, spent, total)
                    + (toDraw == 0 && spent > 0 ? Loc.T("ui.hand.reshuffle") : string.Empty);
            }
        }

        private void RefreshDanger()
        {
            // Balance turns to a warning color when no card can avoid overshoot this
            // turn (min hand value already exceeds the balance). Leave terminal
            // (win/lose) colors alone.
            if (balanceText != null && !_session.IsOver)
                balanceText.color = MinHandValue() > _session.Balance ? dangerColor : balanceNormal;

            // Countdown reddens under pressure.
            if (turnsText != null)
                turnsText.color = (!_session.IsOver && _session.TurnsLeft <= 2) ? countdownDanger : countdownNormal;
        }

        /// <summary>
        /// Smallest amount the hand can actually spend right now — under the selected
        /// stamp, not the printed face. Reading the face here would put the balance in
        /// its "no safe play" colour while a card on the table visibly shows a play that
        /// works, which is worse than no warning at all.
        /// </summary>
        private int MinHandValue()
        {
            int min = int.MaxValue;
            for (int i = 0; i < _session.Hand.Count; i++)
            {
                int v = _session.EffectiveValue(i, _selectedStamp);
                if (v < min) min = v;
            }
            return min;
        }

        private void RefreshWinBand()
        {
            if (winBandText == null) return;
            int lo = _session.WinLow, hi = _session.WinHigh;
            // Compact so it fits the status frame: symmetric bands use a single ± sign.
            winBandText.text = (lo == 0 && hi == 0) ? Loc.T("ui.winband.exact")
                : (lo == -hi)                       ? Loc.T("ui.winband.symmetric", MoneyFormat.Full(hi))
                :                                     Loc.T("ui.winband.range", MoneyFormat.Full(lo), MoneyFormat.Full(hi));
        }

        private void RefreshTelegraph()
        {
            if (interestTelegraphText == null) return;
            if (_session.InterestRate <= 0.0 || _session.IsOver)
            {
                interestTelegraphText.text = string.Empty;
                return;
            }
            interestTelegraphText.text = Loc.T("ui.interest.telegraph", MoneyFormat.Full(_session.ProjectedInterest));
        }

        /// <summary>
        /// Bind the desk's stamp props to what the run is carrying.
        ///
        /// A stamp reads as spent both when it has been pressed this account and when
        /// nothing in hand is a legal target for it — a root with no square on the table
        /// is unusable right now, and dimming it says so without a rules explanation.
        /// </summary>
        private void RefreshStamps()
        {
            if (stampSlots == null || _session == null) return;

            IReadOnlyList<StampDefinition> held =
                (!_tutorial && useGeneratedRun && _run != null) ? _run.Stamps : null;
            int count = held != null ? held.Count : 0;

            // The selection cannot outlive the thing it points at.
            if (_selectedStamp != null && (_session == null || _session.IsOver))
                _selectedStamp = null;

            for (int i = 0; i < stampSlots.Length; i++)
            {
                if (stampSlots[i] == null) continue;
                if (i >= count) { stampSlots[i].SetEmpty(); continue; }

                StampDefinition stamp = held[i];
                bool usable = !_session.IsOver && !_session.IsStampUsed(stamp) && HasLegalTarget(stamp);
                bool selected = _selectedStamp != null && _selectedStamp.Id == stamp.Id;

                // Deselect one that has gone unusable (spent, or its target left the hand).
                if (selected && !usable) { _selectedStamp = null; selected = false; }

                stampSlots[i].Bind(i, stamp, usable, selected, OnStampClicked);
            }
        }

        private bool HasLegalTarget(StampDefinition stamp)
        {
            for (int i = 0; i < _session.Hand.Count; i++)
                if (_session.CanUseStamp(stamp, i)) return true;
            return false;
        }

        private void RefreshHand()
        {
            if (cardSlots == null) return;

            IReadOnlyList<Card> hand = _session.Hand;
            bool over = _session.IsOver;
            int shown = Mathf.Min(hand.Count, cardSlots.Length);

            // Tutorial rails: a first-timer can't play a losing card. If a card would
            // finish the account, only finishing cards are live (teaching "land on 0");
            // otherwise every non-busting card stays live and the highest is spotlighted.
            // Steer and discard are never gated, so those verbs stay learnable.
            bool[] allowed = ComputeTutorialGate(hand, over, out int highlightIdx);

            for (int i = 0; i < cardSlots.Length; i++)
            {
                if (cardSlots[i] == null) continue;

                if (i < hand.Count)
                {
                    // Re-centre: hand size varies per account and shrinks as it empties.
                    var rt = (RectTransform)cardSlots[i].transform;
                    rt.anchoredPosition = new Vector2((i - (shown - 1) * 0.5f) * cardSpacing,
                                                      rt.anchoredPosition.y);
                    bool canClick = !over && (allowed == null || allowed[i]);
                    // With a stamp selected the slot prints what it would actually spend.
                    int effective = _session.EffectiveValue(i, _selectedStamp);
                    cardSlots[i].Bind(i, hand[i], effective, OnCardClicked, OnCardArm, OnCardHover, canClick);
                    cardSlots[i].SetHighlight(i == highlightIdx);
                }
                else
                {
                    cardSlots[i].SetEmpty();
                }
            }

            // Bind resets each slot's armed flag, so a hold that survived this refresh
            // (picking a stamp, for instance) has to be put back on.
            if (_armedCard >= hand.Count) _armedCard = -1;
            ApplyArmedCard();
        }

        /// <summary>
        /// Tutorial-only play gate. Returns null (no gating) outside the tutorial; otherwise
        /// a per-hand-index "may play" mask plus the index to spotlight (-1 for none).
        /// </summary>
        private bool[] ComputeTutorialGate(IReadOnlyList<Card> hand, bool over, out int highlightIdx)
        {
            highlightIdx = -1;
            if (!_tutorial || over || _discardMode) return null;

            var allowed = new bool[hand.Count];
            int winIdx = -1, bestSafe = -1, bestVal = int.MinValue;
            for (int i = 0; i < hand.Count; i++)
            {
                PlayPreview p = _session.PreviewPlay(i);
                bool safe = p.Outcome != PlayOutcome.Overshoot && p.Outcome != PlayOutcome.OutOfTurns;
                allowed[i] = safe;
                if (p.Outcome == PlayOutcome.Win && winIdx < 0) winIdx = i;
                if (safe && hand[i].Value > bestVal) { bestVal = hand[i].Value; bestSafe = i; }
            }

            if (winIdx >= 0)
            {
                // A finish is on the table — allow only finishing cards, spotlight one.
                for (int i = 0; i < hand.Count; i++)
                    allowed[i] = _session.PreviewPlay(i).Outcome == PlayOutcome.Win;
                highlightIdx = winIdx;
            }
            else
            {
                highlightIdx = bestSafe;
            }
            return allowed;
        }
    }
}
