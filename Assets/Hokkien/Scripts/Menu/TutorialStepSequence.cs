using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class TutorialStepSequence : MonoBehaviour
{
    [System.Serializable]
    public class TutorialStep
    {
        public string id;
        [TextArea(2, 4)]
        public string hintText;
        public GameObject highlightTarget;
    }

    public static TutorialStepSequence Instance { get; private set; }

    public TutorialStep[] steps;
    public GameObject hintBannerRoot;
    public TMP_Text hintBannerText;

    [Tooltip("Unique PlayerPrefs key for this sequence, e.g. \"TutorialGate_TutorialScene\".")]
    public string completionPrefsKey;

    public UnityEvent onSequenceComplete;

    public bool SequenceComplete => sequenceDone;

    public string CurrentStepId =>
        (steps != null && currentIndex >= 0 && currentIndex < steps.Length) ? steps[currentIndex].id : null;

    private int currentIndex = -1;
    private bool sequenceDone;
    private string pendingHintText;

    private void OnEnable()
    {
        Instance = this;
        HokkienInteractionState.ModeChanged += RefreshHintVisibility;

        sequenceDone = !string.IsNullOrEmpty(completionPrefsKey)
            && PlayerPrefs.GetInt(completionPrefsKey, 0) == 1;

        if (sequenceDone)
        {
            if (hintBannerRoot != null) hintBannerRoot.SetActive(false);
            return;
        }

        ShowStep(0);
    }

    private void OnDisable()
    {
        HokkienInteractionState.ModeChanged -= RefreshHintVisibility;
        if (Instance == this) Instance = null;
    }

    public void CompleteStep(string id)
    {
        if (sequenceDone || steps == null || currentIndex < 0 || currentIndex >= steps.Length)
        {
            return;
        }

        if (steps[currentIndex].id != id)
        {
            return;
        }

        if (steps[currentIndex].highlightTarget != null)
        {
            steps[currentIndex].highlightTarget.SetActive(false);
        }

        ShowStep(currentIndex + 1);
    }

    private void ShowStep(int index)
    {
        currentIndex = index;

        if (steps == null || index >= steps.Length)
        {
            Finish();
            return;
        }

        TutorialStep step = steps[index];
        pendingHintText = step.hintText;

        if (step.highlightTarget != null)
        {
            step.highlightTarget.SetActive(true);
        }

        RefreshHintVisibility();
    }

    public void SetHintText(string text)
    {
        if (sequenceDone || hintBannerText == null)
        {
            return;
        }

        pendingHintText = text;
        hintBannerText.text = text;
    }

    private void Finish()
    {
        sequenceDone = true;
        currentIndex = -1;

        if (hintBannerRoot != null)
        {
            hintBannerRoot.SetActive(false);
        }

        if (!string.IsNullOrEmpty(completionPrefsKey))
        {
            PlayerPrefs.SetInt(completionPrefsKey, 1);
        }

        onSequenceComplete?.Invoke();
    }

    private void RefreshHintVisibility()
    {
        if (hintBannerRoot == null || sequenceDone)
        {
            return;
        }

        bool inWorld = HokkienInteractionState.CurrentMode == HokkienInteractionMode.World;
        bool showBanner = inWorld || HokkienInteractionState.CurrentMode == HokkienInteractionMode.Dialogue;
        hintBannerRoot.SetActive(showBanner);

        // A step can complete while a dialogue is still open (e.g. PressE, the
        // moment a vendor conversation starts). Hold the banner text to the
        // step the player was on until they're back in World, so the next
        // step's hint doesn't flash in over the vendor's own dialogue line.
        if (inWorld && hintBannerText != null && pendingHintText != null)
        {
            hintBannerText.text = pendingHintText;
        }
    }
}
