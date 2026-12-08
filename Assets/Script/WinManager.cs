using UnityEngine;
using System.Collections.Generic;

public class WinManager : MonoBehaviour
{
    public static WinManager Instance;
    private Cell[] allCells;
    private Cell[,] cachedGrid;
    private readonly Queue<Cell> pathQueue = new Queue<Cell>();
    private readonly HashSet<Cell> pathVisited = new HashSet<Cell>();

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        DraggableBlock.OnBlockPlaced += HandleBlockPlacedEvent;
    }

    void OnDisable()
    {
        DraggableBlock.OnBlockPlaced -= HandleBlockPlacedEvent;
    }

    // Giữ chữ ký của sự kiện đặt mảnh; mọi màn đều kiểm tra kết quả qua GameTimer.
    private void HandleBlockPlacedEvent(GameObject placedBlock)
    {
        TriggerGameStateCheck();
    }

    // Giữ tham số để các booster tiếp tục gọi như trước.
    public void TriggerGameStateCheck(GameObject placedBlock = null)
    {
        if (GameTimer.Instance != null) GameTimer.Instance.NotifyBoardChanged();
    }

    // Tra trực tiếp trong lưới; y + 1 là hướng lên.

    public static Cell GetCellAt(int x, int y)
    {
        GridManager manager = GridManager.Instance;
        if (manager == null || manager.cellGrid == null) return null;
        Cell[,] grid = manager.cellGrid;
        if (x < 0 || y < 0 || x >= grid.GetLength(0) || y >= grid.GetLength(1)) return null;
        Cell cell = grid[x, y];
        return cell != null && !cell.isObstacle ? cell : null;
    }

    private void RefreshCells()
    {
        GridManager manager = GridManager.Instance;
        Cell[,] grid = manager != null ? manager.cellGrid : null;
        if (grid == null)
        {
            cachedGrid = null;
            allCells = null;
            return;
        }
        if (ReferenceEquals(cachedGrid, grid) && allCells != null) return;

        cachedGrid = grid;
        var cells = new List<Cell>(grid.Length);
        foreach (Cell cell in grid)
        {
            if (cell != null) cells.Add(cell);
        }
        allCells = cells.ToArray();
    }

    public bool CheckWinCondition()
    {
        RefreshCells();
        pathQueue.Clear();
        pathVisited.Clear();
        if (allCells == null) return false;

        Cell startCell = null;
        PathBlock startBlock = null;
        foreach (Cell cell in allCells)
        {
            if (cell.isObstacle) continue;
            PathBlock block = cell.placedBlock;
            // Support a Start attached to a cell before placedBlock is registered.
            if (block == null) block = cell.GetComponentInChildren<PathBlock>();
            if (block != null && block.isStart)
            {
                startCell = cell;
                startBlock = block;
                break;
            }
        }
        if (startCell == null) return false;

        pathVisited.Add(startCell);
        pathQueue.Enqueue(startCell);
        while (pathQueue.Count > 0)
        {
            Cell cell = pathQueue.Dequeue();
            PathBlock current = cell == startCell ? startBlock : cell.placedBlock;
            if (current == null) continue;
            if (current.isEnd) return true;

            EnqueueNeighbor(cell.gridX, cell.gridY + 1, current.connectUp, 0);
            EnqueueNeighbor(cell.gridX, cell.gridY - 1, current.connectDown, 1);
            EnqueueNeighbor(cell.gridX - 1, cell.gridY, current.connectLeft, 2);
            EnqueueNeighbor(cell.gridX + 1, cell.gridY, current.connectRight, 3);
        }
        return false;
    }

    private void EnqueueNeighbor(int x, int y, bool sourcePort, int direction)
    {
        if (!sourcePort) return;
        Cell neighborCell = GetCellAt(x, y);
        if (neighborCell == null || neighborCell.placedBlock == null) return;
        PathBlock neighbor = neighborCell.placedBlock;
        bool matchingPort;
        switch (direction)
        {
            case 0: matchingPort = neighbor.connectDown; break;
            case 1: matchingPort = neighbor.connectUp; break;
            case 2: matchingPort = neighbor.connectRight; break;
            default: matchingPort = neighbor.connectLeft; break;
        }
        if (matchingPort && pathVisited.Add(neighborCell)) pathQueue.Enqueue(neighborCell);
    }

    // Dữ liệu cổng dùng để xét đường tiềm năng, không thử đặt bài hay thay đổi bàn thật.
    private struct Conn
    {
        public bool up, down, left, right, isStart, isEnd;
    }

    private static Conn ToConn(PathBlock p)
    {
        Conn c = new Conn();
        c.up = p.connectUp;
        c.down = p.connectDown;
        c.left = p.connectLeft;
        c.right = p.connectRight;
        c.isStart = p.isStart;
        c.isEnd = p.isEnd;
        return c;
    }

    private int simMinX, simMinY, simW, simH;
    private bool[,] simExists;
    private bool[,] simFilled;
    private Conn[,] simGrid;
    private bool simHasStart;
    private bool simHasEnd;
    private int simStartX, simStartY;

    public bool TryGetLoseReason(out string reason)
    {
        reason = null;
        RefreshCells();
        GridManager grid = GridManager.Instance;
        if (grid == null || allCells == null || allCells.Length == 0) return false;
        BuildSimulation();
        if (!simHasStart || !simHasEnd) return false;
        if (!IsPathPotentiallyPossible())
        {
            reason = "Start hoặc End đã bị bịt kín.";
            return true;
        }
        int remaining = grid.GetRemainingHandCount();
        if (remaining > 0 && !grid.HasAnyPlacementInCurrentHand())
        {
            reason = "Không còn mảnh nào trên tay đặt được.";
            return true;
        }
        // An empty hand can be between batches; wait for the next batch.
        if (remaining == 0 && !grid.HasRemainingBlocksInPool())
        {
            reason = "Đã hết bài mà chưa nối được Start với End.";
            return true;
        }
        return false;
    }

    private void BuildSimulation()
    {
        int minX = int.MaxValue, minY = int.MaxValue;
        int maxX = int.MinValue, maxY = int.MinValue;

        foreach (Cell c in allCells)
        {
            if (c.gridX < minX) minX = c.gridX;
            if (c.gridY < minY) minY = c.gridY;
            if (c.gridX > maxX) maxX = c.gridX;
            if (c.gridY > maxY) maxY = c.gridY;
        }

        simMinX = minX;
        simMinY = minY;
        simW = maxX - minX + 1;
        simH = maxY - minY + 1;

        simExists = new bool[simW, simH];
        simFilled = new bool[simW, simH];
        simGrid = new Conn[simW, simH];
        simHasStart = false;

        foreach (Cell c in allCells)
        {
            int ix = c.gridX - simMinX;
            int iy = c.gridY - simMinY;
            simExists[ix, iy] = !c.isObstacle;
            if (c.isObstacle) continue;

            if (c.placedBlock != null)
            {
                Conn conn = ToConn(c.placedBlock);
                simGrid[ix, iy] = conn;
                simFilled[ix, iy] = true;

                if (conn.isStart)
                {
                    simHasStart = true;
                    simStartX = ix;
                    simStartY = iy;
                }
            }
        }

        // Start/End có thể chưa được gán vào cell.placedBlock -> lấy trực tiếp từ PathBlock,
        // giống cách CheckWinCondition tìm Start, để bản mô phỏng luôn có đủ Start và End.
        PathBlock[] allPathBlocks = FindObjectsByType<PathBlock>(FindObjectsSortMode.None);
        foreach (PathBlock pb in allPathBlocks)
        {
            if (!pb.isStart && !pb.isEnd) continue;

            Cell owner = pb.GetComponentInParent<Cell>();
            if (owner == null || owner.isObstacle) continue;

            int ix = owner.gridX - simMinX;
            int iy = owner.gridY - simMinY;
            if (ix < 0 || iy < 0 || ix >= simW || iy >= simH) continue;

            Conn conn = ToConn(pb);
            simGrid[ix, iy] = conn;
            simFilled[ix, iy] = true;

            if (conn.isStart)
            {
                simHasStart = true;
                simStartX = ix;
                simStartY = iy;
            }
        }

        simHasEnd = false;
        for (int ex = 0; ex < simW; ex++)
        {
            for (int ey = 0; ey < simH; ey++)
            {
                if (simFilled[ex, ey] && simGrid[ex, ey].isEnd) simHasEnd = true;
            }
        }
    }

    // Ô trống có thể nối mọi hướng; mảnh đã đặt vẫn phải khớp cổng.

    private bool IsPathPotentiallyPossible()
    {
        bool[,] visited = new bool[simW, simH];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();

        queue.Enqueue(new Vector2Int(simStartX, simStartY));
        visited[simStartX, simStartY] = true;

        while (queue.Count > 0)
        {
            Vector2Int curr = queue.Dequeue();
            int cx = curr.x;
            int cy = curr.y;

            bool cFilled = simFilled[cx, cy];
            Conn cConn = cFilled ? simGrid[cx, cy] : default(Conn);

            if (cFilled && cConn.isEnd) return true; // Nếu lan tới được đích -> Vẫn còn hi vọng

            // Hàm nội bộ kiểm tra ô lân cận
            void TryEnqueue(int nx, int ny, bool currHasPort, string dir)
            {
                if (nx < 0 || ny < 0 || nx >= simW || ny >= simH) return;
                if (!simExists[nx, ny] || visited[nx, ny]) return;

                bool nFilled = simFilled[nx, ny];
                Conn nConn = nFilled ? simGrid[nx, ny] : default(Conn);

                // 1. Ô hiện tại có mở cổng về hướng đó không? (Ô trống luôn mở)
                bool currCanConnect = !cFilled || currHasPort;

                // 2. Ô đích có mở cổng đón nhận không? (Ô trống luôn đón nhận)
                bool nHasPort = !nFilled;
                if (!nHasPort)
                {
                    if (dir == "Up") nHasPort = nConn.down;
                    if (dir == "Down") nHasPort = nConn.up;
                    if (dir == "Left") nHasPort = nConn.right;
                    if (dir == "Right") nHasPort = nConn.left;
                }

                // Nếu cổng khớp nhau, cho phép loang tiếp
                if (currCanConnect && nHasPort)
                {
                    queue.Enqueue(new Vector2Int(nx, ny));
                    visited[nx, ny] = true;
                }
            }

            TryEnqueue(cx, cy + 1, cConn.up, "Up");
            TryEnqueue(cx, cy - 1, cConn.down, "Down");
            TryEnqueue(cx - 1, cy, cConn.left, "Left");
            TryEnqueue(cx + 1, cy, cConn.right, "Right");
        }

        return false; // Bị bịt kín vĩnh viễn
    }

}
