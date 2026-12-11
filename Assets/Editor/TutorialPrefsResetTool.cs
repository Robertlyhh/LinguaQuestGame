using UnityEditor;
using UnityEngine;

public static class TutorialPrefsResetTool
{
    private static readonly string[] TutorialGateKeys =
    {
        Hokkien.UI.TaskRowCompletion.PrefsKey,
        "TutorialGate_TutorialScene",
        "TutorialGate_Hokkien0",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien0",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien1",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien2",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien3",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien4",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien5",
        Hokkien.UI.LessonTaskHighlight.PrefsKeyPrefix + "Hokkien_Tutorial_Scene",
    };

    [MenuItem("Tools/Tutorial/Reset Tutorial Scene Progress")]
    private static void ResetTutorialSceneProgress()
    {
        foreach (string key in TutorialGateKeys)
        {
            PlayerPrefs.DeleteKey(key);
        }

        PlayerPrefs.Save();
        Debug.Log("[TutorialPrefsResetTool] Cleared tutorial gate keys: " + string.Join(", ", TutorialGateKeys));
    }
}
