using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class RotateBooster : MonoBehaviour
{
    public static RotateBooster Instance;
    public static event System.Action OnRotateStarted;

    [HideInInspector] public bool isActive;

    [Header("Rotate button appearance")]
    [SerializeField] private Image rotateButtonImage;
    [SerializeField, Range(0.5f, 1f)] private float selectedBrightness = 0.78f;

    [Header("Rotate animation")]
    [SerializeField, Min(0f)] private float liftHeight = 0.16f;
    [SerializeField, Min(0.05f)] private float rotateDuration = 0.30f;

    private Color normalButtonColor;
    private Camera mainCamera;
    private int activatedFrame;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    private Coroutine rotateRoutine;
    private Transform animatedTile;
    private SpriteRenderer animatedSprite;
    private Vector3 originalPosition;
    private Quaternion originalRotation;
    private int originalSortingOrder;

    private void Awake()
    {
        Instance = this;
        if (rotateButtonImage != null) normalButtonColor = rotateButtonImage.color;
        RefreshButtonAppearance();
        mainCamera = Camera.main;
    }

    private void OnDisable()
    {
        CancelBooster();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void ActivateBooster()
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return;
        if (rotateRoutine != null) return;

        if (isActive)
        {
            CancelBooster();
            return;
        }

        if (!BoosterInventory.CanActivate(BoosterType.Rotate)) return;

        if (SwapBooster.Instance != null) SwapBooster.Instance.CancelBooster();
        if (UpgradeBooster.Instance != null) UpgradeBooster.Instance.CancelBooster();

        isActive = true;
        activatedFrame = Time.frameCount;
        RefreshButtonAppearance();
    }

    public void CancelBooster()
    {
        if (rotateRoutine != null)
        {
            StopCoroutine(rotateRoutine);
            rotateRoutine = null;
        }

        RestoreTileVisual();
        isActive = false;
        RefreshButtonAppearance();
    }

    private void Update()
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return;
        if (!isActive || Time.frameCount == activatedFrame) return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelBooster();
            return;
        }

        if (rotateRoutine != null) return;

        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return;

        Vector2 position = pointer.position.ReadValue();

        if (EventSystem.current != null)
        {
            uiHits.Clear();
            var data = new PointerEventData(EventSystem.current) { position = position };
            EventSystem.current.RaycastAll(data, uiHits);
            if (uiHits.Count > 0) return;
        }

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        Vector2 worldPosition = mainCamera.ScreenToWorldPoint(position);
        RaycastHit2D hit = Physics2D.Raycast(worldPosition, Vector2.zero);
        if (hit.collider == null) return;

        StartRotateAnimation(hit.collider.GetComponent<DraggableBlock>());
    }

    private void StartRotateAnimation(DraggableBlock block)
    {
        if (GetRotatablePath(block) == null) return;

        if (BoosterInventory.GetCount(BoosterType.Rotate) <= 0)
        {
            CancelBooster();
            return;
        }

        animatedTile = block.transform;
        animatedSprite = block.GetComponent<SpriteRenderer>();
        originalPosition = animatedTile.localPosition;
        originalRotation = animatedTile.localRotation;
        originalSortingOrder = animatedSprite.sortingOrder;
        animatedSprite.sortingOrder = Mathf.Max(999, originalSortingOrder + 1);

        rotateRoutine = StartCoroutine(AnimateRotate(block));
    }

    private IEnumerator AnimateRotate(DraggableBlock block)
    {
        float duration = Mathf.Max(0.05f, rotateDuration);
        float elapsed = 0f;
        bool rotationSoundPlayed = false;

        while (elapsed < duration)
        {
            yield return null;

            if (GetRotatablePath(block) == null ||
                (GameTimer.Instance != null && !GameTimer.Instance.CanInteract))
            {
                rotateRoutine = null;
                CancelBooster();
                yield break;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);

            float lift = Mathf.SmoothStep(
                0f, 1f, Mathf.InverseLerp(0f, 0.25f, progress));

            float turn = Mathf.SmoothStep(
                0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, progress));

            float lower = Mathf.SmoothStep(
                0f, 1f, Mathf.InverseLerp(0.75f, 1f, progress));

            animatedTile.localPosition = originalPosition +
                Vector3.up * (liftHeight * (lift - lower));

            animatedTile.localRotation = originalRotation *
                Quaternion.Euler(0f, 0f, -90f * turn);

            // Chỉ phát một lần khi mảnh bắt đầu xoay.
            if (!rotationSoundPlayed && turn > 0f)
            {
                rotationSoundPlayed = true;
                OnRotateStarted?.Invoke();
            }
        }

        // Khôi phục góc gốc trước khi áp dụng lượt xoay thật trong cùng frame.
        rotateRoutine = null;
        RestoreTileVisual();

        if (!TryRotate(block))
        {
            CancelBooster();
            yield break;
        }

        if (WinManager.Instance != null)
        {
            WinManager.Instance.TriggerGameStateCheck(block.gameObject);
        }
    }

    public bool TryRotate(DraggableBlock block)
    {
        if (rotateRoutine != null) return false;
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return false;

        PathBlock path = GetRotatablePath(block);
        if (path == null) return false;

        if (!BoosterInventory.TryConsume(BoosterType.Rotate))
        {
            CancelBooster();
            return false;
        }

        RotatePortsClockwise(path);
        block.transform.Rotate(0f, 0f, -90f, Space.Self);
        CancelBooster();

        return true;
    }

    private static PathBlock GetRotatablePath(DraggableBlock block)
    {
        if (block == null || !block.IsPlaced) return null;

        Cell cell = block.GetPlacedCell;
        PathBlock path = block.GetComponent<PathBlock>();

        if (cell == null || cell.isObstacle || path == null ||
            cell.placedBlock != path || path.isStart || path.isEnd)
        {
            return null;
        }

        if (path.connectUp && path.connectDown && path.connectLeft && path.connectRight)
        {
            return null;
        }

        return path;
    }

    public static void RotatePortsClockwise(PathBlock path)
    {
        bool up = path.connectUp;
        bool right = path.connectRight;
        bool down = path.connectDown;
        bool left = path.connectLeft;

        path.connectRight = up;
        path.connectDown = right;
        path.connectLeft = down;
        path.connectUp = left;
    }

    private void RestoreTileVisual()
    {
        if (animatedTile != null)
        {
            animatedTile.localPosition = originalPosition;
            animatedTile.localRotation = originalRotation;
        }

        if (animatedSprite != null)
        {
            animatedSprite.sortingOrder = originalSortingOrder;
        }

        animatedTile = null;
        animatedSprite = null;
    }

    private void RefreshButtonAppearance()
    {
        if (rotateButtonImage == null) return;

        Color color = normalButtonColor;
        if (isActive)
        {
            color.r *= selectedBrightness;
            color.g *= selectedBrightness;
            color.b *= selectedBrightness;
        }

        rotateButtonImage.color = color;
    }
}