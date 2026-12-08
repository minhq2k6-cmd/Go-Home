using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SwapBooster : MonoBehaviour
{
    public static SwapBooster Instance;
    public static event System.Action OnSwapStarted;

    [Header("Trạng thái")]
    public bool isActive;

    [Header("Swap button appearance")]
    [SerializeField] private Image swapButtonImage;
    [SerializeField, Range(0.5f, 1f)] private float selectedBrightness = 0.78f;

    [Header("Swap animation")]
    [SerializeField, Min(0.05f)] private float swapDuration = 0.32f;
    [SerializeField, Min(0f)] private float liftHeight = 0.16f;
    [SerializeField, Min(0f)] private float crossingOffset = 0.24f;

    private DraggableBlock firstSelectedBlock;
    private Color firstSelectedColor;
    private Color normalButtonColor;
    private int activatedFrame;

    private Coroutine swapRoutine;
    private SpriteRenderer firstOriginal;
    private SpriteRenderer secondOriginal;
    private SpriteRenderer firstPreview;
    private SpriteRenderer secondPreview;
    private bool firstWasHidden;
    private bool secondWasHidden;

    private void Awake()
    {
        Instance = this;
        if (swapButtonImage != null) normalButtonColor = swapButtonImage.color;
        RefreshButtonAppearance();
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
        if (swapRoutine != null) return;

        if (isActive)
        {
            CancelBooster();
            return;
        }

        if (!BoosterInventory.CanActivate(BoosterType.Swap)) return;

        if (UpgradeBooster.Instance != null) UpgradeBooster.Instance.CancelBooster();
        if (RotateBooster.Instance != null) RotateBooster.Instance.CancelBooster();

        isActive = true;
        activatedFrame = Time.frameCount;
        ResetSelection();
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

        if (swapRoutine != null) return;

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            HandleClick();
        }
    }

    private void HandleClick()
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;

        Vector2 mousePosition = mainCamera.ScreenToWorldPoint(
            Mouse.current.position.ReadValue()
        );
        RaycastHit2D hit = Physics2D.Raycast(mousePosition, Vector2.zero);
        if (hit.collider == null) return;

        DraggableBlock clickedBlock = hit.collider.GetComponent<DraggableBlock>();
        if (clickedBlock == null || !clickedBlock.IsPlaced) return;

        PathBlock path = clickedBlock.GetComponent<PathBlock>();
        if (!CanSwapBlock(clickedBlock, clickedBlock.GetPlacedCell, path)) return;

        if (firstSelectedBlock == null)
        {
            firstSelectedBlock = clickedBlock;
            SpriteRenderer sprite = clickedBlock.GetComponent<SpriteRenderer>();
            firstSelectedColor = sprite.color;
            sprite.color = Color.gray;
            return;
        }

        if (clickedBlock == firstSelectedBlock)
        {
            ResetSelection();
            return;
        }

        ExecuteSwap(firstSelectedBlock, clickedBlock);
    }

    private static bool CanSwapBlock(DraggableBlock block, Cell cell, PathBlock path)
    {
        return block != null && block.IsPlaced && cell != null &&
            block.GetPlacedCell == cell && !cell.isObstacle &&
            path != null && cell.placedBlock == path && !path.isStart && !path.isEnd;
    }

    private void ExecuteSwap(DraggableBlock block1, DraggableBlock block2)
    {
        Cell cell1 = block1.GetPlacedCell;
        Cell cell2 = block2.GetPlacedCell;
        PathBlock path1 = block1.GetComponent<PathBlock>();
        PathBlock path2 = block2.GetComponent<PathBlock>();

        if (cell1 == cell2 || !CanSwapBlock(block1, cell1, path1) ||
            !CanSwapBlock(block2, cell2, path2))
        {
            CancelBooster();
            return;
        }

        ResetSelection();

        firstOriginal = block1.GetComponent<SpriteRenderer>();
        secondOriginal = block2.GetComponent<SpriteRenderer>();

        firstPreview = CreatePreview(firstOriginal);
        secondPreview = CreatePreview(secondOriginal);

        firstWasHidden = firstOriginal.forceRenderingOff;
        secondWasHidden = secondOriginal.forceRenderingOff;
        firstOriginal.forceRenderingOff = true;
        secondOriginal.forceRenderingOff = true;

        swapRoutine = StartCoroutine(AnimateSwap(block1, block2, cell1, cell2, path1, path2));
        OnSwapStarted?.Invoke();
    }

    private IEnumerator AnimateSwap(
        DraggableBlock block1,
        DraggableBlock block2,
        Cell cell1,
        Cell cell2,
        PathBlock path1,
        PathBlock path2)
    {
        Vector3 start1 = firstPreview.transform.position;
        Vector3 start2 = secondPreview.transform.position;

        Vector2 direction = (Vector2)(start2 - start1);
        Vector2 perpendicular = Vector2.Perpendicular(direction).normalized;
        Vector3 sideOffset = new Vector3(perpendicular.x, perpendicular.y, 0f) * crossingOffset;
        Vector3 liftOffset = Vector3.up * liftHeight;

        float duration = Mathf.Max(0.05f, swapDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            yield return null;

            if (!CanFinishSwap(block1, block2, cell1, cell2, path1, path2))
            {
                AbortAnimation();
                yield break;
            }

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);

            // Một phần tư để nhấc, một nửa để đổi chỗ, phần còn lại để hạ.
            float travel = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.75f, progress));
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(
                Mathf.Min(progress, 1f - progress) * 4f
            ));

            Vector3 arc = sideOffset * Mathf.Sin(travel * Mathf.PI);
            Vector3 raised = liftOffset * lift;

            firstPreview.transform.position = Vector3.Lerp(start1, start2, travel) + raised + arc;
            secondPreview.transform.position = Vector3.Lerp(start2, start1, travel) + raised - arc;
        }

        swapRoutine = null;

        if (!BoosterInventory.TryConsume(BoosterType.Swap))
        {
            CancelBooster();
            yield break;
        }

        block1.SetPlaced(cell2);
        block2.SetPlaced(cell1);

        CancelBooster();

        if (WinManager.Instance != null)
        {
            WinManager.Instance.TriggerGameStateCheck(block1.gameObject);
        }
    }

    private static bool CanFinishSwap(
        DraggableBlock block1,
        DraggableBlock block2,
        Cell cell1,
        Cell cell2,
        PathBlock path1,
        PathBlock path2)
    {
        GameTimer timer = GameTimer.Instance;
        return (timer == null || timer.CanInteract) &&
            CanSwapBlock(block1, cell1, path1) &&
            CanSwapBlock(block2, cell2, path2);
    }

    private static SpriteRenderer CreatePreview(SpriteRenderer original)
    {
        GameObject preview = new GameObject("Swap preview");
        preview.layer = original.gameObject.layer;
        preview.transform.SetPositionAndRotation(original.transform.position, original.transform.rotation);
        preview.transform.localScale = original.transform.lossyScale;

        SpriteRenderer sprite = preview.AddComponent<SpriteRenderer>();
        sprite.sprite = original.sprite;
        sprite.color = original.color;
        sprite.flipX = original.flipX;
        sprite.flipY = original.flipY;
        sprite.sharedMaterial = original.sharedMaterial;
        sprite.sortingLayerID = original.sortingLayerID;
        sprite.sortingOrder = Mathf.Max(999, original.sortingOrder + 1);
        return sprite;
    }

    private void AbortAnimation()
    {
        swapRoutine = null;
        CancelBooster();
    }

    public void CancelBooster()
    {
        if (swapRoutine != null)
        {
            StopCoroutine(swapRoutine);
            swapRoutine = null;
        }

        if (firstOriginal != null) firstOriginal.forceRenderingOff = firstWasHidden;
        if (secondOriginal != null) secondOriginal.forceRenderingOff = secondWasHidden;

        if (firstPreview != null)
        {
            firstPreview.enabled = false;
            Destroy(firstPreview.gameObject);
        }

        if (secondPreview != null)
        {
            secondPreview.enabled = false;
            Destroy(secondPreview.gameObject);
        }

        firstOriginal = null;
        secondOriginal = null;
        firstPreview = null;
        secondPreview = null;

        isActive = false;
        ResetSelection();
        RefreshButtonAppearance();
    }

    private void ResetSelection()
    {
        if (firstSelectedBlock == null) return;

        firstSelectedBlock.GetComponent<SpriteRenderer>().color = firstSelectedColor;
        firstSelectedBlock = null;
    }

    private void RefreshButtonAppearance()
    {
        if (swapButtonImage == null) return;

        Color color = normalButtonColor;
        if (isActive)
        {
            color.r *= selectedBrightness;
            color.g *= selectedBrightness;
            color.b *= selectedBrightness;
        }

        swapButtonImage.color = color;
    }
}