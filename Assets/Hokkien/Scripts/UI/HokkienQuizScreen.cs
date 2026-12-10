using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class HokkienQuizScreen : MonoBehaviour
{
    [SerializeField] private CanvasGroup inputGroup;
    [SerializeField] private TMP_Text progress;
    [SerializeField] private Button exitButton;
    [SerializeField] private GameObject questionPage;
    [SerializeField] private TMP_Text question;
    [SerializeField] private ScrollRect questionScroll;
    [SerializeField] private ScrollRect answersScroll;
    [SerializeField] private GameObject keyboardHint;
    [SerializeField] private HokkienQuizChoiceRow rowTemplate;
    [SerializeField] private GameObject reviewPage;
    [SerializeField] private TMP_Text reviewTitle;
    [SerializeField] private TMP_Text reviewBody;
    [SerializeField] private ScrollRect reviewScroll;
    [SerializeField] private Button continueButton;
    [SerializeField] private TMP_Text continueLabel;
    [Tooltip("Share of the answer list's width that every answer box takes.")]
    [SerializeField, Range(0.5f, 1f)] private float answerWidthFraction = 0.85f;

    private readonly List<HokkienQuizChoiceRow> rows = new();
    private Button[] visibleAnswers = Array.Empty<Button>();
    private Action closeReview;
    private GameObject lastSelection;
    private GameObject suspendedSelection;
    private RectOffset rowBasePadding;
    private float laidOutWidth = -1f;

    public event Action<int> AnswerSelected;
    public event Action<int> AudioRequested;
    public event Action ExitRequested;

    private void Awake()
    {
        exitButton.onClick.AddListener(() => ExitRequested?.Invoke());
        continueButton.onClick.AddListener(() => TryCloseReview());
        RectOffset template = rowTemplate.GetComponent<HorizontalLayoutGroup>().padding;
        rowBasePadding = new RectOffset(template.left, template.right, template.top, template.bottom);
    }

    public void ShowLoading()
    {
        ShowQuestion(0, 0, "Loading quiz…", 0);
    }

    public void ShowQuestion(int number, int total, string prompt, int count)
    {
        gameObject.SetActive(true);
        closeReview = null;
        reviewPage.SetActive(false);
        questionPage.SetActive(true);
        progress.text = total > 0 ? $"{number} / {total}" : string.Empty;
        question.text = prompt;
        keyboardHint.SetActive(count > 0);
        answersScroll.gameObject.SetActive(count > 0);
        exitButton.gameObject.SetActive(true);

        while (rows.Count < count)
        {
            int index = rows.Count;
            var row = Instantiate(rowTemplate, answersScroll.content);
            row.answer.onClick.AddListener(() => AnswerSelected?.Invoke(index));
            row.audioButton.onClick.AddListener(() => AudioRequested?.Invoke(index));
            rows.Add(row);
        }

        visibleAnswers = new Button[count];
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].gameObject.SetActive(i < count);
            if (i < count)
                visibleAnswers[i] = rows[i].answer;
        }
        LayoutAnswerRows();
        ResetScroll(questionScroll);
        if (count > 0)
            ResetScroll(answersScroll);
        FocusCurrentPage();
    }

    public void SetChoice(int index, string text, bool hasAudio, bool audioReady)
    {
        var row = rows[index];
        row.label.text = text;
        row.audioButton.gameObject.SetActive(hasAudio);
        row.audioButton.interactable = audioReady;
        LayoutAnswerRows();
    }

    // Each row is [audio button][answer], centred as a pair, and every answer box
    // is the same share of the list's width instead of filling its row. While a
    // choice of the question has audio, a row without it is padded on the left by
    // the audio button's width, so the answer boxes line up; when no choice has
    // audio the padding is dropped and the boxes sit in the middle.
    private void LayoutAnswerRows()
    {
        RectTransform list = answersScroll.content;
        laidOutWidth = list.rect.width;
        float width = laidOutWidth;
        if (list.TryGetComponent<LayoutGroup>(out var listLayout))
            width -= listLayout.padding.horizontal;

        bool anyAudio = false;
        foreach (var row in rows)
        {
            if (row.gameObject.activeSelf && row.audioButton.gameObject.activeSelf)
            {
                anyAudio = true;
                break;
            }
        }

        foreach (var row in rows)
        {
            if (!row.gameObject.activeSelf)
                continue;

            var rowLayout = row.GetComponent<HorizontalLayoutGroup>();
            float audioSlot = AudioButtonWidth(row) + rowLayout.spacing;

            int left = rowBasePadding.left;
            if (anyAudio && !row.audioButton.gameObject.activeSelf)
                left += Mathf.RoundToInt(audioSlot);
            if (rowLayout.padding.left != left)
                rowLayout.padding = new RectOffset(left, rowBasePadding.right, rowBasePadding.top, rowBasePadding.bottom);

            // Before the list has a size the answers keep the prefab's width.
            if (width <= 0f || !row.answer.TryGetComponent<LayoutElement>(out var answerSize))
                continue;
            answerSize.flexibleWidth = 0f;
            answerSize.preferredWidth = Mathf.Min(width * answerWidthFraction,
                width - rowBasePadding.horizontal - audioSlot);
        }
    }

    // Read from the LayoutElement, which keeps its size while the button is hidden.
    private static float AudioButtonWidth(HokkienQuizChoiceRow row)
    {
        if (row.audioButton.TryGetComponent<LayoutElement>(out var size) && size.preferredWidth > 0f)
            return size.preferredWidth;
        return ((RectTransform)row.audioButton.transform).rect.width;
    }

    public void ShowReview(string title, string body, string actionLabel, Action onClose)
    {
        gameObject.SetActive(true);
        questionPage.SetActive(false);
        exitButton.gameObject.SetActive(false);
        reviewPage.SetActive(true);
        closeReview = onClose;
        reviewTitle.text = title;
        reviewBody.text = body;
        continueLabel.text = actionLabel;
        ResetScroll(reviewScroll);
        FocusCurrentPage();
    }

    public bool TryCloseReview()
    {
        if (!isActiveAndEnabled || !inputGroup.interactable || closeReview == null)
            return false;
        Action callback = closeReview;
        closeReview = null;
        callback();
        return true;
    }

    public void SetInputEnabled(bool enabled)
    {
        if (!enabled)
            suspendedSelection = EventSystem.current?.currentSelectedGameObject;
        inputGroup.interactable = enabled;
        inputGroup.blocksRaycasts = enabled;
        if (enabled && isActiveAndEnabled)
        {
            FocusCurrentPage();
            if (suspendedSelection != null && suspendedSelection.activeInHierarchy &&
                suspendedSelection.transform.IsChildOf(transform) &&
                suspendedSelection.TryGetComponent<Button>(out var button) && button.IsInteractable())
                button.Select();
        }
        if (enabled)
            suspendedSelection = null;
    }

    private void FocusCurrentPage()
    {
        if (!inputGroup.interactable)
            return;
        if (reviewPage.activeSelf)
            HokkienChoiceNavigation.Show(continueButton);
        else if (visibleAnswers.Length > 0)
            HokkienChoiceNavigation.Show(visibleAnswers);
        else
            exitButton.Select();
    }

    private static void ResetScroll(ScrollRect scroll)
    {
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1f;
    }

    private void LateUpdate()
    {
        // The answer boxes are sized from the list's width, so size them again when
        // it changes (window resized, scrollbar shown).
        if (answersScroll.isActiveAndEnabled && !Mathf.Approximately(answersScroll.content.rect.width, laidOutWidth))
            LayoutAnswerRows();

        // Keep the focused answer visible when navigating a long list by keyboard.
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected == lastSelection)
            return;
        lastSelection = selected;
        if (selected == null || !answersScroll.isActiveAndEnabled ||
            !selected.transform.IsChildOf(answersScroll.content))
            return;
        RectTransform viewport = answersScroll.viewport;
        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, selected.transform);
        float offset = bounds.max.y > viewport.rect.yMax ? bounds.max.y - viewport.rect.yMax
            : Mathf.Min(0f, bounds.min.y - viewport.rect.yMin);
        float overflow = answersScroll.content.rect.height - viewport.rect.height;
        if (overflow > 0 && offset != 0)
        {
            answersScroll.StopMovement();
            answersScroll.verticalNormalizedPosition = Mathf.Clamp01(answersScroll.verticalNormalizedPosition + offset / overflow);
        }
    }
}
