using System;
using System.Collections.Generic;
using UnityEngine;

public class HokkienQuizManager : MonoBehaviour
{
    [SerializeField] private HokkienQuizScreen screenPrefab;
    private HokkienQuizScreen screen;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip correctSound;
    public AudioClip wrongSound;
    public AdminTranslationImporter translationImporter;

    [Header("Question")]
    public List<MultipleChoiceQuestion> questionsSet;
    [Tooltip("Show each question's choices in a random order every time a quiz starts.")]
    public bool shuffleChoices = true;

    private Action<bool> onQuizComplete;
    private readonly List<QuizAnswerResult> results = new List<QuizAnswerResult>();
    private int currentQuestionIndex;
    private bool answeredIncorrect;
    private bool waitingForCardDismiss;
    private int questionDisplayToken;
    private Action onExitRequested;

    public int CorrectAnswerCount
    {
        get
        {
            int correctCount = 0;
            foreach (QuizAnswerResult result in results)
            {
                if (result.wasCorrect)
                {
                    correctCount++;
                }
            }

            return correctCount;
        }
    }

    public int AnsweredQuestionCount => results.Count;

    [Serializable]
    private class QuizAnswerResult
    {
        public string question;
        public string selectedAnswer;
        public string correctAnswer;
        public bool wasCorrect;
        public string explanation;
    }

    private void Awake()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
            audioSource.volume = 1f;
        }

        if (translationImporter == null)
        {
            translationImporter = FindObjectOfType<AdminTranslationImporter>();
            if (translationImporter == null)
            {
                translationImporter = gameObject.AddComponent<AdminTranslationImporter>();
            }
        }
    }

    private void EnsureScreen()
    {
        if (screen != null)
            return;

        screen = Instantiate(screenPrefab);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(screen.gameObject, gameObject.scene);
        screen.AnswerSelected += SelectAnswer;
        screen.AudioRequested += PlayChoiceAudioOnly;
        screen.ExitRequested += RequestExit;
    }

    public void ShowLoading(Action exitHandler)
    {
        EnsureScreen();
        onExitRequested = exitHandler;
        screen.ShowLoading();
    }

    public void SetInputEnabled(bool enabled)
    {
        if (screen != null)
            screen.SetInputEnabled(enabled);
    }

    public void LaunchQuestion(List<MultipleChoiceQuestion> questions, Action<bool> onComplete)
    {
        questionsSet = shuffleChoices ? QuizChoiceShuffler.ShuffleAll(questions) : questions;
        currentQuestionIndex = 0;
        answeredIncorrect = false;
        waitingForCardDismiss = false;
        results.Clear();
        onQuizComplete = onComplete;
        EnsureScreen();
        ShowQuestion(currentQuestionIndex);
    }

    public void SetExitHandler(Action exitHandler)
    {
        onExitRequested = exitHandler;
    }

    public bool TryHandleEscape()
    {
        return screen != null && screen.TryCloseReview();
    }

    public void CancelQuiz()
    {
        questionDisplayToken++;
        StopAllCoroutines();

        if (audioSource != null)
        {
            audioSource.Stop();
        }

        onQuizComplete = null;
        onExitRequested = null;
        results.Clear();
        answeredIncorrect = false;
        currentQuestionIndex = 0;
        if (screen != null)
        {
            screen.gameObject.SetActive(false);
            screen.SetInputEnabled(true);
        }
    }

    private void ShowQuestion(int index)
    {
        if (questionsSet == null || index < 0 || index >= questionsSet.Count)
        {
            CompleteQuiz();
            return;
        }

        MultipleChoiceQuestion currentQuestion = questionsSet[index];
        int displayToken = ++questionDisplayToken;
        EnsureChoiceArrays(currentQuestion);
        screen.ShowQuestion(index + 1, questionsSet.Count, BuildQuestionText(currentQuestion), currentQuestion.choices.Length);
        for (int i = 0; i < currentQuestion.choices.Length; i++)
            UpdateChoice(i, currentQuestion);
        LoadChoiceAudio(currentQuestion, displayToken);
    }

    private void LoadChoiceAudio(MultipleChoiceQuestion currentQuestion, int displayToken)
    {
        for (int i = 0; i < currentQuestion.choices.Length; i++)
        {
            int choiceIndex = i;
            string audioUrl = currentQuestion.choiceHokkienAudioUrls[choiceIndex];
            if (currentQuestion.choiceHokkienAudioClips[choiceIndex] != null || string.IsNullOrWhiteSpace(audioUrl))
                continue;

            StartCoroutine(translationImporter.DownloadAudioClip(audioUrl, clip =>
            {
                currentQuestion.choiceHokkienAudioClips[choiceIndex] = clip;
                if (displayToken == questionDisplayToken)
                    UpdateChoice(choiceIndex, currentQuestion);
            }, error => Debug.LogWarning($"[QuizAudio] Choice {choiceIndex + 1}: {error}")));
        }
    }

    private static void EnsureChoiceArrays(MultipleChoiceQuestion question)
    {
        int count = question.choices != null ? question.choices.Length : 0;
        if (question.choiceDialogueNodeIds == null || question.choiceDialogueNodeIds.Length != count)
            Array.Resize(ref question.choiceDialogueNodeIds, count);
        if (question.choiceHokkienRomanizedTexts == null || question.choiceHokkienRomanizedTexts.Length != count)
            Array.Resize(ref question.choiceHokkienRomanizedTexts, count);
        if (question.choiceHokkienAudioUrls == null || question.choiceHokkienAudioUrls.Length != count)
            Array.Resize(ref question.choiceHokkienAudioUrls, count);
        if (question.choiceHokkienAudioClips == null || question.choiceHokkienAudioClips.Length != count)
            Array.Resize(ref question.choiceHokkienAudioClips, count);
    }

    // Choices show only their POJ; the Chinese characters are not shown.
    // A choice with no POJ (e.g. an English choice) shows its original text.
    private static string ChoiceLabel(MultipleChoiceQuestion question, int choiceIndex)
    {
        if (question.choices == null || choiceIndex < 0 || choiceIndex >= question.choices.Length)
            return string.Empty;

        string poj = question.choiceHokkienRomanizedTexts != null && choiceIndex < question.choiceHokkienRomanizedTexts.Length
            ? question.choiceHokkienRomanizedTexts[choiceIndex]
            : null;
        return string.IsNullOrWhiteSpace(poj) ? question.choices[choiceIndex] : poj;
    }

    private void RequestExit()
    {
        onExitRequested?.Invoke();
    }

    private void UpdateChoice(int index, MultipleChoiceQuestion question)
    {
        bool ready = question.choiceHokkienAudioClips[index] != null;
        bool hasAudio = ready || !string.IsNullOrWhiteSpace(question.choiceHokkienAudioUrls[index]);
        screen.SetChoice(index, ChoiceLabel(question, index), hasAudio, ready);
    }

    private void PlayChoiceAudioOnly(int choiceIndex)
    {
        if (questionsSet == null || currentQuestionIndex < 0 || currentQuestionIndex >= questionsSet.Count
            || audioSource == null)
        {
            Debug.LogWarning("[QuizAudio] Cannot play: quiz question or AudioSource is unavailable.");
            return;
        }

        MultipleChoiceQuestion question = questionsSet[currentQuestionIndex];
        if (question.choiceHokkienAudioClips == null || choiceIndex < 0
            || choiceIndex >= question.choiceHokkienAudioClips.Length
            || question.choiceHokkienAudioClips[choiceIndex] == null)
        {
            Debug.LogWarning($"[QuizAudio] Choice {choiceIndex + 1} audio has not loaded.");
            return;
        }

        audioSource.PlayOneShot(question.choiceHokkienAudioClips[choiceIndex]);
        Debug.Log($"[QuizAudio] Playing choice {choiceIndex + 1}: {question.choiceHokkienAudioClips[choiceIndex].name}");
    }

    private string BuildQuestionText(MultipleChoiceQuestion currentQuestion)
    {
        if (currentQuestion == null)
        {
            return string.Empty;
        }

        if (string.IsNullOrWhiteSpace(currentQuestion.hokkienRomanizedText))
        {
            return currentQuestion.question;
        }

        return $"{currentQuestion.question}\n\n[Hokkien]\n{currentQuestion.hokkienRomanizedText}";
    }

    private void SelectAnswer(int selectedIndex)
    {
        if (waitingForCardDismiss)
        {
            return;
        }

        MultipleChoiceQuestion currentQuestion = questionsSet[currentQuestionIndex];
        bool isCorrect = selectedIndex == currentQuestion.correctAnswerIndex;
        string selectedAnswer = ChoiceLabel(currentQuestion, selectedIndex);
        string correctAnswer = ChoiceLabel(currentQuestion, currentQuestion.correctAnswerIndex);

        // UNPACK the string to get the specific explanation for the clicked option
        string specificExplanation = "";
        if (!string.IsNullOrEmpty(currentQuestion.explanation))
        {
            string[] splitExplanations = currentQuestion.explanation.Split(new string[] { "|||" }, StringSplitOptions.None);
            if (selectedIndex >= 0 && selectedIndex < splitExplanations.Length)
            {
                specificExplanation = splitExplanations[selectedIndex];
            }
            else
            {
                specificExplanation = currentQuestion.explanation; // Fallback
            }
        }

        results.Add(new QuizAnswerResult
        {
            question = currentQuestion.question,
            selectedAnswer = selectedAnswer,
            correctAnswer = correctAnswer,
            wasCorrect = isCorrect,
            explanation = specificExplanation
        });

        if (!isCorrect)
        {
            answeredIncorrect = true;
        }

        if (audioSource != null)
        {
            if (isCorrect && correctSound != null)
            {
                audioSource.PlayOneShot(correctSound);
            }
            else if (!isCorrect && wrongSound != null)
            {
                audioSource.PlayOneShot(wrongSound);
            }
        }

        waitingForCardDismiss = true;
        questionDisplayToken++;
        screen.ShowReview(isCorrect ? "Correct" : "Incorrect",
            BuildExplanationBody(selectedAnswer, correctAnswer, isCorrect, specificExplanation),
            "Continue", OnExplanationCardClosed);
    }

    private string BuildExplanationBody(string selectedAnswer, string correctAnswer, bool isCorrect, string specificExplanation)
    {
        string resultLine = isCorrect
            ? "You got it right."
            : $"Your answer: {selectedAnswer}\nCorrect answer: {correctAnswer}";

        string explanationLine = string.IsNullOrWhiteSpace(specificExplanation)
            ? string.Empty
            : $"\n\nExplanation:\n{specificExplanation}";

        return resultLine + explanationLine;
    }

    private void OnExplanationCardClosed()
    {
        if (!waitingForCardDismiss)
        {
            return;
        }

        waitingForCardDismiss = false;

        currentQuestionIndex++;
        if (currentQuestionIndex < questionsSet.Count)
        {
            ShowQuestion(currentQuestionIndex);
        }
        else
        {
            CompleteQuiz();
        }
    }

    public void ShowRecap(Action onClosed)
    {
        screen.ShowReview("Quiz review", BuildRecapText(), "Back to results", () =>
        {
            screen.gameObject.SetActive(false);
            onClosed?.Invoke();
        });
    }

    private string BuildRecapText()
    {
        System.Text.StringBuilder recapBuilder = new System.Text.StringBuilder();
        recapBuilder.AppendLine($"Quiz complete: {CorrectAnswerCount}/{results.Count} correct");
        recapBuilder.AppendLine();

        for (int i = 0; i < results.Count; i++)
        {
            QuizAnswerResult result = results[i];
            recapBuilder.AppendLine($"{i + 1}. {result.question}");
            recapBuilder.AppendLine(result.wasCorrect ? "   Correct" : $"   Wrong - Correct: {result.correctAnswer}");

            if (!string.IsNullOrWhiteSpace(result.explanation))
            {
                recapBuilder.AppendLine($"   {result.explanation}");
            }

            recapBuilder.AppendLine();
        }

        if (results.Count == 0)
        {
            recapBuilder.AppendLine("No questions were answered.");
        }

        return recapBuilder.ToString();
    }

    private void CompleteQuiz()
    {
        bool quizSuccess = !answeredIncorrect;
        Action<bool> completionCallback = onQuizComplete;
        onQuizComplete = null;
        SetExitHandler(null);
        screen.gameObject.SetActive(false);
        completionCallback?.Invoke(quizSuccess);
    }

    private void OnDestroy()
    {
        if (screen != null)
            Destroy(screen.gameObject);
    }
}
