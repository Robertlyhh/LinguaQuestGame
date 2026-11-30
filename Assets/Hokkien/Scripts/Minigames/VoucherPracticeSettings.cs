using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class VoucherAdventureController
{
    // A stall only holds two or three questions, so these thresholds are deliberately low.
    // Spending more attempts than this leaves nothing worth changing.
    private const int HintCalloutAttempts = 2;
    private const int GentleNudgeAttempts = 3;
    private const int StretchNudgeCleanAnswers = 4;
    private const int StretchNudgeShowsPerSession = 2;

    private enum NudgeSource
    {
        None,
        Gentle,
        Stretch
    }

    private VoucherPracticeState practice;
    private bool practiceBusy;
    private bool practiceNeedsSync;
    private Difficulty practiceSelection;
    private GameObject practiceRoot;
    private Button practiceButton;
    private Button practiceConfirm;
    private Button practiceClose;
    private TMP_Text practiceTitle;
    private TMP_Text practiceCloseLabel;
    private TMP_Text practiceStatus;
    private TMP_Text practiceDescription;
    private TMP_Text practiceConfirmLabel;
    private readonly Button[] practiceChoices = new Button[3];

    private Button gentleNudge;
    private Button stretchNudge;
    private TMP_Text stretchNudgeLabel;
    private Difficulty? suggestedDifficulty;
    private Difficulty? streakDifficulty;
    private NudgeSource panelSource;
    private string practiceNotice;
    private int cleanAnswers;
    private int stretchNudgeShows;
    private bool gentleNudgeShown;
    private bool stretchNudgeShownThisVisit;
    private bool stretchNudgeAccepted;
    private bool stretchNudgeDeclined;
    private bool pojViewedThisVisit;

    private void BuildPracticeNudges()
    {
        // The two nudges share one row with the feedback text they sit next to, so the
        // feedback keeps a wider right margin only while a nudge is on screen.
        gentleNudge = CreateButton(
            "GentleNudge", priceCheckPanel.transform, "Extra hint options", 18f, PreviewPracticeNudge,
            out RectTransform gentleRect, out _);
        SetCenteredRect(gentleRect, new Vector2(245f, -114f), new Vector2(290f, 44f));

        stretchNudge = CreateButton(
            "StretchNudge", basketPanel.transform, string.Empty, 18f, PreviewPracticeNudge,
            out RectTransform stretchRect, out stretchNudgeLabel);
        SetCenteredRect(stretchRect, new Vector2(245f, -90f), new Vector2(290f, 48f));

        HidePracticeNudges();
    }

    private void ResetPracticeNudges()
    {
        stretchNudgeShows = 0;
        stretchNudgeAccepted = false;
        stretchNudgeDeclined = false;
        practiceNotice = null;
        panelSource = NudgeSource.None;
        ResetPracticeNudgeVisit();
    }

    private void ResetPracticeNudgeVisit()
    {
        cleanAnswers = 0;
        streakDifficulty = null;
        suggestedDifficulty = null;
        gentleNudgeShown = false;
        stretchNudgeShownThisVisit = false;
        pojViewedThisVisit = false;
        HidePracticeNudges();
    }

    private void HidePracticeNudges()
    {
        HideGentleNudge();
        HideStretchNudge();
    }

    // The confirmation is shown once, on the next panel the player sees.
    private string TakePracticeNotice()
    {
        string notice = practiceNotice;
        practiceNotice = null;
        return notice;
    }

    private void HideGentleNudge()
    {
        if (gentleNudge != null) gentleNudge.gameObject.SetActive(false);
        SetFeedbackRightMargin(priceFeedback, 75f);
    }

    private void HideStretchNudge()
    {
        if (stretchNudge != null) stretchNudge.gameObject.SetActive(false);
        SetFeedbackRightMargin(purchaseFeedback, 75f);
    }

    private static void SetFeedbackRightMargin(TMP_Text feedback, float margin)
    {
        if (feedback == null) return;
        RectTransform rect = feedback.rectTransform;
        rect.offsetMax = new Vector2(-margin, rect.offsetMax.y);
    }

    // A hint the player has not opened yet is a cheaper remedy than changing difficulty,
    // so the callout is only ever shown while this question still has one left.
    private bool HintCalloutEligible =>
        activeVendorIndex >= 0
        && solvedOffers != null && !solvedOffers[activeVendorIndex]
        && questionHints != null && questionHints[activeVendorIndex] != null
        && offerQuestionAttempts != null
        && offerQuestionAttempts[activeVendorIndex] >= HintCalloutAttempts
        && questionHints[activeVendorIndex].Level
            < VoucherHints.Limit(StallDifficulty(activeVendorIndex));

    private void UpdateHintCallout()
    {
        bool show = HintCalloutEligible;
        if (hintButtonLabel != null) hintButtonLabel.color = show ? SuccessColor : TextColor;
        Outline outline = hintButton != null ? hintButton.GetComponent<Outline>() : null;
        if (outline != null) outline.effectDistance = show ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
    }

    // Only real submissions reach this. Restored progress also calls MarkQuestionCompleted.
    private void TrackPracticeAnswer(bool correct, bool finishesStall)
    {
        if (practice?.supports_unfinished != true || practiceNeedsSync) return;

        Difficulty stallDifficulty = StallDifficulty(activeVendorIndex);
        int attempts = offerQuestionAttempts[activeVendorIndex];
        if (streakDifficulty != stallDifficulty) cleanAnswers = 0;
        streakDifficulty = stallDifficulty;

        if (!correct)
        {
            cleanAnswers = 0;
            OfferGentleNudge(stallDifficulty, attempts);
            return;
        }

        cleanAnswers = attempts == 1 && questionHints[activeVendorIndex].Level == 0
            ? cleanAnswers + 1 : 0;
        if (!finishesStall) return;

        HideGentleNudge();
        OfferStretchNudge(stallDifficulty);
    }

    private void OfferGentleNudge(Difficulty stallDifficulty, int attempts)
    {
        if (gentleNudgeShown || attempts < GentleNudgeAttempts || stallDifficulty == Difficulty.Easy) return;
        if (questionHints[activeVendorIndex].Level < VoucherHints.Limit(stallDifficulty)) return;

        gentleNudgeShown = true;
        suggestedDifficulty = stallDifficulty == Difficulty.Hard ? Difficulty.Medium : Difficulty.Easy;
        SetFeedbackRightMargin(priceFeedback, 390f);
        gentleNudge.gameObject.SetActive(true);
    }

    private void OfferStretchNudge(Difficulty stallDifficulty)
    {
        if (stallDifficulty == Difficulty.Hard || stretchNudgeAccepted || stretchNudgeDeclined) return;
        if (stretchNudgeShownThisVisit || stretchNudgeShows >= StretchNudgeShowsPerSession) return;
        if (cleanAnswers < StretchNudgeCleanAnswers || pojViewedThisVisit) return;

        Difficulty target = stallDifficulty == Difficulty.Easy ? Difficulty.Medium : Difficulty.Hard;
        if (!HasAdjustableStall(target)) return;

        suggestedDifficulty = target;
        stretchNudgeShownThisVisit = true;
        stretchNudgeShows++;
        stretchNudgeLabel.SetText(target == Difficulty.Hard ? "Try Hard next?" : "Try Medium next?");
        SetFeedbackRightMargin(purchaseFeedback, 390f);
        stretchNudge.gameObject.SetActive(true);
    }

    // The stall that just finished cannot use a new setting, so it is not counted.
    private bool HasAdjustableStall(Difficulty target)
    {
        for (int i = 0; i < offers.Length; i++)
        {
            if (i == activeVendorIndex || solvedOffers[i] || StallDifficulty(i) == target) continue;
            return true;
        }

        return false;
    }

    private void PreviewPracticeNudge()
    {
        if (!suggestedDifficulty.HasValue || !vendorFlowActive || practiceRoot.activeSelf
            || !purchaseModalRoot.activeInHierarchy || PracticeRequestPending) return;

        NudgeSource source = gentleNudge.gameObject.activeSelf ? NudgeSource.Gentle : NudgeSource.Stretch;
        Difficulty target = suggestedDifficulty.Value;
        SetPriceInputFocused(false);
        purchaseModalRoot.SetActive(false);
        ShowPracticeSettings(target, source);
    }

    private static bool ValidPractice(VoucherPracticeState state) =>
        !string.IsNullOrEmpty(state?.default_difficulty) && state.stalls != null;

    private Difficulty DefaultPracticeDifficulty =>
        Enum.TryParse(practice?.default_difficulty, true, out Difficulty difficulty) ? difficulty : selectedDifficulty;

    private bool SpeedEligible => selectedDifficulty == Difficulty.Hard && (practice == null || practice.speed_bonus_eligible);

    private int HardStallCount => practice == null
        ? (selectedDifficulty == Difficulty.Hard ? offers.Length : 0)
        : CountStalls("hard");

    private int CountStalls(string lockedDifficulty)
    {
        int count = 0;
        foreach (var stall in practice.stalls)
            if ((string.IsNullOrEmpty(stall.locked_difficulty) ? null : stall.locked_difficulty) == lockedDifficulty)
                count++;
        return count;
    }

    private string LockedDifficulty(int vendorIndex)
    {
        if (practice == null || sessionVendorsByIndex == null || vendorIndex < 0 || vendorIndex >= sessionVendorsByIndex.Length)
            return null;
        string id = sessionVendorsByIndex[vendorIndex]?.offer_instance_id;
        foreach (var stall in practice.stalls)
            if (stall.offer_instance_id == id) return stall.locked_difficulty;
        return null;
    }

    private Difficulty StallDifficulty(int vendorIndex) =>
        Enum.TryParse(LockedDifficulty(vendorIndex), true, out Difficulty difficulty) ? difficulty : DefaultPracticeDifficulty;

    private bool PracticeRequestPending => practiceBusy || basketSyncInProgress || voucherAttemptInProgress
        || voucherCompletionInProgress || abandonRequestInProgress
        || (questionHints != null && Array.Exists(questionHints, hint => hint != null && hint.Saving));

    private bool PracticePanelOpen => practiceRoot != null && practiceRoot.activeSelf;

    private bool ApplyPractice(VoucherPracticeState state)
    {
        if (!ValidPractice(state) || state.revision < practice.revision) return false;
        if (state.default_difficulty != practice.default_difficulty)
        {
            cleanAnswers = 0;
            HidePracticeNudges();
        }

        practice = state;
        if (state.supports_unfinished)
        {
            foreach (var stall in state.stalls)
                ApplyStallProgress(stall);
        }

        practiceNeedsSync = false;
        if (!SpeedEligible) speedBonusAvailable = false;
        UpdateHud();
        return true;
    }

    private void ApplyStallProgress(VoucherStallDifficulty stall)
    {
        int i = FindVendorIndex(stall.vendor_id);
        var offer = stall.offer;
        if (i < 0 || offer?.questions == null || offer.questions.Length == 0
            || sessionVendorsByIndex[i]?.offer_instance_id != stall.offer_instance_id) return;

        sessionOffersByIndex[i] = offer;
        offerUnlocked[i] = true;
        solvedOffers[i] = stall.completed;
        int step = 0;
        while (step < offer.questions.Length && offer.questions[step].completed)
        {
            var answered = offer.questions[step++];
            MarkQuestionCompleted(i, ParseQuestionSkill(answered.skill), answered.first_try_correct);
        }
        if (offerQuestionSteps[i] != step || stall.completed) questionHints[i] = new HintProgress();
        offerQuestionSteps[i] = step;
        offerQuestionAttempts[i] = step < offer.questions.Length ? offer.questions[step].attempt_count : 0;
    }

    private int AffectedStalls(Difficulty target)
    {
        int count = 0;
        for (int i = 0; i < offers.Length; i++)
            if (!solvedOffers[i] && StallDifficulty(i) != target) count++;
        return count;
    }

    private void StartPracticeStall(VoucherSessionVendor vendor, int token)
    {
        string session = voucherSessionId;
        practiceBusy = true;
        APIManager.Instance.ChangeVoucherPractice(session, vendor.offer_instance_id,
            new VoucherPracticeRequest { expected_revision = practice.revision },
            state =>
            {
                if (this == null || voucherSessionId != session) return;
                practiceBusy = false;
                bool accepted = ApplyPractice(state);
                if (!IsVendorConversationValid(token)) return;
                if (accepted && !string.IsNullOrEmpty(LockedDifficulty(activeVendorIndex)))
                    FetchBackendDialogueNode(vendor.dialogue_node_id, token);
                else
                    ShowDialogueRetry("Check this stall again.", token, () => BeginBackendVendorDialogue(token));
            },
            error =>
            {
                if (this == null || voucherSessionId != session) return;
                practiceBusy = false;
                practiceNeedsSync = !ApplyPractice(error?.practice);
                if (IsVendorConversationValid(token))
                    ShowDialogueRetry("Could not open this stall. Please try again.", token, () => BeginBackendVendorDialogue(token));
            });
    }

    private void BuildPracticeSettings()
    {
        practiceRoot = CreateModalRoot("PracticeSettings", 0.65f);
        Transform card = CreatePanel("Card", practiceRoot.transform, new Vector2(900f, 535f)).transform;
        TMP_Text MakeText(string name, string value, float y, float height, float fontSize, FontStyles style)
        {
            var label = CreateText(name, card, value, fontSize, style);
            SetCenteredRect(label.rectTransform, new Vector2(0, y), new Vector2(790, height));
            label.alignment = TextAlignmentOptions.Center;
            return label;
        }

        practiceTitle = MakeText("Title", "Practice Settings", 195, 60, 40, FontStyles.Bold);
        practiceStatus = MakeText("Status", "", 128, 62, 23, FontStyles.Normal);
        for (int i = 0; i < practiceChoices.Length; i++)
        {
            var choice = (Difficulty)i;
            practiceChoices[i] = CreateButton(choice + "Choice", card, choice.ToString(), 24,
                () => { practiceSelection = choice; RefreshPracticeSettings(); }, out var rect, out _);
            SetCenteredRect(rect, new Vector2((i - 1) * 238, 47), new Vector2(205, 58));
        }
        practiceDescription = MakeText("Description", "", -63, 137, 23, FontStyles.Normal);
        practiceClose = CreateButton("Close", card, "Back", 22, ClosePracticeSettings, out var back, out practiceCloseLabel);
        SetCenteredRect(back, new Vector2(-230, -183), new Vector2(165, 58));
        practiceConfirm = CreateButton("Confirm", card, "", 22, ConfirmPracticeSettings, out var confirm, out practiceConfirmLabel);
        SetCenteredRect(confirm, new Vector2(125, -183), new Vector2(415, 58));
    }

    private void OpenPracticeSettings()
    {
        if (!gameActive || practice == null || vendorFlowActive || PracticeRequestPending || resultRoot.activeSelf
            || HokkienInteractionState.CurrentMode != HokkienInteractionMode.World
            || !HokkienInteractionState.TryEnter(HokkienInteractionMode.Menu, this)) return;
        SetBasketExpanded(false);
        SetPlayerPaused(true);
        ShowPracticeSettings(DefaultPracticeDifficulty);
    }

    private void ShowPracticeSettings(Difficulty selection, NudgeSource source = NudgeSource.None)
    {
        panelSource = source;
        practiceTitle.SetText(source switch
        {
            NudgeSource.Gentle => "Extra hints",
            NudgeSource.Stretch => "A bigger challenge",
            _ => "Practice Settings"
        });
        practiceCloseLabel.SetText(source == NudgeSource.Stretch
            ? "Not now"
            : source == NudgeSource.Gentle ? "Keep going" : "Back");
        practiceRoot.SetActive(true);
        practiceSelection = selection;
        RefreshPracticeSettings();
        if (practiceNeedsSync) SyncPracticeSettings();
    }

    private void ClosePracticeSettings()
    {
        if (practiceBusy || !practiceRoot.activeSelf) return;
        practiceRoot.SetActive(false);
        if (panelSource == NudgeSource.Stretch)
        {
            stretchNudgeDeclined = true;
            HideStretchNudge();
        }
        panelSource = NudgeSource.None;
        if (vendorFlowActive)
        {
            if (practiceNeedsSync) CloseDialogue();
            else ShowPurchasePanel();
            return;
        }
        ReleaseInteraction();
        SetPlayerPaused(false);
    }

    private static int QuestionsPerStall(Difficulty difficulty) => difficulty == Difficulty.Hard ? 3 : 2;

    private static string PracticeNoticeFor(Difficulty difficulty) => difficulty switch
    {
        Difficulty.Easy => "Extra hints on. Up to 3 hints per question.",
        Difficulty.Medium => "Medium on. Up to 2 hints per question.",
        _ => "Hard on. 1 hint per question, plus a challenge question."
    };

    private void RefreshPracticeSettings(string notice = null)
    {
        bool unfinished = practice.supports_unfinished;
        int eligible = unfinished ? Array.FindAll(solvedOffers, solved => !solved).Length : CountStalls(null);
        int affected = unfinished ? AffectedStalls(practiceSelection)
            : practiceSelection == DefaultPracticeDifficulty ? 0 : eligible;
        string stalls = unfinished ? $"{eligible} stalls left" : $"{eligible} stalls unopened";
        practiceStatus.text = $"Now: {DefaultPracticeDifficulty}   ·   {stalls}"
            + $"\nQuestions {QuestionsPerStall(DefaultPracticeDifficulty)} → {QuestionsPerStall(practiceSelection)}"
            + $"   ·   Hints {VoucherHints.Limit(DefaultPracticeDifficulty)} → {VoucherHints.Limit(practiceSelection)}";

        string description = practiceSelection switch
        {
            Difficulty.Easy => "Two questions per stall. Up to three hints per question.",
            Difficulty.Medium => "Two questions per stall. Up to two hints per question.",
            _ => "Three questions per stall, including a transfer challenge. One hint per question."
        };
        if (eligible == 0) description = unfinished ? "All stalls are complete." : "All stalls have started. Each keeps its current difficulty.";
        else if (SpeedEligible && practiceSelection != Difficulty.Hard)
            description += "\nApplying this change gives up the 90-second speed bonus for this visit, even if you switch back.";
        else if (practiceSelection == Difficulty.Hard && !SpeedEligible)
            description += "\nThe speed bonus is unavailable for this visit.";
        else description += unfinished ? "\nYou keep your correct answers and unlocked hints." : "\nStalls you have opened keep their difficulty.";
        practiceDescription.text = notice ?? description;

        for (int i = 0; i < practiceChoices.Length; i++)
        {
            SetDifficultyButtonSelected(practiceChoices[i], i == (int)practiceSelection);
            practiceChoices[i].interactable = eligible > 0 && !practiceBusy && !practiceNeedsSync;
        }
        practiceConfirmLabel.text = practiceNeedsSync ? "Refresh settings"
            : $"Use {practiceSelection} for {(unfinished ? "remaining" : "new")} stalls";
        practiceConfirm.interactable = !practiceBusy && (practiceNeedsSync || affected > 0);
        practiceClose.interactable = !practiceBusy;
    }

    private void SyncPracticeSettings()
    {
        string session = voucherSessionId;
        practiceBusy = true;
        RefreshPracticeSettings("Checking your saved settings...");
        APIManager.Instance.ReadVoucherSession(session, data =>
        {
            if (this == null || voucherSessionId != session) return;
            practiceBusy = false;
            bool saved = ApplyPractice(data?.practice);
            practiceSelection = DefaultPracticeDifficulty;
            RefreshPracticeSettings(saved ? null : "Could not verify settings. Please refresh.");
        }, error =>
        {
            if (this == null || voucherSessionId != session) return;
            practiceBusy = false;
            RefreshPracticeSettings("Could not verify settings. Please refresh.");
        });
    }

    private void ConfirmPracticeSettings()
    {
        if (!practiceRoot.activeSelf || PracticeRequestPending) return;
        if (practiceNeedsSync) { SyncPracticeSettings(); return; }
        if (!practiceConfirm.interactable) return;
        string session = voucherSessionId;
        practiceBusy = true;
        RefreshPracticeSettings("Saving your settings...");
        APIManager.Instance.ChangeVoucherPractice(session, null, new VoucherPracticeRequest
        {
            expected_revision = practice.revision,
            scope = practice.supports_unfinished ? "unfinished" : "unopened",
            expected_affected = AffectedStalls(practiceSelection),
            difficulty = practiceSelection.ToString().ToLowerInvariant()
        }, state =>
        {
            if (this == null || voucherSessionId != session) return;
            practiceBusy = false;
            if (!ApplyPractice(state))
            {
                practiceNeedsSync = true;
                SyncPracticeSettings();
                return;
            }

            if (panelSource == NudgeSource.Stretch) stretchNudgeAccepted = true;
            practiceNotice = PracticeNoticeFor(practiceSelection);
            panelSource = NudgeSource.None;
            ClosePracticeSettings();
        }, error =>
        {
            if (this == null || voucherSessionId != session) return;
            practiceBusy = false;
            if (!ApplyPractice(error?.practice)) { practiceNeedsSync = true; SyncPracticeSettings(); return; }
            practiceSelection = DefaultPracticeDifficulty;
            RefreshPracticeSettings("Your settings were refreshed. Review the current setting before choosing again.");
        });
    }
}
