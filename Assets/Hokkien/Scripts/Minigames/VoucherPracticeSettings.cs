using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class VoucherAdventureController
{
    private VoucherPracticeState practice;
    private bool practiceBusy;
    private bool practiceNeedsSync;
    private Difficulty practiceSelection;
    private GameObject practiceRoot;
    private Button practiceButton;
    private Button practiceConfirm;
    private Button practiceClose;
    private TMP_Text practiceStatus;
    private TMP_Text practiceDescription;
    private TMP_Text practiceConfirmLabel;
    private readonly Button[] practiceChoices = new Button[3];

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

    private bool ApplyPractice(VoucherPracticeState state)
    {
        if (!ValidPractice(state) || state.revision < practice.revision) return false;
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

        MakeText("Title", "Practice Settings", 195, 60, 40, FontStyles.Bold);
        practiceStatus = MakeText("Status", "", 128, 62, 23, FontStyles.Normal);
        for (int i = 0; i < practiceChoices.Length; i++)
        {
            var choice = (Difficulty)i;
            practiceChoices[i] = CreateButton(choice + "Choice", card, choice.ToString(), 24,
                () => { practiceSelection = choice; RefreshPracticeSettings(); }, out var rect, out _);
            SetCenteredRect(rect, new Vector2((i - 1) * 238, 47), new Vector2(205, 58));
        }
        practiceDescription = MakeText("Description", "", -63, 137, 23, FontStyles.Normal);
        practiceClose = CreateButton("Close", card, "Back", 22, ClosePracticeSettings, out var back, out _);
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
        practiceRoot.SetActive(true);
        practiceSelection = DefaultPracticeDifficulty;
        RefreshPracticeSettings();
        if (practiceNeedsSync) SyncPracticeSettings();
    }

    private void ClosePracticeSettings()
    {
        if (practiceBusy || !practiceRoot.activeSelf) return;
        practiceRoot.SetActive(false);
        ReleaseInteraction();
        SetPlayerPaused(false);
    }

    private void RefreshPracticeSettings(string notice = null)
    {
        bool unfinished = practice.supports_unfinished;
        int eligible = unfinished ? Array.FindAll(solvedOffers, solved => !solved).Length : CountStalls(null);
        int affected = unfinished ? AffectedStalls(practiceSelection)
            : practiceSelection == DefaultPracticeDifficulty ? 0 : eligible;
        practiceStatus.text = unfinished
            ? $"Current setting: {DefaultPracticeDifficulty}   |   Unfinished stalls: {eligible}"
                + (affected > 0 ? $"\nThis change applies to {affected} {(affected == 1 ? "stall" : "stalls")}." : "")
            : $"Current setting: {DefaultPracticeDifficulty}   |   Unopened stalls: {eligible}";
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
        practiceConfirmLabel.text = practiceNeedsSync ? "Refresh settings" : $"Use {practiceSelection} for {(unfinished ? "unfinished" : "new")} stalls";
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
            if (ApplyPractice(state)) ClosePracticeSettings();
            else { practiceNeedsSync = true; SyncPracticeSettings(); }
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
