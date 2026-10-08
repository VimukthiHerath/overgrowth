using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MarkerIcons
{
    // Built-in label icons: sv_label_3 = green, 4 = yellow, 1 = blue, 6 = red.
    static readonly (string group, string icon)[] Groups =
    {
        ("Markers/Spawns", "sv_label_4"),
        ("Markers/PatrolPoints", "sv_label_6"),
        ("Markers/HideSpots", "sv_label_3"),
        ("Markers/CoverPoints", "sv_label_1"),
    };

    [MenuItem("Tools/Apply Marker Icons")]
    public static void Apply()
    {
        int count = 0;
        foreach (var (path, iconName) in Groups)
        {
            var group = GameObject.Find(path);
            if (group == null)
            {
                Debug.LogWarning($"MarkerIcons: '{path}' not found.");
                continue;
            }

            var icon = EditorGUIUtility.IconContent(iconName).image as Texture2D;
            if (icon == null)
            {
                Debug.LogWarning($"MarkerIcons: icon '{iconName}' not found.");
                continue;
            }

            foreach (Transform child in group.transform)
            {
                EditorGUIUtility.SetIconForObject(child.gameObject, icon);
                EditorUtility.SetDirty(child.gameObject);
                count++;
            }
        }

        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log($"MarkerIcons: applied icons to {count} objects.");
    }
}
