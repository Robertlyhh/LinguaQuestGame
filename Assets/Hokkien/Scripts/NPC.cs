using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using DG.Tweening;

public class NPC : MonoBehaviour, IInteractable
{
    // Only one vendor conversation can own Escape at a time.
    private static NPC activeConversation;

    [Header("NPC Identity")]
    public string vendorId;
    public Sprite npcPortrait;

    [Header("Settings")]
    public float typingSpeed = 0.05f;
    public float notificationDuration = 2f;
    public float autoAdvanceDelay = 0.5f;

    [Header("Dialogue Length Limit")]
    [Tooltip("Max characters a backend translation may have in the dialogue box. 0 disables the check.")]
    public int maxDialogueChars = 75;
    public string overLimitMessage = "translation overloaded";

    [Header("UI References")]
    public GameObject dialoguePanel;
    public TMP_Text nameText;
    public Image portraitImage;
    public TMP_Text dialogueText;
    public Transform optionsContainer;
    public GameObject optionButtonPrefab;
    public Button continueButton;
    public WordHoverHandler wordHoverHandler;

    [Header("Audio")]
    public Button audioButton;
    public AudioSource audioSource;

    [Header("Option POJ / Audio Generation")]
    public AdminTranslationImporter translationImporter;

    [Header("Translation Toggle")]
    public Button translationToggleButton;
    public TMP_Text translationToggleLabel;

    [Header("Item Notification UI")]
    public GameObject itemNotificationPanel;
    public Image notificationItemIcon;
    public TMP_Text notificationItemName;

    [Header("Player Control")]
    public frogMove playerMovement;

    private enum TranslationMode { Original, Hokkien, POJ }
    private enum DialogueSpeaker { Npc, Player }

    private CanvasGroup panelCanvasGroup;
    private Button dialogueCloseButton;
    private DialogueResponseData currentNode;
    private Coroutine typingRoutine;
    private bool isTyping;
    private bool legacyPlayerTurn;
    private string currentNpcName;
    private int conversationToken;
    private bool conversationActive;

    private TranslationMode translationMode = TranslationMode.Original;
    private AudioClip currentClip;
    private readonly HashSet<string> autoPlayedNodeIds = new HashSet<string>();
    private readonly Dictionary<string, AudioClip> optionAudioClips = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, TMP_Text> optionTextLabels = new Dictionary<string, TMP_Text>();
    private bool optionSelectionInProgress;

    private void Start()
    {
        StartCoroutine(PrewarmDialogue());
    }

    private void Update()
    {
        if (!conversationActive || !dialoguePanel.activeInHierarchy ||
            !HokkienInteractionState.DialogueAdvancePressed(this))
            return;

        if (isTyping)
            SkipTyping();
        else if (continueButton != null && continueButton.isActiveAndEnabled && continueButton.IsInteractable())
            continueButton.onClick.Invoke();
    }

    private void Awake()
    {
        panelCanvasGroup = dialoguePanel.GetComponent<CanvasGroup>();
        panelCanvasGroup.alpha = 0;
        dialoguePanel.SetActive(false);

        if (playerMovement == null)
            playerMovement = FindObjectOfType<frogMove>();

        if (wordHoverHandler == null && dialogueText != null)
            wordHoverHandler = dialogueText.GetComponent<WordHoverHandler>();

        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        // Add a fallback for stale scene button bindings.
        dialogueCloseButton = FindButtonByName(dialoguePanel, "CloseButton");
        if (dialogueCloseButton != null)
            dialogueCloseButton.onClick.AddListener(EndActiveConversation);

        if (itemNotificationPanel != null)
            itemNotificationPanel.SetActive(false);

        if (audioButton != null)
        {
            audioButton.gameObject.SetActive(false);
            audioButton.onClick.AddListener(OnAudioButtonPressed);
        }

        if (translationImporter == null)
        {
            translationImporter = FindObjectOfType<AdminTranslationImporter>();
            if (translationImporter == null)
                translationImporter = gameObject.AddComponent<AdminTranslationImporter>();
        }

        if (translationToggleButton != null)
        {
            translationToggleButton.gameObject.SetActive(false);
            translationToggleButton.onClick.AddListener(OnTranslationTogglePressed);
        }
    }

    public bool CanInteract() => HokkienInteractionState.CurrentMode == HokkienInteractionMode.World
        && !dialoguePanel.activeSelf;

    public static bool TryHandleEscapeForActiveConversation()
    {
        if (activeConversation == null || !activeConversation.conversationActive)
        {
            return false;
        }

        activeConversation.EndDialogue();
        return true;
    }

    private static void EndActiveConversation()
    {
        // Always close the conversation currently on screen.
        activeConversation?.EndDialogue();
    }

    private static Button FindButtonByName(GameObject root, string buttonName)
    {
        if (root == null)
            return null;

        foreach (Button button in root.GetComponentsInChildren<Button>(true))
        {
            if (button.name == buttonName)
                return button;
        }

        return null;
    }

    private IEnumerator PrewarmDialogue()
    {
        if (string.IsNullOrEmpty(vendorId))
            yield break;

        while (APIManager.Instance == null)
            yield return null;

        APIManager.Instance.GetVendorProfile(vendorId,
            vendor =>
            {
                if (!string.IsNullOrEmpty(vendor.dialogue_node_id))
                    APIManager.Instance.PrefetchDialogueNode(vendor.dialogue_node_id);
            },
            _ => { });
    }

    public void Interact()
    {
        if (isTyping)
        {
            SkipTyping();
            return;
        }

        if (!dialoguePanel.activeSelf)
            BeginConversation();
        else
            EndDialogue();
    }

    private void BeginConversation()
    {
        if (!HokkienInteractionState.TryEnter(HokkienInteractionMode.Dialogue, this))
        {
            return;
        }

        activeConversation = this;
        conversationToken++;
        conversationActive = true;
        legacyPlayerTurn = false;
        // Reopening a conversation should replay its audio.
        autoPlayedNodeIds.Clear();
        SetPlayerMovementPaused(true);
        dialoguePanel.SetActive(true);
        portraitImage.sprite = npcPortrait;
        dialogueText.SetText("...");
        nameText.SetText("...");
        ClearOptions();

        if (audioButton != null) audioButton.gameObject.SetActive(false);
        if (translationToggleButton != null) translationToggleButton.gameObject.SetActive(false);

        StopAudio();
        currentClip = null;
        panelCanvasGroup.DOFade(1, 0.3f);

        int token = conversationToken;

        string vendorBaseUrl = APIManager.Instance.GetVendorBaseUrl(vendorId).TrimEnd('/');
        Debug.Log($"[NPC] Interact resolved vendorId '{vendorId}' -> {vendorBaseUrl}/api/v1/vendors/{vendorId}");

        APIManager.Instance.GetVendorProfile(vendorId, vendor =>
        {
            if (!IsConversationValid(token))
                return;

            currentNpcName = vendor.vendor_name;
            nameText.SetText(currentNpcName);

            Debug.Log($"[NPC] Vendor '{currentNpcName}' resolved dialogue_node_id '{vendor.dialogue_node_id}'");
            FetchNode(vendor.dialogue_node_id, token);
        }, err =>
        {
            if (IsConversationValid(token))
                EndDialogue();
        });
    }

    private void FetchNode(string nodeId, int token)
    {
        if (!IsConversationValid(token))
            return;

        if (APIManager.Instance == null)
        {
            EndDialogue();
            return;
        }

        if (!APIManager.Instance.HasDialogueNodeCached(nodeId))
            dialogueText.SetText("...");

        // A cached response can show the next button synchronously.
        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        translationMode = TranslationMode.Original;

        if (audioButton != null) audioButton.gameObject.SetActive(false);
        if (translationToggleButton != null) translationToggleButton.gameObject.SetActive(false);

        StopAudio();
        currentClip = null;

        APIManager.Instance.GetDialogueNode(nodeId,
            response =>
            {
                if (IsConversationValid(token))
                    OnNodeReceived(response, token, nodeId);
            },
            err =>
            {
                if (IsConversationValid(token))
                    EndDialogue();
            });
    }

    private void OnNodeReceived(DialogueResponseData response, int token, string nodeId)
    {
        if (!IsConversationValid(token))
            return;

        if (response.dialogue == null) { EndDialogue(); return; }

        currentNode = response;
        optionSelectionInProgress = false;
        optionAudioClips.Clear();
        optionTextLabels.Clear();
        ClearOptions();

        DialogueSpeaker speaker = ResolveSpeaker(response);
        if (speaker == DialogueSpeaker.Player)
        {
            PlayerIdentity player = PlayerIdentity.Instance;
            nameText.SetText(player != null && !string.IsNullOrWhiteSpace(player.playerName)
                ? player.playerName
                : "Player");
            portraitImage.sprite = player != null && player.playerPortrait != null
                ? player.playerPortrait
                : npcPortrait;
        }
        else
        {
            nameText.SetText(currentNpcName);
            portraitImage.sprite = npcPortrait;
        }

        // Load audio clip from URL if available
        if (!string.IsNullOrEmpty(response.dialogue.audio))
            StartCoroutine(LoadAudioClip(BuildAudioUrl(response.dialogue.audio, nodeId), token, nodeId));

        if (response.options != null)
        {
            foreach (DialogueOption option in response.options)
            {
                if (option != null && !string.IsNullOrWhiteSpace(option.option_id)
                    && !string.IsNullOrWhiteSpace(option.audio))
                {
                    StartCoroutine(LoadOptionAudioClip(option, token, nodeId));
                }
            }
        }


        // Show translation toggle when any translation exists
        bool hasTranslation = !string.IsNullOrEmpty(response.dialogue.translation_HAN)
                   || !string.IsNullOrEmpty(response.dialogue.translation_POJ);
        if (translationToggleButton != null)
        {
            translationToggleButton.gameObject.SetActive(hasTranslation);
            UpdateTranslationToggleLabel();
        }

        WordHoverHandler handler = wordHoverHandler;
        if (handler == null && dialogueText != null)
        {
            handler = dialogueText.GetComponent<WordHoverHandler>();
            wordHoverHandler = handler;
        }

        if (handler != null)
        {
            handler.SetupDialogue(currentNode.dialogue);
            isTyping = false;
            ProcessAfterTyping();
            PrefetchLikelyNextNodes(currentNode);
            return;
        }

        typingRoutine = StartCoroutine(TypeLine(currentNode.dialogue.text));
        PrefetchLikelyNextNodes(currentNode);
    }

    private void PrefetchLikelyNextNodes(DialogueResponseData node)
    {
        if (node == null || APIManager.Instance == null)
            return;

        var nextIds = new HashSet<string>();

        if (node.next_nodes != null)
        {
            foreach (var nextId in node.next_nodes)
            {
                if (!string.IsNullOrEmpty(nextId))
                    nextIds.Add(nextId);
            }
        }

        if (node.options != null)
        {
            foreach (var option in node.options)
            {
                if (!string.IsNullOrEmpty(option.next_node))
                    nextIds.Add(option.next_node);
            }
        }

        foreach (var nextId in nextIds)
            APIManager.Instance.PrefetchDialogueNode(nextId);
    }

    private DialogueSpeaker ResolveSpeaker(DialogueResponseData node)
    {
        DialogueContent dialogue = node?.dialogue;
        string speakerType = dialogue?.speaker_type?.Trim();
        if (string.Equals(speakerType, "PLAYER", System.StringComparison.OrdinalIgnoreCase))
            return DialogueSpeaker.Player;

        if (string.Equals(speakerType, "NPC", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(speakerType, "VENDOR", System.StringComparison.OrdinalIgnoreCase))
            return DialogueSpeaker.Npc;

        bool legacyVendorOverride = dialogue?.text ==
                "Welcome! Our shaved ice is very refreshing! What toppings would you like?"
            || dialogue?.text == "Here you go! Enjoy!"
            || node?.options?.Length > 0;

        if (!string.IsNullOrWhiteSpace(speakerType))
            Debug.LogWarning($"[NPC] Unknown speaker_type '{speakerType}' in '{dialogue?.dialogue_id}'.");

        // Existing nodes still rely on turn order until speaker metadata is available.
        return !legacyVendorOverride && legacyPlayerTurn
            ? DialogueSpeaker.Player
            : DialogueSpeaker.Npc;
    }

    private IEnumerator LoadAudioClip(string url, int token, string nodeId)
    {
        using var req = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(url, AudioType.UNKNOWN);
        yield return req.SendWebRequest();

        if (!IsConversationValid(token))
            yield break;

        if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            currentClip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req);
            if (audioButton != null)
                audioButton.gameObject.SetActive(true);

            if (!string.IsNullOrEmpty(nodeId) && autoPlayedNodeIds.Add(nodeId) && audioSource != null)
            {
                audioSource.clip = currentClip;
                audioSource.Play();
            }
        }
        else
        {
            Debug.LogWarning($"[NPC] Failed to load audio: {req.error}");
        }
    }

    private IEnumerator LoadOptionAudioClip(DialogueOption option, int token, string nodeId)
    {
        string url = BuildAudioUrl(option.audio, nodeId);
        using var req = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(url, AudioType.UNKNOWN);
        yield return req.SendWebRequest();

        if (!IsConversationValid(token) || currentNode?.options == null)
            yield break;

        if (req.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            optionAudioClips[option.option_id] = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(req);
        }
        else
        {
            Debug.LogWarning($"[NPC] Failed to load option audio '{option.option_id}': {req.error}");
        }
    }

    private string BuildAudioUrl(string audioPath, string nodeId)
    {
        if (audioPath.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase)
            || audioPath.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase))
        {
            return audioPath;
        }

        return APIManager.Instance.GetDialogueBaseUrl(nodeId).TrimEnd('/')
            + "/" + audioPath.TrimStart('/');
    }

    private bool IsOnScreen() => conversationActive && activeConversation == this;

    private void OnAudioButtonPressed()
    {
        if (!IsOnScreen() || audioSource == null || currentClip == null) return;

        if (audioSource.isPlaying)
        {
            audioSource.Stop();
            return;
        }

        audioSource.clip = currentClip;
        audioSource.Play();
    }

    private void StopAudio()
    {
        if (audioSource != null && audioSource.isPlaying)
            audioSource.Stop();
    }

    private void OnTranslationTogglePressed()
    {
        // Every vendor listens to the shared button; only the one on screen may redraw the text.
        if (!IsOnScreen() || currentNode?.dialogue == null) return;

        // Cycle: Original → Hokkien → POJ → Original
        translationMode = translationMode switch
        {
            TranslationMode.Original => TranslationMode.Hokkien,
            TranslationMode.Hokkien => TranslationMode.POJ,
            TranslationMode.POJ => TranslationMode.Original,
            _ => TranslationMode.Original
        };

        UpdateTranslationToggleLabel();
        ApplyTranslationMode();
    }

    private void UpdateTranslationToggleLabel()
    {
        if (translationToggleLabel == null) return;

        translationToggleLabel.SetText(translationMode switch
        {
            TranslationMode.Original => "EN",
            TranslationMode.Hokkien => "漢",
            TranslationMode.POJ => "POJ",
            _ => "EN"
        });
    }

    private void ApplyTranslationMode()
    {
        if (currentNode?.dialogue == null) return;

        string displayText = translationMode switch
        {
            TranslationMode.Hokkien => !string.IsNullOrEmpty(currentNode.dialogue.translation_HAN)
                ? currentNode.dialogue.translation_HAN
                : currentNode.dialogue.text,
            TranslationMode.POJ => !string.IsNullOrEmpty(currentNode.dialogue.translation_POJ)
                ? currentNode.dialogue.translation_POJ
                : currentNode.dialogue.text,
            _ => currentNode.dialogue.text
        };

        if (translationMode == TranslationMode.Original && wordHoverHandler != null)
            wordHoverHandler.SetupDialogue(currentNode.dialogue);
        else if (translationMode == TranslationMode.Original)
            dialogueText.SetText(displayText);
        else
            dialogueText.SetText(LimitDialogueText(displayText));
    }

    private string LimitDialogueText(string text)
    {
        if (maxDialogueChars <= 0 || string.IsNullOrEmpty(text))
            return text;

        // Count visible characters, so POJ tone marks and rare Han characters count as one each.
        int length = new StringInfo(text).LengthInTextElements;
        if (length <= maxDialogueChars)
            return text;

        Debug.LogWarning($"[NPC] Translation has {length} chars, over the {maxDialogueChars} limit: {text}");
        return overLimitMessage;
    }

    [ContextMenu("Measure Dialogue Capacity")]
    private void MeasureDialogueCapacity()
    {
        if (dialogueText == null)
        {
            Debug.LogWarning("[NPC] Assign dialogueText before measuring.");
            return;
        }

        Canvas.ForceUpdateCanvases();
        Rect rect = dialogueText.rectTransform.rect;
        Vector4 margin = dialogueText.margin;
        float width = rect.width - margin.x - margin.z;
        float height = rect.height - margin.y - margin.w;
        string originalText = dialogueText.text;

        var samples = new (string label, string unit)[]
        {
            ("Han", "漢"),
            ("POJ", "Lí hó! Lí beh chia̍h sím-mih? "),
            ("English", "Welcome! What toppings would you like? "),
        };

        foreach (var (label, unit) in samples)
        {
            int fit = CountCharsThatFit(unit, width, height);
            Debug.Log($"[NPC] Dialogue box {width:0}x{height:0}, font {dialogueText.fontSize}: fits {fit} {label} chars");
        }

        // GetPreferredValues overwrites the text buffer, so put the real text back.
        dialogueText.SetText(originalText);
    }

    private int CountCharsThatFit(string unit, float width, float height)
    {
        const int maxChars = 2000;
        int repeats = maxChars / new StringInfo(unit).LengthInTextElements + 1;
        var sample = new StringInfo(new System.Text.StringBuilder().Insert(0, unit, repeats).ToString());

        int low = 0;
        int high = maxChars;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            string candidate = sample.SubstringByTextElements(0, mid);
            if (dialogueText.GetPreferredValues(candidate, width, TMP_Math.FLOAT_MAX).y <= height)
                low = mid;
            else
                high = mid - 1;
        }

        return low;
    }

    private IEnumerator TypeLine(string line)
    {
        isTyping = true;
        dialogueText.text = "";

        foreach (char c in line)
        {
            dialogueText.text += c;
            yield return new WaitForSeconds(typingSpeed);
        }

        isTyping = false;
        ProcessAfterTyping();
    }

    private void ProcessAfterTyping()
    {
        if (continueButton != null)
            continueButton.gameObject.SetActive(false);

        if (currentNode.options != null && currentNode.options.Length > 0)
        {
            ShowOptions();
            return;
        }

        if (continueButton == null)
            return;

        continueButton.gameObject.SetActive(true);
        continueButton.onClick.RemoveAllListeners();
        if (currentNode.next_nodes?.Length == 1)
            continueButton.onClick.AddListener(() => AdvanceDialogue(currentNode.next_nodes[0]));
        else
            continueButton.onClick.AddListener(EndDialogue);
        HokkienChoiceNavigation.Show(continueButton);
    }

    private void SkipTyping()
    {
        if (typingRoutine != null) StopCoroutine(typingRoutine);

        WordHoverHandler handler = wordHoverHandler;
        if (handler == null && dialogueText != null)
        {
            handler = dialogueText.GetComponent<WordHoverHandler>();
            wordHoverHandler = handler;
        }

        if (handler != null)
            handler.SetupDialogue(currentNode.dialogue);
        else
            dialogueText.SetText(currentNode.dialogue.text);

        isTyping = false;
        ProcessAfterTyping();
    }

    private void ShowOptions()
    {
        var buttons = new List<Button>(currentNode.options.Length);
        foreach (var opt in currentNode.options)
        {
            var btnObj = Instantiate(optionButtonPrefab, optionsContainer);
            TMP_Text label = btnObj.GetComponentInChildren<TMP_Text>();
            label.SetText(BuildOptionText(opt));
            if (!string.IsNullOrWhiteSpace(opt.option_id))
                optionTextLabels[opt.option_id] = label;
            Button button = btnObj.GetComponent<Button>();
            button.onClick.AddListener(() => OnOptionPicked(opt));
            buttons.Add(button);
        }

        HokkienChoiceNavigation.Show(buttons.ToArray());
        if (translationImporter != null)
            StartCoroutine(GenerateMissingOptionContent(currentNode.options, conversationToken));
    }

    private IEnumerator GenerateMissingOptionContent(DialogueOption[] options, int token)
    {
        foreach (DialogueOption option in options)
        {
            if (!IsConversationValid(token))
                yield break;
            if (option == null || string.IsNullOrWhiteSpace(option.option_id)
                || (!string.IsNullOrWhiteSpace(option.translation_POJ) && !string.IsNullOrWhiteSpace(option.audio)))
                continue;

            AdminTranslationImporter.TranslationResult generated = null;
            yield return StartCoroutine(translationImporter.TranslateOptionThenTtsThenFetch(
                option.option_id,
                option.text,
                result => generated = result,
                error => Debug.LogWarning($"[NPC Option Generation] {option.option_id}: {error}")));

            if (!IsConversationValid(token) || generated == null)
                continue;

            option.translation_POJ = generated.pojTranslation;
            option.audio = generated.audioUrl;
            if (optionTextLabels.TryGetValue(option.option_id, out TMP_Text label) && label != null)
                label.SetText(BuildOptionText(option));

            yield return StartCoroutine(translationImporter.DownloadAudioClip(
                generated.audioUrl,
                clip => optionAudioClips[option.option_id] = clip,
                error => Debug.LogWarning($"[NPC Option Audio] {option.option_id}: {error}")));
        }
    }

    private static string BuildOptionText(DialogueOption option)
    {
        // Dialogue option buttons show only their text; the Hokkien still plays on click.
        // (Quiz choices keep their POJ; that is HokkienQuizManager, not this.)
        return option?.text ?? string.Empty;
    }

    private void ClearOptions()
    {
        foreach (Transform child in optionsContainer)
            Destroy(child.gameObject);

        if (continueButton != null)
            continueButton.gameObject.SetActive(false);
    }

    private void OnOptionPicked(DialogueOption option)
    {
        if (optionSelectionInProgress)
            return;

        optionSelectionInProgress = true;
        SetOptionButtonsInteractable(false);

        if (option != null && !string.IsNullOrWhiteSpace(option.option_id)
            && optionAudioClips.TryGetValue(option.option_id, out AudioClip optionClip)
            && optionClip != null && audioSource != null)
        {
            StartCoroutine(PlayOptionAudioThenProcess(option, optionClip));
            return;
        }

        ClearOptions();
        legacyPlayerTurn = false;
        ProcessEvents(option);
    }

    private IEnumerator PlayOptionAudioThenProcess(DialogueOption option, AudioClip clip)
    {
        StopAudio();
        audioSource.clip = clip;
        audioSource.Play();
        yield return new WaitForSeconds(clip.length);

        if (!conversationActive)
            yield break;

        ClearOptions();
        legacyPlayerTurn = false;
        ProcessEvents(option);
    }

    private void SetOptionButtonsInteractable(bool interactable)
    {
        foreach (Transform child in optionsContainer)
        {
            Button button = child.GetComponent<Button>();
            if (button != null)
                button.interactable = interactable;
        }
    }

    private void ProcessEvents(DialogueOption option)
    {
        if (option.events == null || option.events.Length == 0)
        {
            AdvanceDialogue(option.next_node);
            return;
        }

        bool hasLessonComplete = false;
        bool launchVoucherAdventure = false;
        foreach (var evt in option.events)
        {
            if (evt.event_type == "ADD_TO_INVENTORY")
            {
                var metadata = JsonUtility.FromJson<PurchaseEventMetadata>(evt.metadata);
                var userId = SessionManager.Instance?.GameData?.playerId ?? GameData.DefaultPlayerId();
                var item = HokkienItemRegistry.GetItem(metadata.item_id);

                if (item != null)
                    ShowItemNotification(item);

                APIManager.Instance.AddToInventory(userId, metadata.item_id, metadata.challenge_id,
                    resp => Debug.Log($"[NPC] Added {metadata.item_id} to inventory"),
                    err => Debug.LogWarning($"[NPC] Inventory error: {err}"));
            }
            else if (evt.event_type == "LESSON_COMPLETE")
            {
                hasLessonComplete = true;
            }
            else if (evt.event_type == "START_MINIGAME")
            {
                MinigameLaunchEventMetadata metadata =
                    JsonUtility.FromJson<MinigameLaunchEventMetadata>(evt.metadata);
                launchVoucherAdventure |= metadata?.minigame_id == VoucherAdventureNavigation.MinigameId;
            }
        }

        if (launchVoucherAdventure)
            StartCoroutine(LaunchVoucherAdventure());
        else if (hasLessonComplete)
            StartCoroutine(FinishLessonDialogue());
        else
            AdvanceDialogue(option.next_node);
    }

    private IEnumerator LaunchVoucherAdventure()
    {
        Transform player = playerMovement != null ? playerMovement.transform : null;
        EndDialogue();

        // Let the shared dialogue panel finish releasing input first.
        yield return new WaitForSecondsRealtime(0.35f);
        if (!VoucherAdventureNavigation.TryLaunch(player))
            Debug.LogWarning("[NPC] Voucher Adventure could not be opened from this scene.");
    }

    private IEnumerator FinishLessonDialogue()
    {
        yield return new WaitForSeconds(autoAdvanceDelay);

        if (!conversationActive)
            yield break;

        ClearOptions();
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(true);
            continueButton.onClick.RemoveAllListeners();
            continueButton.onClick.AddListener(EndDialogue);
            HokkienChoiceNavigation.Show(continueButton);
        }
    }

    private void ShowItemNotification(HokkienItem item)
    {
        if (itemNotificationPanel == null) return;

        if (notificationItemIcon != null) notificationItemIcon.sprite = item.icon;
        if (notificationItemName != null) notificationItemName.SetText(item.displayName);

        itemNotificationPanel.SetActive(true);
        if (panelCanvasGroup != null)
            panelCanvasGroup.alpha = 1f;

        CancelInvoke(nameof(HideItemNotification));
        Invoke(nameof(HideItemNotification), notificationDuration);
    }

    private void HideItemNotification()
    {
        if (itemNotificationPanel == null) return;

        itemNotificationPanel.SetActive(false);
        if (panelCanvasGroup != null)
            panelCanvasGroup.alpha = 1f;
    }

    private void AdvanceDialogue(string nextNode)
    {
        if (string.IsNullOrEmpty(nextNode)) { EndDialogue(); return; }
        legacyPlayerTurn = !legacyPlayerTurn;
        FetchNode(nextNode, conversationToken);
    }

    public void EndDialogue()
    {
        // Old scene buttons may still point to a different vendor.
        if (activeConversation != null && activeConversation != this)
        {
            activeConversation.EndDialogue();
            return;
        }

        if (!conversationActive)
            return;

        conversationActive = false;
        conversationToken++;

        if (activeConversation == this)
        {
            activeConversation = null;
        }

        if (typingRoutine != null) StopCoroutine(typingRoutine);
        isTyping = false;
        ClearOptions();
        StopAudio();
        SetPlayerMovementPaused(false);

        if (continueButton != null) continueButton.gameObject.SetActive(false);
        if (audioButton != null) audioButton.gameObject.SetActive(false);
        if (translationToggleButton != null) translationToggleButton.gameObject.SetActive(false);

        // Input should unlock even if the fade is interrupted.
        HokkienInteractionState.Exit(this);

        panelCanvasGroup.DOKill();
        panelCanvasGroup.DOFade(0, 0.3f)
            .SetUpdate(true)
            .OnComplete(FinishClosingDialogue);
    }

    private void FinishClosingDialogue()
    {
        dialoguePanel.SetActive(false);
        HokkienInteractionState.RefreshWorldInteractions();
    }

    private void OnDestroy()
    {
        if (dialogueCloseButton != null)
        {
            dialogueCloseButton.onClick.RemoveListener(EndActiveConversation);
        }

        if (activeConversation == this)
        {
            activeConversation = null;
        }

        HokkienInteractionState.Exit(this);
    }

    private bool IsConversationValid(int token)
    {
        return conversationActive && token == conversationToken;
    }

    private void SetPlayerMovementPaused(bool paused)
    {
        if (playerMovement != null)
            playerMovement.SetMovementPaused(paused);
    }
}
