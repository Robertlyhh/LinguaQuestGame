using UnityEditor;
using UnityEngine;

public static class TutorialPrefsResetTool
{
    private static readonly string[] TutorialGateKeys =
    {
        "TutorialGate_TutorialScene",
        "TutorialGate_Hokkien0",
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
