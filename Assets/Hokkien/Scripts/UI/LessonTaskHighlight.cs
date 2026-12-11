using UnityEngine;

namespace Hokkien.UI
{
    // Pulses the Lesson Task button until the player has opened and closed the task list once in this lesson.
    public class LessonTaskHighlight : MonoBehaviour
    {
        public const string PrefsKeyPrefix = "LessonTaskSeen_";

        [SerializeField] private GameObject highlight;

        private string prefsKey;
        private bool opened;
        private bool seen;

        private void Awake()
        {
            prefsKey = PrefsKeyPrefix + gameObject.scene.name;
            seen = PlayerPrefs.GetInt(prefsKey, 0) == 1;
            // The HUD is hidden while the task list is open, so listen for the event instead of polling.
            HokkienInteractionState.ModeChanged += OnModeChanged;
        }

        private void OnDestroy()
        {
            HokkienInteractionState.ModeChanged -= OnModeChanged;
        }

        private void OnModeChanged()
        {
            if (seen)
            {
                return;
            }

            if (HokkienInteractionState.CurrentMode == HokkienInteractionMode.LessonTask)
            {
                opened = true;
            }
            else if (opened)
            {
                seen = true;
                PlayerPrefs.SetInt(prefsKey, 1);
                PlayerPrefs.Save();
            }
        }

        private void Update()
        {
            if (highlight == null)
            {
                return;
            }

            // The guided tutorial has its own highlights; stay out of its way until it finishes.
            TutorialStepSequence tutorial = TutorialStepSequence.Instance;
            bool tutorialRunning = tutorial != null && !tutorial.SequenceComplete;
            bool show = !seen && !tutorialRunning;
            if (highlight.activeSelf != show)
            {
                highlight.SetActive(show);
            }
        }
    }
}
