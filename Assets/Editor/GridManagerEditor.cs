using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(GridManager))]
public class GridManagerEditor : Editor
{
    private string coordinateError = "";
    public override void OnInspectorGUI()
    {
        GridManager grid = (GridManager)target;
        bool enabledBefore = grid.useEndpointCoordinates;
        Vector2Int startBefore = grid.startPosition, endBefore = grid.endPosition;
        int widthBefore = grid.width, heightBefore = grid.height;
        float sizeBefore = grid.frameSize;
        DrawDefaultInspector();
        if (EditorApplication.isPlaying) return;
        EditorGUILayout.HelpBox("Nhập Start Position / End Position và Obstacle Positions tại đây. (0,0) = góc trên trái. Bật Use Endpoint Coordinates để dùng tọa độ Start/End. Chọn màn, lưu và chơi thử trong Puzzle > Level Manager.", MessageType.Info);
        bool changed = enabledBefore != grid.useEndpointCoordinates || startBefore != grid.startPosition
            || endBefore != grid.endPosition || widthBefore != grid.width || heightBefore != grid.height || sizeBefore != grid.frameSize;
        if (grid.useEndpointCoordinates && (changed || GUILayout.Button("Áp dụng tọa độ Start/End")))
        {
            try { ApplyEndpointCoordinates(grid); coordinateError = ""; }
            catch(Exception e) { coordinateError=e.Message; }
        }
        if(!string.IsNullOrEmpty(coordinateError)) EditorGUILayout.HelpBox(coordinateError,MessageType.Warning);
        if(GUILayout.Button("Reset bố cục & bài"))
        {
            ResetCoordinates(grid);
            coordinateError = "Đã xóa tọa độ, vật cản và bộ bài. Xếp lại bộ bài và đặt Start/End trước khi lưu hoặc chơi.";
        }
        if(GUILayout.Button("Mở Level Manager")) LevelAuthoringWindow.Open();
    }

    public static void ResetCoordinates(GridManager grid)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Dừng Play trước khi reset.");
        GoHomeLevelAuthoring.CollectLayoutObjects(grid);
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Reset Start End and Obstacles");
        Undo.RecordObject(grid, "Reset Grid Coordinates");
        grid.useEndpointCoordinates = true;
        grid.startPosition = Vector2Int.zero;
        grid.endPosition = Vector2Int.zero;
        grid.obstaclePositions = new Vector2Int[0];
        grid.levelHands = new HandBatchDefinition[0];
        grid.totalBlocks = 0;
        Vector3 position = grid.width > 0 && grid.height > 0
            ? grid.GetCellWorldPositionFromDocument(Vector2Int.zero) : Vector3.zero;
        foreach (GameObject root in grid.gameObject.scene.GetRootGameObjects())
        {
            foreach (PathBlock path in root.GetComponentsInChildren<PathBlock>(true))
            {
                if (!path.isStart && !path.isEnd)
                {
                    Undo.RecordObject(path.gameObject, "Clear Authored Road");
                    path.gameObject.SetActive(false);
                    continue;
                }
                Undo.RecordObject(path.transform, "Reset Endpoint Position");
                path.transform.position = position;
            }
            foreach (ObstaclePlacement marker in root.GetComponentsInChildren<ObstaclePlacement>(true))
            {
                Undo.RecordObject(marker.gameObject, "Clear Obstacle Marker");
                marker.gameObject.SetActive(false);
            }
        }
        EditorUtility.SetDirty(grid);
        EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        Undo.CollapseUndoOperations(group);
        SceneView.RepaintAll();
    }

    public static void ApplyEndpointCoordinates(GridManager grid)
    {
        if(EditorApplication.isPlaying) throw new InvalidOperationException("Dừng Play trước khi chỉnh.");
        if(grid.width<1 || grid.height<1 || grid.frameSize<=0 || !float.IsFinite(grid.frameSize))
            throw new InvalidOperationException("Kích thước lưới không hợp lệ.");
        Vector2Int[] points={grid.startPosition,grid.endPosition};
        foreach(var p in points)
            if(p.x<0 || p.y<0 || p.x>=grid.width || p.y>=grid.height)
                throw new InvalidOperationException("Start/End ngoài lưới: "+p);
        if(points[0]==points[1]) throw new InvalidOperationException("Start và End không được trùng ô.");
        foreach(var p in grid.obstaclePositions ?? new Vector2Int[0])
            if(p==points[0] || p==points[1]) throw new InvalidOperationException("Start/End trùng vật cản: "+p);
        GoHomeLevelAuthoring.CollectLayoutObjects(grid);
        PathBlock start=null,end=null;
        foreach(var root in grid.gameObject.scene.GetRootGameObjects())
            foreach(var path in root.GetComponentsInChildren<PathBlock>(true))
            {
                if(path.isStart) { if(start!=null) throw new InvalidOperationException("Scene có nhiều Start."); start=path; }
                if(path.isEnd) { if(end!=null) throw new InvalidOperationException("Scene có nhiều End."); end=path; }
            }
        GameObject startPrefab = grid.startPrefab != null ? grid.startPrefab
            : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Start.prefab");
        GameObject endPrefab = grid.endPrefab != null ? grid.endPrefab
            : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/end.prefab");
        if (startPrefab == null || startPrefab.GetComponent<PathBlock>() == null || !startPrefab.GetComponent<PathBlock>().isStart
            || endPrefab == null || endPrefab.GetComponent<PathBlock>() == null || !endPrefab.GetComponent<PathBlock>().isEnd)
            throw new InvalidOperationException("Không tìm thấy prefab Start/End hợp lệ.");
        Undo.RecordObject(grid, "Assign Endpoint Prefabs");
        grid.startPrefab = startPrefab;
        grid.endPrefab = endPrefab;
        EditorUtility.SetDirty(grid);
        if(start == null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(startPrefab, grid.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(instance, "Create Start");
            GoHomeLevelAuthoring.ParentToLayout(grid, instance.transform);
            start = instance.GetComponent<PathBlock>();
            start.transform.localScale = Vector3.one * (grid.frameSize / Mathf.Max(grid.width,grid.height));
        }
        if(end == null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(endPrefab, grid.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(instance, "Create End");
            GoHomeLevelAuthoring.ParentToLayout(grid, instance.transform);
            end = instance.GetComponent<PathBlock>();
            end.transform.localScale = Vector3.one * (grid.frameSize / Mathf.Max(grid.width,grid.height));
        }
        Undo.RecordObjects(new UnityEngine.Object[]{start.transform,end.transform},"Position Start and End");
        start.transform.position=grid.GetCellWorldPositionFromDocument(grid.startPosition);
        end.transform.position=grid.GetCellWorldPositionFromDocument(grid.endPosition);
        EditorSceneManager.MarkSceneDirty(grid.gameObject.scene);
        SceneView.RepaintAll();
    }
}
