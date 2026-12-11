using UnityEngine;
using TMPro;

public class TutorialNPC : MonoBehaviour
{
    // Tracks the tutorial conversation currently on screen.
    private static TutorialNPC activeConversation;

    public GameObject interactionPrompt; // "Press E" UI
    public GameObject arrowContainer;     // Tracking Arrow

    [Header("Dialogue UI")]
    public GameObject dialoguePanel;
    public TMP_Text dialogueText;
    
    [Header("Dialogue Lines")]
    [TextArea(2, 5)]
    public string[] dialogueLines; // Array to hold your 2-3 sentences
    private int currentLine = 0;   // Keeps track of which sentence we are on

    private bool isPlayerNearby = false;
    private bool isTalking = false;
    private bool hasCompletedDialogueOnce = false;

    private void OnEnable()
    {
        HokkienInteractionState.ModeChanged += RefreshInteractionPrompt;
    }

    private void OnDisable()
    {
        HokkienInteractionState.ModeChanged -= RefreshInteractionPrompt;
    }

    void Start()
    {
        if (interactionPrompt != null) interactionPrompt.SetActive(false);
        if (arrowContainer != null) arrowContainer.SetActive(true);
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
    }

    void Update()
    {
        if (isTalking)
        {
            if (dialoguePanel != null && dialoguePanel.activeInHierarchy &&
                HokkienInteractionState.DialogueAdvancePressed(this))
                ContinueDialogue();
            return;
        }

        if (isPlayerNearby
            && HokkienInteractionState.CurrentMode == HokkienInteractionMode.World
            && IsPressEAllowedByTutorial()
            && Input.GetKeyDown(KeyCode.E))
        {
            StartDialogue();
        }
    }

    private bool IsPressEAllowedByTutorial()
    {
        TutorialStepSequence sequence = TutorialStepSequence.Instance;
        if (sequence == null || sequence.SequenceComplete) { return true; }

        string stepId = sequence.CurrentStepId;
        return stepId == "PressE" || stepId == "Settings" || stepId == "TaskList";
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !isTalking)
        {
            isPlayerNearby = true;
            RefreshInteractionPrompt();
            if (arrowContainer != null) arrowContainer.SetActive(false); 
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerNearby = false;
            if (!isTalking)
            {
                if (interactionPrompt != null) interactionPrompt.SetActive(false);
                if (arrowContainer != null) arrowContainer.SetActive(true); 
            }
        }
    }

    void StartDialogue()
    {
        if (dialogueLines.Length == 0) return; // Safety check in case you forgot to type anything!
        if (!HokkienInteractionState.TryEnter(HokkienInteractionMode.Dialogue, this)) return;

        activeConversation = this;
        isTalking = true;
        currentLine = 0; // Always start at the first sentence

        TutorialStepSequence.Instance?.CompleteStep("PressE");

        if (interactionPrompt != null) interactionPrompt.SetActive(false);
        if (arrowContainer != null) Destroy(arrowContainer); // Get rid of the arrow
        
        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        dialogueText.text = dialogueLines[currentLine];
    }

    // ==========================================
    // UI BUTTON METHODS
    // ==========================================

    public void ContinueDialogue()
    {
        Debug.Log("Continue button");
        currentLine++; // Move to the next sentence in the list

        // Check if we still have lines left to show
        if (currentLine < dialogueLines.Length)
        {
            dialogueText.text = dialogueLines[currentLine];
        }
        else
        {
            // If we ran out of lines, just close the dialogue automatically
            CloseDialogueInternal();
        }
    }

    public void CloseDialogue()
    {
        // On the very first playthrough, force the player to read every line
        // before they can dismiss it via the X button or Escape.
        if (!hasCompletedDialogueOnce && currentLine < dialogueLines.Length - 1)
        {
            return;
        }

        CloseDialogueInternal();
    }

    private void CloseDialogueInternal()
    {
        hasCompletedDialogueOnce = true;

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        isTalking = false; // Resets so the player can press E to read it again if they want

        if (activeConversation == this)
        {
            activeConversation = null;
        }

        HokkienInteractionState.Exit(this);
        RefreshInteractionPrompt();
    }

    public static bool TryHandleEscapeForActiveConversation()
    {
        if (activeConversation == null || !activeConversation.isTalking)
        {
            return false;
        }

        activeConversation.CloseDialogue();
        return true;
    }

    private void OnDestroy()
    {
        if (activeConversation == this)
        {
            activeConversation = null;
        }

        HokkienInteractionState.Exit(this);
    }

    private void RefreshInteractionPrompt()
    {
        if (interactionPrompt == null)
        {
            return;
        }

        if (!isPlayerNearby)
        {
            // Not near the vendor yet — proximity triggers (not global mode
            // changes) are responsible for this prompt's visibility right now,
            // so a mode change elsewhere (e.g. Tutorial Panel auto-opening)
            // should not hide it prematurely.
            return;
        }

        bool showPrompt = !isTalking
            && HokkienInteractionState.CurrentMode == HokkienInteractionMode.World;
        interactionPrompt.SetActive(showPrompt);
    }
}
