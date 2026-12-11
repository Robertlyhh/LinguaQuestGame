using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialPageController : MonoBehaviour
{
    public GameObject[] pages;
    public Button leftArrowButton;
    public Button rightArrowButton;
    public TextMeshProUGUI pageIndicatorText;

    [Header("Close Button Gating")]
    public bool onlyShowCloseButtonOnLastPage;
    public GameObject closeButton;

    [Tooltip("If set, the close button stays hidden until this tutorial sequence finishes (e.g. the Hokkien0 entry walkthrough).")]
    public TutorialStepSequence requiredTutorialSequence;

    private int currentPage;
    private bool tutorialSequenceCleared;

    private void OnEnable()
    {
        tutorialSequenceCleared = requiredTutorialSequence == null || requiredTutorialSequence.SequenceComplete;

        if (requiredTutorialSequence != null)
        {
            requiredTutorialSequence.onSequenceComplete.AddListener(HandleTutorialSequenceComplete);
        }

        ShowPage(0);
    }

    private void OnDisable()
    {
        if (requiredTutorialSequence != null)
        {
            requiredTutorialSequence.onSequenceComplete.RemoveListener(HandleTutorialSequenceComplete);
        }
    }

    private void HandleTutorialSequenceComplete()
    {
        tutorialSequenceCleared = true;
        RefreshCloseButtonVisibility();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
        {
            PreviousPage();
        }
        else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
        {
            NextPage();
        }
    }

    public void NextPage()
    {
        ShowPage(currentPage + 1);
    }

    public void PreviousPage()
    {
        ShowPage(currentPage - 1);
    }

    private void ShowPage(int index)
    {
        if (pages == null || pages.Length == 0)
        {
            return;
        }

        currentPage = Mathf.Clamp(index, 0, pages.Length - 1);

        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == currentPage);
        }

        if (leftArrowButton != null)
        {
            leftArrowButton.gameObject.SetActive(currentPage > 0);
        }

        if (rightArrowButton != null)
        {
            rightArrowButton.gameObject.SetActive(currentPage < pages.Length - 1);
        }

        if (pageIndicatorText != null)
        {
            pageIndicatorText.text = $"{currentPage + 1}/{pages.Length}";
        }

        RefreshCloseButtonVisibility();
    }

    private void RefreshCloseButtonVisibility()
    {
        if (closeButton == null)
        {
            return;
        }

        bool pageAllows = !onlyShowCloseButtonOnLastPage
            || (pages != null && pages.Length > 0 && currentPage == pages.Length - 1);

        closeButton.SetActive(pageAllows && tutorialSequenceCleared);
    }
}
