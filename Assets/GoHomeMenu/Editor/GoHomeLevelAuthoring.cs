#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
[InitializeOnLoad]
public static class GoHomeLevelAuthoring
{
    static GoHomeLevelAuthoring() { EditorApplication.playModeStateChanged += ModeChanged; }
    static void ModeChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;
        var screens = FindScreens();
        if (screens != null && screens.GameplayTemplate != null)
        { var grid = screens.GameplayTemplate.GetComponentInChildren<GridManager>(true); if (grid != null) CollectLayoutObjects(grid); }
        SessionState.SetBool(LevelSession.EditorLayoutPreviewKey, screens != null && screens.GameplayTemplate != null && screens.GameplayTemplate.activeSelf && screens.InGameUICanvas.activeSelf && !screens.MainMenuCanvas.activeSelf);
    }
    public static GoHomeUIScreenManager FindScreens()
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            var screens = root.GetComponentInChildren<GoHomeUIScreenManager>(true);
            if (screens != null) return screens;
        }
        return null;
    }
    static bool OpenMainScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
        if (SceneManager.GetActiveScene().path == LevelSession.EditorLevelScenePath) return true;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
        EditorSceneManager.OpenScene(LevelSession.EditorLevelScenePath); return true;
    }
    public static void ParentToLayout(GridManager grid, Transform item)
    {
        var screens = FindScreens();
        if (screens == null || screens.GameplayTemplate == null || !grid.transform.IsChildOf(screens.GameplayTemplate.transform)) return;
        if (!item.IsChildOf(screens.GameplayTemplate.transform)) Undo.SetTransformParent(item, screens.GameplayTemplate.transform, "Keep authored objects in LevelLayout");
    }
    public static void CollectLayoutObjects(GridManager grid)
    {
        foreach (var root in grid.gameObject.scene.GetRootGameObjects())
        {
            foreach (var path in root.GetComponentsInChildren<PathBlock>(true)) ParentToLayout(grid, path.transform);
            foreach (var marker in root.GetComponentsInChildren<ObstaclePlacement>(true)) ParentToLayout(grid, marker.transform);
        }
    }
    public static bool OpenTemplateIfNeeded()
    {
        if (!OpenMainScene()) return false;
        var screens = FindScreens();
        if (screens != null)
        {
            Undo.RecordObject(screens, "Edit Level Layout"); screens.PreviewLevel(); EditorUtility.SetDirty(screens);
            EditorSceneManager.MarkSceneDirty(screens.gameObject.scene);
            var grid = screens.GameplayTemplate != null ? screens.GameplayTemplate.GetComponentInChildren<GridManager>(true) : null;
            if (grid != null) Selection.activeGameObject = grid.gameObject;
        }
        return true;
    }
}

#endif
