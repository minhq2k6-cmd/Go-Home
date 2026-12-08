using UnityEditor;
using UnityEngine;

public static class GoHomeDogMenu
{
    [MenuItem("GO HOME/Them chuyen dong va chop mat cho cho dang chon")]
    private static void AddToSelectedDog()
    {
        GameObject selected = Selection.activeGameObject;
        if (selected == null) return;
        SpriteRenderer source = selected.GetComponent<SpriteRenderer>();
        if (source == null) source = selected.GetComponentInChildren<SpriteRenderer>(true);
        if (source == null)
        {
            EditorUtility.DisplayDialog("GO HOME", "Chon GameObject cho co SpriteRenderer, hoac mo prefab cho va chon object hinh cho.", "OK");
            return;
        }
        GoHomeDogIdle component = selected.GetComponent<GoHomeDogIdle>();
        if (component == null) component = Undo.AddComponent<GoHomeDogIdle>(selected);
        Undo.RecordObject(component, "Configure dog blink");
        component.sourceRenderer = source;
        component.enabled = true;
        EditorUtility.SetDirty(component);
        PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        Selection.activeObject = component;
    }

    [MenuItem("GO HOME/Them chuyen dong va chop mat cho cho dang chon", true)]
    private static bool CanAdd() { return Selection.activeGameObject != null && !EditorApplication.isPlaying; }
}
