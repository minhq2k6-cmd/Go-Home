using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelAuthoringWindow : EditorWindow
{
    private const string Folder = "Assets/Resources/Levels";
    private const string LibraryPath = Folder + "/LevelLibrary.asset";
    private int levelNumber = 1;
    private string status = "";
    private Vector2 windowScroll;


    [MenuItem("Puzzle/Level Manager")]
    public static void Open()
    {
        if (!EditorApplication.isPlaying && !GoHomeLevelAuthoring.OpenTemplateIfNeeded()) return;
        GetWindow<LevelAuthoringWindow>("Level Manager");
    }

    [MenuItem("Puzzle/Reset Progress to Level 1")]
    public static void ResetProgressToLevelOne()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play before resetting progress.");
            return;
        }
        PlayerPrefs.DeleteKey(LevelProgressStore.DefaultKey);
        PlayerPrefs.DeleteKey(GoHomeMenuProgress.LastPlayedKey);
        PlayerPrefs.Save();
        SessionState.EraseInt(LevelSession.EditorRequestedLevelKey);
        Debug.Log("Progress reset to Level 1. Audio settings preserved.");
    }

    [MenuItem("Puzzle/Show Layout Grid")]
    public static void ShowLayoutGrid()
    {
        if (!EditorApplication.isPlaying && !GoHomeLevelAuthoring.OpenTemplateIfNeeded()) return;
        GridManager grid = null;
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            grid = root.GetComponentInChildren<GridManager>(true);
            if (grid != null) break;
        }
        if (grid == null)
        {
            Debug.LogWarning("Open the gameplay scene containing GridManager first.");
            return;
        }
        if (grid.width < 1 || grid.height < 1 || grid.frameSize <= 0f) return;
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) view = GetWindow<SceneView>();
        view.in2DMode = true;
        view.drawGizmos = true;
        float size = grid.frameSize / Mathf.Max(grid.width, grid.height);
        view.Frame(new Bounds(Vector3.zero, new Vector3(grid.width * size, grid.height * size, 1f)), false);
        view.Focus();
        view.Repaint();
    }

    void OnGUI()
    {
        windowScroll = EditorGUILayout.BeginScrollView(windowScroll);
        EditorGUILayout.LabelField("Save your authored puzzle levels", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Save each layout as Level 1, 2, 3 and onward. The level library expands automatically when saving a new level. UI, boosters and hand-slot positions stay in the gameplay scene. Use Puzzle > Show Layout Grid to position Start/End in Scene view while stopped. Normal editor Play tests your current layout; Play Saved Level tests the saved data.", MessageType.Info);
        levelNumber = Mathf.Max(1, EditorGUILayout.IntField("Level number", levelNumber));
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
        {
            if (GUILayout.Button("Save Current Layout as Level"))
            {
                try { LevelData data = CaptureAndSave(levelNumber); Selection.activeObject = data; status = "Saved Level " + levelNumber; }
                catch (Exception e) { status = e.Message; Debug.LogError(status); }
            }
            if (GUILayout.Button("Play Saved Level"))
            {
                LevelLibrary library = AssetDatabase.LoadAssetAtPath<LevelLibrary>(LibraryPath);
                LevelData data = library != null ? library.GetLevel(levelNumber) : null;
                if (data == null) status = "Save a valid layout for this level first.";
                else if (SceneManager.GetActiveScene().path != LevelSession.EditorLevelScenePath) status = "Open the gameplay scene first: " + data.scenePath;
                else { SessionState.SetInt(LevelSession.EditorRequestedLevelKey, levelNumber); EditorApplication.isPlaying = true; }
            }
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Saved game progress", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Reset clears completed levels and the remembered level. The next normal Play opens the menu at Level 1. Audio settings are kept.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Reset Progress to Level 1"))
            {
                ResetProgressToLevelOne();
                levelNumber = 1;
                status = "Progress reset. Press normal Play to start from Level 1.";
            }
        }
        LevelLibrary bank = AssetDatabase.LoadAssetAtPath<LevelLibrary>(LibraryPath);
        if (bank != null)
        {
            for (int n = 1; n <= bank.Capacity; n++)
                EditorGUILayout.LabelField("Level " + n, bank.GetLevel(n) != null ? "Saved" : "Not saved");
            if (GUILayout.Button("Select Level Library")) Selection.activeObject = bank;
        }
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    public static LevelData CaptureAndSave(int number)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before saving level data.");
        if (number < 1) throw new ArgumentOutOfRangeException(nameof(number));
        if (!GoHomeLevelAuthoring.OpenTemplateIfNeeded()) throw new InvalidOperationException("Open the level template before saving.");
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Save the gameplay scene first.");
        GridManager grid = null; GameTimer timer = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (grid == null) grid = root.GetComponentInChildren<GridManager>(true);
            if (timer == null) timer = root.GetComponentInChildren<GameTimer>(true);
        }
        if (grid == null || timer == null) throw new InvalidOperationException("Scene needs GridManager and GameTimer.");
        GoHomeLevelAuthoring.CollectLayoutObjects(grid);
        if (grid.useEndpointCoordinates) GridManagerEditor.ApplyEndpointCoordinates(grid);
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        data.name = "Level" + number.ToString("00");
        try
        {
            data.levelNumber = number; data.scenePath = scene.path;
            data.width = grid.width; data.height = grid.height; data.frameSize = grid.frameSize;
            data.durationSeconds = timer.durationSeconds; data.cellPrefab = grid.cellPrefab;
            data.pathPrefabs = grid.pathPrefabs != null ? (GameObject[])grid.pathPrefabs.Clone() : new GameObject[0];
            data.useFixedHands = grid.useFixedHands; data.totalBlocks = grid.totalBlocks;
            data.hands = grid.useFixedHands ? LevelData.CloneHands(grid.levelHands) : new HandBatchDefinition[0];
            var obstacles = new HashSet<Vector2Int>(grid.obstaclePositions ?? new Vector2Int[0]);
            var blocks = new List<LevelStartingBlock>();
            float cellSize = grid.frameSize / Mathf.Max(grid.width,grid.height);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (ObstaclePlacement marker in root.GetComponentsInChildren<ObstaclePlacement>())
                    obstacles.Add(new Vector2Int(Mathf.Clamp(marker.gridPosition.x,0,grid.width-1),Mathf.Clamp(marker.gridPosition.y,0,grid.height-1)));
                foreach (PathBlock path in root.GetComponentsInChildren<PathBlock>())
                {
                    GameObject prefab = PrefabUtility.GetCorrespondingObjectFromSource(path.gameObject);
                    if (prefab == null) throw new InvalidOperationException("Starting paths must be prefab instances: " + path.name);
                    Vector2Int coordinate = grid.GetDocumentPositionFromWorld(path.transform.position);
                    if (grid.useEndpointCoordinates && (path.isStart || path.isEnd))
                        coordinate = path.isStart ? grid.startPosition : grid.endPosition;
                    bool inside = coordinate.x >= 0 && coordinate.y >= 0 && coordinate.x < grid.width && coordinate.y < grid.height;
                    bool placed = inside && Vector2.Distance(path.transform.position,grid.GetCellWorldPositionFromDocument(coordinate)) < cellSize * .45f;
                    bool fromCoordinate = grid.useEndpointCoordinates && (path.isStart || path.isEnd);
                    if (fromCoordinate) placed = true;
                    blocks.Add(new LevelStartingBlock { prefab=prefab,
                        position=fromCoordinate ? grid.GetCellWorldPositionFromDocument(coordinate) : path.transform.position, rotation=path.transform.rotation,
                        scale=path.transform.lossyScale, placedOnGrid=placed, gridPosition=coordinate,
                        isStart=path.isStart,isEnd=path.isEnd,connectUp=path.connectUp,connectDown=path.connectDown,connectLeft=path.connectLeft,connectRight=path.connectRight });
                }
            }
            data.obstacles = new Vector2Int[obstacles.Count]; obstacles.CopyTo(data.obstacles);
            Array.Sort(data.obstacles,(a,b)=> a.y == b.y ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            data.startingBlocks = blocks.ToArray();
            if (!data.Validate(out string error)) throw new InvalidOperationException(error);
            System.IO.Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            LevelLibrary library = AssetDatabase.LoadAssetAtPath<LevelLibrary>(LibraryPath);
            if (library == null)
            { library = ScriptableObject.CreateInstance<LevelLibrary>(); library.name = "LevelLibrary"; AssetDatabase.CreateAsset(library,LibraryPath); }
            if (library.levels == null || library.levels.Length < number) Array.Resize(ref library.levels, number);
            string pathName = Folder + "/Level" + number.ToString("00") + ".asset";
            LevelData existing = AssetDatabase.LoadAssetAtPath<LevelData>(pathName);
            if (existing == null) { AssetDatabase.CreateAsset(data,pathName); existing = data; }
            else { EditorUtility.CopySerialized(data,existing); UnityEngine.Object.DestroyImmediate(data); }
            library.levels[number-1] = existing;
            EditorUtility.SetDirty(existing); EditorUtility.SetDirty(library); AssetDatabase.SaveAssets();
            return existing;
        }
        catch { if (data != null && !AssetDatabase.Contains(data)) UnityEngine.Object.DestroyImmediate(data); throw; }
    }
}