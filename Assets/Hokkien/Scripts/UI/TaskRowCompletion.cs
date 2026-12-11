using UnityEngine;
using UnityEngine.UI;

namespace Hokkien.UI
{
    // Ticks a lesson task and greys its background once the player has finished that vendor's conversation.
    public class TaskRowCompletion : MonoBehaviour
    {
        // One list for every player and vendor, so a single delete resets all of them.
        public const string PrefsKey = "CompletedVendorTasks";

        [SerializeField] private string vendorId;
        [SerializeField] private Image checkIcon;
        [SerializeField] private Image background;
        [SerializeField] private Color completedColor = new Color(0.75f, 0.75f, 0.75f, 1f);

        private Color pendingColor;

        private void Awake()
        {
            if (background != null)
            {
                pendingColor = background.color;
            }
        }

        // The rows are inside the task list, so this runs each time the list opens.
        private void OnEnable()
        {
            bool done = IsDone(vendorId);
            if (checkIcon != null)
            {
                checkIcon.enabled = done;
            }

            if (background != null)
            {
                background.color = done ? completedColor : pendingColor;
            }
        }

        public static void MarkDone(string vendorId)
        {
            if (string.IsNullOrEmpty(vendorId) || IsDone(vendorId))
            {
                return;
            }

            PlayerPrefs.SetString(PrefsKey, PlayerPrefs.GetString(PrefsKey, "|") + Entry(vendorId) + "|");
            PlayerPrefs.Save();
        }

        private static bool IsDone(string vendorId)
        {
            return !string.IsNullOrEmpty(vendorId)
                && PlayerPrefs.GetString(PrefsKey, "").Contains("|" + Entry(vendorId) + "|");
        }

        private static string Entry(string vendorId)
        {
            string playerId = SessionManager.Instance?.GameData?.playerId ?? GameData.DefaultPlayerId();
            return playerId + "/" + vendorId;
        }
    }
}
