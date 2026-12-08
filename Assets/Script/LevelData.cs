using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class LevelStartingBlock
{
    public GameObject prefab;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    public Vector3 scale = Vector3.one;
    public bool placedOnGrid;
    public Vector2Int gridPosition;
    public bool isStart, isEnd, connectUp, connectDown, connectLeft, connectRight;
}

[CreateAssetMenu(menuName = "Puzzle/Level Data")]
public class LevelData : ScriptableObject
{
    [Min(1)] public int levelNumber = 1;
    public string scenePath;
    [Min(1)] public int width = 5, height = 5;
    [Min(.1f)] public float frameSize = 4.5f;
    [Min(1)] public float durationSeconds = 120f;
    public GameObject cellPrefab;
    public GameObject[] pathPrefabs = new GameObject[0];
    public bool useFixedHands = true;
    [Min(0)] public int totalBlocks = 25;
    public HandBatchDefinition[] hands = new HandBatchDefinition[0];
    public Vector2Int[] obstacles = new Vector2Int[0];
    public LevelStartingBlock[] startingBlocks = new LevelStartingBlock[0];

    public bool Validate(out string error)
    {
        error = "";
        if (levelNumber < 1 || width < 1 || height < 1 || frameSize <= 0 || !float.IsFinite(frameSize)
            || durationSeconds < 1 || !float.IsFinite(durationSeconds) || cellPrefab == null || cellPrefab.GetComponent<Cell>() == null)
        { error = "Invalid grid, timer or cell prefab."; return false; }
        var occupied = new HashSet<Vector2Int>();
        foreach (Vector2Int point in obstacles ?? new Vector2Int[0])
            if (!Inside(point)) { error = "Obstacle outside grid: " + point; return false; }
            else occupied.Add(point);
        if (useFixedHands)
        {
            if (hands == null || hands.Length == 0) { error = "Fixed deck is empty."; return false; }
            foreach (HandBatchDefinition hand in hands)
            {
                if (hand == null || hand.cards == null || hand.cards.Length != 3) { error = "Every hand needs exactly three cards."; return false; }
                foreach (HandCardDefinition card in hand.cards)
                    if (card == null || !ValidCard(card.pathPrefab) || !Enum.IsDefined(typeof(SecretType), card.secretType))
                    { error = "Invalid hand card or secret type."; return false; }
            }
        }
        else
        {
            if (totalBlocks < 1 || pathPrefabs == null || pathPrefabs.Length == 0) { error = "Random deck is empty."; return false; }
            foreach (GameObject prefab in pathPrefabs)
                if (!ValidCard(prefab)) { error = "Invalid random path prefab."; return false; }
        }
        int starts = 0, ends = 0;
        foreach (LevelStartingBlock block in startingBlocks ?? new LevelStartingBlock[0])
        {
            if (block == null || block.prefab == null || block.prefab.GetComponent<PathBlock>() == null)
            { error = "Starting block needs a path prefab."; return false; }
            if (block.isStart) starts++;
            if (block.isEnd) ends++;
            if (block.placedOnGrid && (!Inside(block.gridPosition) || !occupied.Add(block.gridPosition)))
            { error = "Starting blocks overlap or lie outside grid."; return false; }
        }
        if (starts != 1 || ends != 1) { error = "A level needs exactly one Start and one End."; return false; }
        return true;
    }
    private bool Inside(Vector2Int p) => p.x >= 0 && p.y >= 0 && p.x < width && p.y < height;
    private static bool ValidCard(GameObject prefab)
    {
        if (prefab == null) return false;
        PathBlock path = prefab.GetComponent<PathBlock>();
        return path != null && !path.isStart && !path.isEnd && prefab.GetComponent<DraggableBlock>() != null && prefab.GetComponent<SpriteRenderer>() != null;
    }
    public static HandBatchDefinition[] CloneHands(HandBatchDefinition[] source)
    {
        if (source == null) return new HandBatchDefinition[0];
        var copy = new HandBatchDefinition[source.Length];
        for (int h = 0; h < source.Length; h++)
        {
            copy[h] = new HandBatchDefinition();
            for (int c = 0; c < 3; c++) copy[h].cards[c] = new HandCardDefinition
            { pathPrefab = source[h].cards[c].pathPrefab, secretType = source[h].cards[c].secretType };
        }
        return copy;
    }
    public void ApplyGridSettings(GridManager grid)
    {
        grid.width = width; grid.height = height; grid.frameSize = frameSize;
        grid.cellPrefab = cellPrefab; grid.pathPrefabs = (GameObject[])pathPrefabs.Clone();
        grid.useFixedHands = useFixedHands; grid.totalBlocks = totalBlocks;
        grid.levelHands = useFixedHands ? CloneHands(hands) : new HandBatchDefinition[0]; grid.obstaclePositions = (Vector2Int[])obstacles.Clone();
    }
}