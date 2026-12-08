using UnityEngine;
using System.Collections.Generic;

public class GridManager : MonoBehaviour
{
    [Header("Cài đặt Lưới")]
    public int width = 5;
    public int height = 5;
    public float frameSize = 8f;

    [Header("Nền dưới lưới")]
    [SerializeField] private Color gridBackgroundColor = new Color(96f / 255f, 53f / 255f, 31f / 255f, 1f);
    [SerializeField, Min(0f)] private float gridBorderThickness = 0.03f;

    private SpriteRenderer gridBackground;
    private Sprite gridBackgroundSprite;
    private Texture2D gridBackgroundTexture;

    [Header("Hệ thống bốc đường")]
    public GameObject cellPrefab;
    public GameObject[] pathPrefabs;
    public Transform[] handSlots;
    public int totalBlocks = 15;

    [Header("Hình che mảnh bí mật")]
    [SerializeField] private Sprite coverWithTwigs;
    [SerializeField] private Sprite coverWithLeaves;

    [Header("Hiệu ứng bay lớp che")]
    [SerializeField] private Sprite[] flyingTwigSprites;
    [SerializeField] private Sprite[] flyingLeafSprites;

    [Header("Bo ba co dinh khi xep level")]
    public bool useFixedHands = false;
    public HandBatchDefinition[] levelHands = new HandBatchDefinition[0];
    private int nextFixedHand;
    private int successfulPlacementsThisHand;
    private bool fixedHandsValid;
    [Header("Start / End - toa do goc tren trai")]
    [Tooltip("Bat de dat Start/End theo toa do. Tat de giu cach keo tha nhu truoc.")]
    public bool useEndpointCoordinates = false;
    public GameObject startPrefab;
    public GameObject endPrefab;
    [Tooltip("(0,0) o goc tren trai. X sang phai, Y xuong duoi.")]
    public Vector2Int startPosition = new Vector2Int(0, 0);
    public Vector2Int endPosition = new Vector2Int(4, 4);
    [Header("Vat can dat san - toa do goc tren trai")]
    [Tooltip("(0,0) o goc tren trai. X tang sang phai, Y tang xuong duoi.")]
    public Vector2Int[] obstaclePositions = new Vector2Int[0];
    [SerializeField] private GameObject obstaclePrefab;
    // --- CÁC BIẾN MỚI CHO WINMANAGER ---
    [HideInInspector] public Cell[,] cellGrid;
    [HideInInspector] public int totalWidth;
    [HideInInspector] public int totalHeight;
    // -----------------------------------

    private LevelData activeLevel;
    private List<GameObject> currentHand = new List<GameObject>();
    private readonly List<SecretCard> secretCardsThisHand = new List<SecretCard>();

    void Awake()
    {
        Instance = this;
        activeLevel = LevelSession.GetActiveLevel(gameObject.scene.path);
        if (activeLevel != null) activeLevel.ApplyGridSettings(this);
    }
    void OnEnable()
    {
        DraggableBlock.OnBlockPlaced += HandleBlockPlaced;
    }

    void OnDisable()
    {
        DraggableBlock.OnBlockPlaced -= HandleBlockPlaced;
    }

    void Start()
    {
        if (activeLevel != null)
            foreach (PathBlock authored in FindObjectsByType<PathBlock>(FindObjectsSortMode.None))
                if (authored.gameObject.scene == gameObject.scene) authored.gameObject.SetActive(false);
        GenerateGrid();
        if (activeLevel != null) SpawnSavedStartingBlocks();
        else if (useEndpointCoordinates) PlaceSceneEndpoints();
        nextFixedHand = 0;
        fixedHandsValid = !useFixedHands || ValidateLevelHands();
        DrawNewHand();
        if (GameTimer.Instance != null) GameTimer.Instance.NotifyBoardChanged();
    }
    public static GridManager Instance;


    // Thêm hàm kiểm tra kho
    public bool HasRemainingBlocksInPool()
    {
        return useFixedHands ? fixedHandsValid && levelHands != null && nextFixedHand < levelHands.Length : totalBlocks > 0;
    }
    public int GetRemainingHandCount()
    {
        int count = 0;
        foreach (GameObject card in currentHand)
        {
            if (card == null) continue;
            DraggableBlock block = card.GetComponent<DraggableBlock>();
            if (block != null && !block.IsPlaced) count++;
        }
        return count;
    }
    // Counts unplaced cards in the hand and all future hands.
    public int GetRemainingBlockCount()
    {
        int count = GetRemainingHandCount();
        if (!useFixedHands) return count + Mathf.Max(0, totalBlocks);
        if (!fixedHandsValid || levelHands == null) return count;
        for (int h = nextFixedHand; h < levelHands.Length; h++)
        {
            HandBatchDefinition hand = levelHands[h];
            if (hand == null || hand.cards == null) continue;
            foreach (HandCardDefinition card in hand.cards)
                if (card != null && card.pathPrefab != null) count++;
        }
        return count;
    }

    public bool HasAnyPlacementInCurrentHand()
    {
        if (cellGrid == null) return false;
        foreach (GameObject card in currentHand)
        {
            if (card == null) continue;
            DraggableBlock block = card.GetComponent<DraggableBlock>();
            PathBlock path = card.GetComponent<PathBlock>();
            if (block == null || block.IsPlaced || path == null) continue;
            foreach (Cell cell in cellGrid)
                if (cell != null && cell.CanPlaceBlock && DraggableBlock.IsPlacementValid(path, cell)) return true;
        }
        return false;
    }
    public Vector3 GetCellWorldPositionFromDocument(Vector2Int position)
    {
        float cellSize = frameSize / Mathf.Max(width, height);
        return new Vector3(-(width * cellSize) / 2f + cellSize / 2f + position.x * cellSize,
            -(height * cellSize) / 2f + cellSize / 2f + (height - 1 - position.y) * cellSize, 0f);
    }

    public Vector2Int GetDocumentPositionFromWorld(Vector3 worldPosition)
    {
        float cellSize = frameSize / Mathf.Max(width, height);
        float startX = -(width * cellSize) / 2f + cellSize / 2f;
        float startY = -(height * cellSize) / 2f + cellSize / 2f;
        return new Vector2Int(Mathf.RoundToInt((worldPosition.x - startX) / cellSize),
            height - 1 - Mathf.RoundToInt((worldPosition.y - startY) / cellSize));
    }
    void GenerateGrid()
    {
        // Khởi tạo kích thước và mảng lưu trữ lưới
        totalWidth = width;
        totalHeight = height;
        cellGrid = new Cell[width, height];
        var obstacles = new HashSet<Vector2Int>();
        if (obstaclePositions != null)
        {
            foreach (Vector2Int position in obstaclePositions)
            {
                if (position.x < 0 || position.y < 0 || position.x >= width || position.y >= height)
                {
                    Debug.LogWarning("Vat can ngoai luoi, bo qua: " + position);
                    continue;
                }
                obstacles.Add(position);
            }
        }

        // Read level-author obstacles before gameplay; hide their editor markers.
        foreach (ObstaclePlacement marker in FindObjectsByType<ObstaclePlacement>(FindObjectsSortMode.None))
        {
            if (activeLevel != null) { marker.gameObject.SetActive(false); continue; }
            Vector2Int position = marker.gridPosition;
            if (position.x >= 0 && position.y >= 0 && position.x < width && position.y < height)
                obstacles.Add(position);
            else
                Debug.LogWarning("Vat can dat san ngoai luoi, bo qua: " + position);
            marker.gameObject.SetActive(false);
        }
        float maxCells = Mathf.Max(width, height);
        float cellSize = frameSize / maxCells;
        CreateGridBackground(cellSize);
        float visualSize = Mathf.Max(cellSize - gridBorderThickness, cellSize * 0.01f);
        float startX = -(width * cellSize) / 2f + (cellSize / 2f);
        float startY = -(height * cellSize) / 2f + (cellSize / 2f);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                float posX = startX + (x * cellSize);
                float posY = startY + (y * cellSize);

                GameObject newCell = Instantiate(cellPrefab, new Vector2(posX, posY), Quaternion.identity);
                newCell.transform.localScale = new Vector3(visualSize, visualSize, 1f);
                newCell.name = $"Cell {x}_{y}";
                newCell.transform.SetParent(transform);

                Cell cellScript = newCell.GetComponent<Cell>();
                cellScript.gridX = x;
                cellScript.gridY = y;

                // Lưu ô vào mảng quản lý
                cellGrid[x, y] = cellScript;
                // Document Y goes down; the existing board Y goes up.
                cellScript.isObstacle = obstacles.Contains(new Vector2Int(x, height - 1 - y));
                if (cellScript.isObstacle) CreateObstacleVisual(cellScript);
            }
        }
        Camera.main.transform.position = new Vector3(0, 0, -10f);
    }

    private void CreateGridBackground(float cellSize)
    {
        if (gridBackground == null)
        {
            // A one-unit white square can be scaled to the full board.
            gridBackgroundTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            gridBackgroundTexture.filterMode = FilterMode.Point;
            gridBackgroundTexture.wrapMode = TextureWrapMode.Clamp;
            gridBackgroundTexture.SetPixel(0, 0, Color.white);
            gridBackgroundTexture.Apply();

            gridBackgroundSprite = Sprite.Create(
                gridBackgroundTexture,
                new Rect(0f, 0f, 1f, 1f),
                new Vector2(0.5f, 0.5f),
                1f,
                0,
                SpriteMeshType.FullRect
            );

            GameObject backgroundObject = new GameObject("GridBackground");
            gridBackground = backgroundObject.AddComponent<SpriteRenderer>();
            gridBackground.sprite = gridBackgroundSprite;
        }

        // GenerateGrid centers the board at world (0, 0).
        // Set the world size before parenting, just as the cells do.
        Transform backgroundTransform = gridBackground.transform;
        backgroundTransform.SetParent(null, true);
        backgroundTransform.SetPositionAndRotation(new Vector3(0f, 0f, 0.1f), Quaternion.identity);
        backgroundTransform.localScale = new Vector3(width * cellSize, height * cellSize, 1f);
        backgroundTransform.SetParent(transform, true);

        gridBackground.color = gridBackgroundColor;
        SpriteRenderer cellImage = cellPrefab.GetComponentInChildren<SpriteRenderer>();
        if (cellImage != null)
        {
            gridBackground.sharedMaterial = cellImage.sharedMaterial;
            gridBackground.sortingLayerID = cellImage.sortingLayerID;
            gridBackground.sortingOrder = cellImage.sortingOrder - 1;
        }
    }

    private void PlaceSceneEndpoints()
    {
        bool hasStart = false, hasEnd = false;
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (PathBlock path in root.GetComponentsInChildren<PathBlock>())
            {
                hasStart |= path.isStart;
                hasEnd |= path.isEnd;
            }
        if (!hasStart && startPrefab != null) LevelSession.OwnRuntimeObject(Instantiate(startPrefab));
        if (!hasEnd && endPrefab != null) LevelSession.OwnRuntimeObject(Instantiate(endPrefab));

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (PathBlock path in root.GetComponentsInChildren<PathBlock>())
            {
                if (!path.isStart && !path.isEnd) continue;
                Vector2Int point = path.isStart ? startPosition : endPosition;
                if (point.x < 0 || point.y < 0 || point.x >= width || point.y >= height)
                { Debug.LogError("Start/End outside grid: " + point); continue; }
                Cell cell = cellGrid[point.x, height - 1 - point.y];
                if (cell.isObstacle || cell.placedBlock != null)
                { Debug.LogError("Start/End overlaps another block: " + point); continue; }
                DraggableBlock draggable = path.GetComponent<DraggableBlock>();
                if (draggable != null) draggable.SetPlaced(cell);
                else
                {
                    path.transform.position = cell.transform.position;
                    path.transform.SetParent(cell.transform);
                    cell.placedBlock = path;
                }
            }
    }

    private void SpawnSavedStartingBlocks()
    {
        foreach (LevelStartingBlock data in activeLevel.startingBlocks)
        {
            GameObject block = Instantiate(data.prefab, data.position, data.rotation);
            LevelSession.OwnRuntimeObject(block);
            block.transform.localScale = data.scale;
            PathBlock path = block.GetComponent<PathBlock>();
            path.isStart = data.isStart; path.isEnd = data.isEnd;
            path.connectUp = data.connectUp; path.connectDown = data.connectDown; path.connectLeft = data.connectLeft; path.connectRight = data.connectRight;
            if (!data.placedOnGrid) continue;
            Cell cell = cellGrid[data.gridPosition.x, height - 1 - data.gridPosition.y];
            DraggableBlock draggable = block.GetComponent<DraggableBlock>();
            if (draggable != null) draggable.SetPlaced(cell);
            else { block.transform.SetParent(cell.transform); block.transform.position = cell.transform.position; cell.placedBlock = path; }
        }
    }
    private void CreateObstacleVisual(Cell cell)
    {
        if (obstaclePrefab == null) { Debug.LogError("Assign the existing obstacle prefab.", this); return; }
        GameObject visual = Instantiate(obstaclePrefab, cell.transform, false);
        visual.name = "RockObstacle";
        visual.transform.localPosition = new Vector3(0f, 0f, -.1f);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        var marker = visual.GetComponent<ObstaclePlacement>();
        if (marker != null) marker.enabled = false;
        SpriteRenderer image = visual.GetComponent<SpriteRenderer>();
        SpriteRenderer baseImage = cell.GetComponent<SpriteRenderer>();
        if (image != null && baseImage != null) { image.sortingLayerID = baseImage.sortingLayerID; image.sortingOrder = baseImage.sortingOrder + 1; }
        cell.name += " [Obstacle]";
    }
    void OnDestroy()
    {
        if (gridBackground != null) Destroy(gridBackground.gameObject);
        if (gridBackgroundSprite != null) Destroy(gridBackgroundSprite);
        if (gridBackgroundTexture != null) Destroy(gridBackgroundTexture);
        if (Instance == this) Instance = null;
    }

    // Editor preview uses the same world coordinates as GenerateGrid.
    // It creates no cells or scene objects and is hidden during gameplay.
    void OnDrawGizmos()
    {
        if (Application.isPlaying || width <= 0 || height <= 0 || frameSize <= 0f
            || !float.IsFinite(frameSize)) return;
        float size = frameSize / Mathf.Max(width, height);
        float left = -width * size / 2f;
        float bottom = -height * size / 2f;
        Color previous = Gizmos.color;
        Gizmos.color = new Color(1f, .85f, .35f, .9f);
        for (int x = 0; x <= width; x++)
            Gizmos.DrawLine(new Vector3(left + x * size, bottom, 0f),
                new Vector3(left + x * size, -bottom, 0f));
        for (int y = 0; y <= height; y++)
            Gizmos.DrawLine(new Vector3(left, bottom + y * size, 0f),
                new Vector3(-left, bottom + y * size, 0f));
        Gizmos.color = previous;
    }

    void OnDrawGizmosSelected()
    {
        if (width <= 0 || height <= 0 || obstaclePositions == null) return;
        float cellSize = frameSize / Mathf.Max(width, height);
        float startX = -(width * cellSize) / 2f + cellSize / 2f;
        float startY = -(height * cellSize) / 2f + cellSize / 2f;
        foreach (Vector2Int position in obstaclePositions)
        {
            if (position.x < 0 || position.y < 0 || position.x >= width || position.y >= height) continue;
            Vector3 center = new Vector3(startX + position.x * cellSize,
                startY + (height - 1 - position.y) * cellSize, 0f);
            Gizmos.color = new Color(0.25f, 0.3f, 0.35f, 0.8f);
            Gizmos.DrawWireCube(center, new Vector3(cellSize * 0.85f, cellSize * 0.85f, 0.05f));

        }
    }
    private bool ValidateLevelHands()
    {
        if (handSlots == null || handSlots.Length < 3 || handSlots[0] == null || handSlots[1] == null || handSlots[2] == null)
        {
            Debug.LogError("Level Hands: can 3 Hand Slots.");
            return false;
        }
        if (levelHands == null || levelHands.Length == 0)
        {
            Debug.LogError("Level Hands: chua cau hinh bo bai co dinh.");
            return false;
        }
        for (int h = 0; h < levelHands.Length; h++)
        {
            HandBatchDefinition hand = levelHands[h];
            if (hand == null || hand.cards == null || hand.cards.Length != 3)
            {
                Debug.LogError("Level Hands: bo " + (h + 1) + " phai co dung 3 la.");
                return false;
            }
            foreach (HandCardDefinition card in hand.cards)
            {
                if (card == null || card.pathPrefab == null)
                {
                    Debug.LogError("Level Hands: bo " + (h + 1) + " co la chua gan prefab.");
                    return false;
                }
                PathBlock path = card.pathPrefab.GetComponent<PathBlock>();
                if (path == null || path.isStart || path.isEnd || card.pathPrefab.GetComponent<DraggableBlock>() == null
                    || card.pathPrefab.GetComponent<SpriteRenderer>() == null)
                {
                    Debug.LogError("Level Hands: chi dung prefab manh duong, khong dung Start/End/vat can.");
                    return false;
                }
                if (card.secretType != SecretType.Normal && card.secretType != SecretType.Secret1 && card.secretType != SecretType.Secret2)
                {
                    Debug.LogError("Level Hands: Secret Type khong hop le.");
                    return false;
                }
            }

        }
        return true;
    }

    void DrawNewHand()
    {
        if (currentHand.Count != 0) return;
        if (!HasRemainingBlocksInPool())
        {
            if (useFixedHands && fixedHandsValid) Debug.Log("Het bo bai. Van co the dung booster khi con thoi gian.");
            return;
        }
        successfulPlacementsThisHand = 0;
        secretCardsThisHand.Clear();
        float cellSize = frameSize / Mathf.Max(width, height);
        if (useFixedHands)
        {
            HandBatchDefinition hand = levelHands[nextFixedHand];
            for (int i = 0; i < 3; i++) SpawnHandCard(hand.cards[i].pathPrefab, hand.cards[i].secretType, i, cellSize);
            nextFixedHand++;
            return;
        }
        // Keep the existing random prototype mode when fixed hands are not enabled.
        if (pathPrefabs == null || pathPrefabs.Length == 0 || handSlots == null || handSlots.Length < 3) return;
        for (int i = 0; i < 3 && totalBlocks > 0; i++)
        {
            int randomIndex = Random.Range(0, pathPrefabs.Length);
            SpawnHandCard(pathPrefabs[randomIndex], SecretType.Normal, i, cellSize);
            totalBlocks--;
        }
    }

    private void SpawnHandCard(GameObject prefab, SecretType secretType, int slot, float cellSize)
    {
        GameObject card = Instantiate(prefab, new Vector3(handSlots[slot].position.x, handSlots[slot].position.y, -1f), Quaternion.identity);
        LevelSession.OwnRuntimeObject(card);
        card.transform.localScale = new Vector3(cellSize, cellSize, 1f);
        SecretCard secret = card.GetComponent<SecretCard>();
        if (secret == null) { Debug.LogError("Assign SecretCard on the path prefab.", card); return; }
        secret.Configure(
            secretType, coverWithTwigs, coverWithLeaves, flyingTwigSprites, flyingLeafSprites
        );
        currentHand.Add(card);
        if (secret.IsHidden) secretCardsThisHand.Add(secret);
    }
    private void HandleBlockPlaced(GameObject placedBlock)
    {
        if (!currentHand.Remove(placedBlock)) return;
        successfulPlacementsThisHand++;

        // Update secret cards from this hand, including those already on the board.
        foreach (SecretCard secret in secretCardsThisHand)
        {
            if (secret != null && secret.IsHidden)
            {
                secret.RevealAfterOtherPlacements(successfulPlacementsThisHand);
            }
        }
        if (GameTimer.Instance != null)
        {
            GameTimer.Instance.NotifyBoardChanged();
            if (GameTimer.Instance.IsGameOver) return;
        }

        if (currentHand.Count == 0)
        {
            DrawNewHand();
            if (GameTimer.Instance != null) GameTimer.Instance.NotifyBoardChanged();
        }
    }
}