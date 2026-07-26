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

        [Header("Single-level source (used when Use Generated Run is off)")]
        [SerializeField] private AccountDown.Data.AccountDefinition account;

        [Header("Inline config (fallback when no run and no AccountDefinition)")]
        [SerializeField] private int initialBalance = 100;
        [SerializeField] private float interestRate = 0.10f;
        [SerializeField] private int turns = 6;
        [SerializeField] private int handSize = 5;
        [SerializeField] private int[] deckValues = { 7, 13, 20, 5, 11, 17, 3, 9, 25, 15, 8, 4 };

        [Header("UI references — wire in scene")]
        [SerializeField] private TMP_Text balanceText;
        [SerializeField] private TMP_Text turnsText;
        [SerializeField] private TMP_Text interestPopText;   // pre-placed floating "+interest"
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text progressText;      // "ACCOUNT n/m"
        [SerializeField] private TMP_Text[] previewLabels;   // upcoming draws (read the deck)
        [SerializeField] private TMP_Text interestTelegraphText; // "+N next" enemy telegraph
        [SerializeField] private TMP_Text winBandText;       // "land on 0" / "land within -2..+2"
        [SerializeField] private CardButtonView[] cardSlots;
        [SerializeField] private Button contextButton;       // Restart / Next Account / New Run
        [SerializeField] private TMP_Text contextButtonLabel;

        [Header("Item offer (between-account pick)")]
        [SerializeField] private GameObject itemOfferPanel;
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

        /// <summary>One line per card played — the verbs, in the order they matter.</summary>
        private static readonly string[] TutorialSteps =
        {
            "Spend cards to empty the account. Land on EXACTLY 0 — under is a loss too.",
            "Every card you play draws a replacement. Watch the DECK strip: it shows what is left.",
            "STEER picks which half of the deck you draw from. DEF is the low cards, AGG the high ones.",
            "Stuck with the wrong number? DISCARD swaps a card. Free, twice per account.",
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
        private EventDefinition _currentEvent;
        private DrawMode _steer = DrawMode.Random;
        private bool _discardMode;
        private bool _tutorial;
        private int _tutorialStep;
        private bool _intermissionAdvance;   // audit-boundary item pick advances; the start pick does not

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
                        itemOfferButtons[i].onClick.AddListener(() => PickItem(idx));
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
            int i = Mathf.Clamp(_tutorialStep, 0, TutorialSteps.Length - 1);
            tutorialText.text = TutorialSteps[i];
        }

        // ---- Run / account lifecycle ----

        private void BeginRun()
        {
            if (useGeneratedRun)
            {
                int seed = masterSeed != 0 ? masterSeed : Random.Range(1, int.MaxValue);
                _run = new RunManager(seed, auditsPerRun, accountsPerAudit);
                LoadCurrentAccount();       // show account 1 behind the offer
                BeginIntermission(false);   // ...then pick a starting core (no event, no advance)
                return;
            }
            LoadCurrentAccount();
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
        }

        private AccountConfig ResolveConfig()
        {
            if (_tutorial) return TutorialAccount();
            if (useGeneratedRun && _run != null)
            {
                AccountConfig generated = _run.CurrentAccount();
                if (generated != null) return generated;
            }
            if (account != null) return account.ToConfig();
            return new AccountConfig(initialBalance, interestRate, turns, handSize, deckValues);
        }

        private void BindSession(AccountConfig config)
        {
            Unsubscribe();
            ItemModifiers mods = (useGeneratedRun && _run != null) ? _run.Loadout : null;
            _session = new GameSession(config, null, mods);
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
                case ButtonAction.NextAccount: contextButtonLabel.text = "Next Account →"; break;
                case ButtonAction.NewRun: contextButtonLabel.text = "New Run"; break;
                case ButtonAction.BackToMenu: contextButtonLabel.text = "Menu"; break;
                default: contextButtonLabel.text = "Restart"; break;
            }
        }

        private void OnContextButton()
        {
            if (sfx != null) sfx.UiClick();
            switch (_buttonAction)
            {
                case ButtonAction.NextAccount:
                    _run.Advance();
                    LoadCurrentAccount();
                    break;
                case ButtonAction.NewRun:
                    if (_run != null) _run.RestartRun(Random.Range(1, int.MaxValue));
                    LoadCurrentAccount();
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
            ClearTransientUI();
            SetButton(ButtonAction.RestartAccount);
            RefreshAll();
        }

        // ---- Input ----

        private void OnCardClicked(int handIndex)
        {
            if (_session.IsOver) return;
            if (_discardMode && _session.CanDiscard)
            {
                _session.DiscardCard(handIndex, _steer);
                _discardMode = false;
                if (sfx != null) sfx.Discard();
            }
            else
            {
                _discardMode = false;
                _session.PlayCard(handIndex, _steer);
            }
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

            if (!entering || _session.IsOver || _discardMode)
            {
                slot.HidePreview();
                return;
            }

            PlayPreview p = _session.PreviewPlay(handIndex);
            switch (p.Outcome)
            {
                case PlayOutcome.Win:
                    slot.ShowPreview($"{MoneyFormat.Full(p.Balance)}  CLEAR", winColor);
                    break;
                case PlayOutcome.Overshoot:
                    slot.ShowPreview($"{MoneyFormat.Full(p.Balance)}  BUST", loseColor);
                    break;
                case PlayOutcome.OutOfTurns:
                    slot.ShowPreview($"{MoneyFormat.Full(p.Balance)}  NO TURNS", loseColor);
                    break;
                default:
                    slot.ShowPreview(p.Interest > 0
                        ? $"{MoneyFormat.Full(p.Balance)}  (+{MoneyFormat.Full(p.Interest)})"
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
                SetStatus("That is the whole game. The real accounts bite back.", winColor);
                SetButton(ButtonAction.BackToMenu);
                return;
            }

            if (useGeneratedRun && _run != null)
            {
                if (_run.AccountNumber >= _run.AccountsPerRun)
                {
                    // Run cleared: police arrive (siren) but the frog is relaxed (croak).
                    // If a finale reveal is wired, let it stage the siren/door/detective
                    // itself; otherwise fall back to the bare SFX.
                    SetEndPopupCopy(true);
                    if (finaleReveal != null) finaleReveal.Play();
                    else if (sfx != null) { sfx.Siren(); sfx.FrogCroak(); }
                    SetStatus("ALL ACCOUNTS LAUNDERED. Run cleared.", winColor);
                    SetButton(ButtonAction.NewRun);
                }
                else if (_run.AtAuditEnd)   // last account of an audit (not the last audit)
                {
                    SetStatus($"{_run.AuditOrdinal} audit cleared.", winColor, fade: true);
                    BeginIntermission(true);
                }
                else
                {
                    SetStatus("0. EXACTLY. On to the next account.", winColor, fade: true);
                    SetButton(ButtonAction.NextAccount);
                }
            }
            else
            {
                SetStatus("0. EXACTLY.", winColor, fade: true);
                SetButton(ButtonAction.RestartAccount);
            }
        }

        private void OnOvershoot()
        {
            // Audio + staging are handled by OnLost (which fires right after).
            if (balanceText != null) balanceText.color = loseColor;
            SetStatus("OVERSHOT — you owe worse people now.", loseColor);
            SetLossButton();
        }

        private void OnLost()
        {
            // The full lose ending (siren + dog raid) only plays if you go down in the
            // final audit; failing earlier just hisses and drops the fail popup.
            bool finalAudit = useGeneratedRun && _run != null && _run.CurrentAudit >= 2;
            SetEndPopupCopy(false);
            // Overshoot already set a richer message; only fill the turn-exhaustion case.
            if (statusText != null && string.IsNullOrEmpty(statusText.text))
                SetStatus("Time's up. The account is still hot.", loseColor);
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
                endTitle.text = won ? "the books are clean." : "the books are closed.";
            if (endRetryLabel != null)
                endRetryLabel.text = won ? "NEW RUN" : "RETRY";
        }

        private void SetLossButton()
        {
            // Losing the tutorial should not start a real run — just let them retry it.
            if (_tutorial) { SetButton(ButtonAction.RestartAccount); return; }
            SetButton(useGeneratedRun && _run != null ? ButtonAction.NewRun : ButtonAction.RestartAccount);
        }

        // ---- Item offer (between-account pick) ----

        private void ShowItemOffer()
        {
            if (itemOfferPanel == null || itemOfferButtons == null)
            {
                // No offer UI wired — fall back to a plain advance.
                SetButton(ButtonAction.NextAccount);
                return;
            }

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
        }

        private void PickItem(int index)
        {
            if (_currentOffer == null || index < 0 || index >= _currentOffer.Count) return;

            if (sfx != null) sfx.UiClick();
            _run.AddItem(_currentOffer[index]);
            _currentOffer = null;
            if (itemOfferPanel != null) itemOfferPanel.SetActive(false);

            if (_intermissionAdvance) _run.Advance();   // boundary pick moves to the next audit
            LoadCurrentAccount();                        // start pick just re-generates account 1
        }

        /// <summary>Just the mechanical effects, for the offer card and the loadout list.</summary>
        private static string EffectSummary(ItemDefinition it)
        {
            var parts = new List<string>();
            if (it.WinLow != 0 || it.WinHigh != 0) parts.Add($"Land within [{it.WinLow}, +{it.WinHigh}]");
            if (it.HandSizeDelta != 0) parts.Add($"Hand {Signed(it.HandSizeDelta)}");
            if (it.TurnsDelta != 0) parts.Add($"Turns {Signed(it.TurnsDelta)}");
            if (System.Math.Abs(it.InterestRateMul - 1.0) > 0.001) parts.Add($"Interest x{it.InterestRateMul:0.##}");
            if (it.LastTurnAutoDeduct != 0) parts.Add($"Final turn -{it.LastTurnAutoDeduct}");
            return string.Join("   ", parts);
        }

        private static string DescribeItem(ItemDefinition it)
        {
            string effect = EffectSummary(it);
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
            if (_tutorial) { progressText.text = "TUTORIAL"; return; }
            progressText.text = (useGeneratedRun && _run != null)
                ? $"{_run.AuditOrdinal.ToUpper()} AUDIT · {_run.AccountInAudit}/{_run.AccountsPerAudit}"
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

            loadoutText.text = "CORES\n\n" + string.Join("\n\n", lines);
        }

        private void RefreshAll()
        {
            if (balanceText != null) balanceText.text = MoneyFormat.Full(_session.Balance);
            if (turnsText != null) turnsText.text = _session.TurnsLeft.ToString();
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
            RefreshDiscardButton();
        }

        private void RefreshDiscardButton()
        {
            if (!_session.CanDiscard) _discardMode = false;
            if (discardButton != null) discardButton.interactable = _session.CanDiscard;
            if (discardLabel != null)
                discardLabel.text = _discardMode
                    ? $"pick a card ({_session.DiscardsLeftThisAccount})"
                    : $"Discard ({_session.DiscardsLeftThisAccount})";
        }

        private void RefreshDeck()
        {
            int th = _session.DrawThreshold;
            if (deckThresholdText != null) deckThresholdText.text = "threshold " + th;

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
            if (deckDefText != null) deckDefText.text = $"DEF · draw LOW (≤{MoneyFormat.Short(th)})\n<size=90%>{lowList}</size>";
            if (deckAggText != null) deckAggText.text = $"AGG · draw HIGH (>{MoneyFormat.Short(th)})\n<size=90%>{highList}</size>";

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
                    $"HAND  {inHand} held · {toDraw} to draw\nused {spent} / {total}"
                    + (toDraw == 0 && spent > 0 ? "\n<size=80%>(used cards reshuffle back)</size>" : string.Empty);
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

        private int MinHandValue()
        {
            int min = int.MaxValue;
            foreach (Card c in _session.Hand)
                if (c.Value < min) min = c.Value;
            return min;
        }

        private void RefreshPreview()
        {
            if (previewLabels == null) return;
            IReadOnlyList<Card> upcoming = _session.PeekUpcoming(previewLabels.Length);
            for (int i = 0; i < previewLabels.Length; i++)
            {
                if (previewLabels[i] == null) continue;
                previewLabels[i].text = i < upcoming.Count ? MoneyFormat.Short(upcoming[i].Value) : string.Empty;
            }
        }

        private void RefreshWinBand()
        {
            if (winBandText == null) return;
            int lo = _session.WinLow, hi = _session.WinHigh;
            // Compact so it fits the status frame: symmetric bands use a single ± sign.
            winBandText.text = (lo == 0 && hi == 0) ? "win  land on $0"
                : (lo == -hi)                       ? $"win  $0 (±{MoneyFormat.Full(hi)})"
                :                                     $"win  [{MoneyFormat.Full(lo)}, {MoneyFormat.Full(hi)}]";
        }

        private void RefreshTelegraph()
        {
            if (interestTelegraphText == null) return;
            if (_session.InterestRate <= 0.0 || _session.IsOver)
            {
                interestTelegraphText.text = string.Empty;
                return;
            }
            interestTelegraphText.text = $"interest +{MoneyFormat.Full(_session.ProjectedInterest)} next";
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
                    cardSlots[i].Bind(i, hand[i], OnCardClicked, OnCardHover, canClick);
                    cardSlots[i].SetHighlight(i == highlightIdx);
                }
                else
                {
                    cardSlots[i].SetEmpty();
                }
            }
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
