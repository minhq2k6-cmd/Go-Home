using UnityEngine;
using UnityEngine.InputSystem; // Bắt buộc phải có thư viện này cho Input System mới
using System;

[RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(PathBlock))]
public class DraggableBlock : MonoBehaviour
{
    private Vector3 startPos;
    private bool isPlaced = false;
    private Cell closestCell;

    // Thêm biến để theo dõi trạng thái đang kéo
    private bool isDragging = false;
    private Camera mainCamera;

    // ✅ THÊM 2 BIẾN NÀY ĐỂ XỬ LÝ LỚP ẢNH (TRÁNH BỊ ĐAN XEN)
    private SpriteRenderer spriteRenderer;
    private int originalSortingOrder;

    public static event Action<GameObject> OnBlockPlaced;
    public static event Action<GameObject> OnBlockPickedUp;
    public static event Action<GameObject> OnBlockPlaceFailed;

    void Start()
    {
        mainCamera = Camera.main;

        // ✅ LẤY COMPONENT ẢNH VÀ LƯU THỨ TỰ BÌNH THƯỜNG CỦA NÓ
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            originalSortingOrder = spriteRenderer.sortingOrder;
        }
    }

    void Update()
    {
        // Nếu đã đặt xuống rồi thì bỏ qua
        if (isPlaced) return;
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract)
        {
            if (isDragging)
            {
                isDragging = false;
                transform.position = startPos;
                if (spriteRenderer != null) spriteRenderer.sortingOrder = originalSortingOrder;
            }
            return;
        }
        if (!isDragging && ((UpgradeBooster.Instance != null && UpgradeBooster.Instance.isActive)
            || (SwapBooster.Instance != null && SwapBooster.Instance.isActive)
            || (RotateBooster.Instance != null && RotateBooster.Instance.isActive))) return;

        // Đảm bảo có thiết bị trỏ (chuột hoặc cảm ứng)
        if (Pointer.current == null) return;

        // Lấy thông tin trạng thái của chuột/cảm ứng
        bool wasPressedThisFrame = Pointer.current.press.wasPressedThisFrame; // Vừa click xuống
        bool isPressed = Pointer.current.press.isPressed;                     // Đang giữ chuột
        bool wasReleasedThisFrame = Pointer.current.press.wasReleasedThisFrame; // Vừa nhả chuột

        Vector2 pointerPos = Pointer.current.position.ReadValue();

        // Tương đương OnMouseDown
        if (wasPressedThisFrame)
        {
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(pointerPos);
            // Bắn tia Raycast để xem có click trúng Block này không
            RaycastHit2D hit = Physics2D.Raycast(worldPos, Vector2.zero);

            if (hit.collider != null && hit.collider.gameObject == this.gameObject)
            {
                isDragging = true;
                startPos = transform.position;

                Vector3 popUpPos = transform.position;
                popUpPos.z = -5f; // ✅ SỬA THÀNH -5f CHO NỔI HẲN LÊN
                transform.position = popUpPos;

                // ✅ ÉP TẤM ẢNH ĐƯỢC VẼ TRÊN CÙNG KHI CẦM LÊN
                if (spriteRenderer != null) spriteRenderer.sortingOrder = 999;

                OnBlockPickedUp?.Invoke(this.gameObject);
            }
        }

        // Tương đương OnMouseDrag
        if (isDragging && isPressed)
        {
            Vector3 worldPos = mainCamera.ScreenToWorldPoint(pointerPos);
            worldPos.z = -5f; // ✅ SỬA LẠI TỪ -1f THÀNH -5f (Lỗi của bạn nằm ở dòng này)
            transform.position = worldPos;
        }

        // Tương đương OnMouseUp
        if (isDragging && wasReleasedThisFrame)
        {
            isDragging = false;

            // ✅ TRẢ LẠI THỨ TỰ VẼ BÌNH THƯỜNG KHI THẢ TAY RA
            if (spriteRenderer != null) spriteRenderer.sortingOrder = originalSortingOrder;

            HandleDrop();
        }
    }

    // Tách phần logic thả khối ra một hàm riêng cho gọn
    private void HandleDrop()
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract)
        {
            transform.position = startPos;
            OnBlockPlaceFailed?.Invoke(gameObject);
            return;
        }
        GetComponent<BoxCollider2D>().enabled = false;

        Vector2 dropPos = transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(dropPos, 0.4f); // Có thể tăng nhẹ bán kính dò lên 0.4f

        Cell closestCellTemp = null;
        float minDistance = float.MaxValue;

        // 1. Tìm ô TÂM ĐIỂM gần nhất (BẤT KỂ đã có đồ hay chưa)
        foreach (Collider2D hit in hits)
        {
            Cell cell = hit.GetComponent<Cell>();
            if (cell != null)
            {
                float distance = Vector2.Distance(dropPos, cell.transform.position);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    closestCellTemp = cell;
                }
            }
        }

        GetComponent<BoxCollider2D>().enabled = true;

        // 2. Kiểm tra xem ô đó có hợp lệ để đặt không
        if (closestCellTemp != null)
        {
            // ✅ CHỈ THÊM ĐIỀU KIỆN IsPlacementValid VÀO DÒNG NÀY (Không sửa logic cũ)
            if (closestCellTemp.CanPlaceBlock && IsPlacementValid(GetComponent<PathBlock>(), closestCellTemp))
            {
                // Hợp lệ -> Hít vào và phát tiếng đặt khối
                SetPlaced(closestCellTemp);
                OnBlockPlaced?.Invoke(this.gameObject);
            }
            else
            {
                // Bị trùng! -> Bay về vị trí cũ và phát tiếng lỗi
                transform.position = startPos;
                OnBlockPlaceFailed?.Invoke(this.gameObject);
            }
        }
        else
        {
            // Thả ra ngoài không khí -> Bay về chỗ cũ và phát tiếng lỗi
            transform.position = startPos;
            OnBlockPlaceFailed?.Invoke(this.gameObject);
        }
    }

    public void SetPlaced(Cell cell)
    {
        if (cell == null || cell.isObstacle)
        {
            Debug.LogWarning("Khong the dat manh vao vat can.");
            return;
        }
        closestCell = cell;
        transform.position = cell.transform.position;
        transform.SetParent(cell.transform);
        transform.localScale = new Vector3(0.99f, 0.99f, 1f);

        // ✅ SET Z = -1
        Vector3 pos = transform.localPosition;
        pos.z = -1f;
        transform.localPosition = pos;

        cell.placedBlock = GetComponent<PathBlock>();
        isPlaced = true;
        
    }


    public bool IsPlaced => isPlaced;
    public Cell GetPlacedCell => closestCell;

    // ✅ HÀM KIỂM TRA LUẬT ĐƯỢC THÊM MỚI VÀO ĐÂY (Dùng đúng tên biến connectUp, connectDown...)
    // Đã xóa bỏ dòng gây lỗi isStartCell / isEndCell
    public static bool IsPlacementValid(PathBlock myPath, Cell targetCell)
    {
        if (myPath == null || targetCell == null || !targetCell.CanPlaceBlock) return false;
        // ✅ ĐẶC QUYỀN CHO START VÀ END: Nếu có tích Start hoặc End -> Bỏ qua mọi luật lệ, cho phép đặt luôn!
        if (myPath.isStart || myPath.isEnd)
        {
            return true;
        }

        Cell top = WinManager.GetCellAt(targetCell.gridX, targetCell.gridY + 1);
        Cell bottom = WinManager.GetCellAt(targetCell.gridX, targetCell.gridY - 1);
        Cell left = WinManager.GetCellAt(targetCell.gridX - 1, targetCell.gridY);
        Cell right = WinManager.GetCellAt(targetCell.gridX + 1, targetCell.gridY);

        PathBlock GetNeighborPath(Cell neighbor)
        {
            if (neighbor == null || neighbor.isObstacle) return null;
            if (neighbor.placedBlock != null) return neighbor.placedBlock; 
            return null;
        }

        PathBlock topPath = GetNeighborPath(top);
        PathBlock bottomPath = GetNeighborPath(bottom);
        PathBlock leftPath = GetNeighborPath(left);
        PathBlock rightPath = GetNeighborPath(right);

        // NGUYÊN TẮC NỐI ỐNG CHO CÁC ĐƯỜNG ĐI BÌNH THƯỜNG
        if (topPath != null && myPath.connectUp && topPath.connectDown) return true;
        if (bottomPath != null && myPath.connectDown && bottomPath.connectUp) return true;
        if (leftPath != null && myPath.connectLeft && leftPath.connectRight) return true;
        if (rightPath != null && myPath.connectRight && rightPath.connectLeft) return true;

        return false;
    }
}