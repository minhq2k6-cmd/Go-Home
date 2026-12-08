using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections.Generic;
using System.Collections;

public class UpgradeBooster : MonoBehaviour
{
    public static UpgradeBooster Instance;
    public static event System.Action<GameObject> OnUpgradeStarted;
    public GameObject crossroadPrefab;
    [Min(0f)] public float visualDelaySeconds = .2f;
    private bool upgradePending;
    [HideInInspector] public bool isActive;
    [Header("Upgrade button appearance")]
    [SerializeField] private Image upgradeButtonImage;
    [SerializeField, Range(0.5f, 1f)] private float selectedBrightness = 0.78f;
    private Color normalButtonColor;

    private void RefreshButtonAppearance()
    {
        if (upgradeButtonImage == null) return;
        Color color = normalButtonColor;
        if (isActive)
        {
            color.r *= selectedBrightness;
            color.g *= selectedBrightness;
            color.b *= selectedBrightness;
        }
        upgradeButtonImage.color = color;
    }

    private Camera mainCamera;
    private int activatedFrame;
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    void Awake()
    {
        Instance = this;
        if (upgradeButtonImage != null) normalButtonColor = upgradeButtonImage.color;
        RefreshButtonAppearance();
        mainCamera = Camera.main;
    }

    void OnDisable() { StopAllCoroutines(); upgradePending = false; CancelBooster(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    // Connect only the separate Upgrade button to this method.
    public void ActivateBooster()
    {
        if (upgradePending) return;
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return;
        if (isActive) { CancelBooster(); return; }
        if (!BoosterInventory.CanActivate(BoosterType.Upgrade)) return;
        if (!HasValidPrefab())
        {
            Debug.LogWarning("Upgrade: chua gan prefab nga tu hop le.");
            return;
        }
        if (SwapBooster.Instance != null) SwapBooster.Instance.CancelBooster();
        if (RotateBooster.Instance != null) RotateBooster.Instance.CancelBooster();
        isActive = true;
        RefreshButtonAppearance();
        activatedFrame = Time.frameCount;
        Debug.Log("Upgrade: chon mot manh da dat. Bam lai nut Upgrade de huy.");
    }

    public void CancelBooster()
    {
        isActive = false;
        RefreshButtonAppearance();
    }

    void Update()
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return;
        if (!isActive || Time.frameCount == activatedFrame) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelBooster();
            return;
        }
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
        DraggableBlock block = hit.collider.GetComponent<DraggableBlock>();
        TryUpgrade(block);
    }

    private static bool IsCrossroad(PathBlock path)
    {
        return path != null && path.connectUp && path.connectDown && path.connectLeft && path.connectRight;
    }

    private bool HasValidPrefab()
    {
        if (crossroadPrefab == null) return false;
        PathBlock path = crossroadPrefab.GetComponent<PathBlock>();
        SpriteRenderer image = crossroadPrefab.GetComponent<SpriteRenderer>();
        return path != null && !path.isStart && !path.isEnd && IsCrossroad(path)
            && image != null && image.sprite != null;
    }

    private bool CanUpgrade(DraggableBlock block)
    {
        if (GameTimer.Instance != null && !GameTimer.Instance.CanInteract) return false;
        if (block == null || !block.IsPlaced) return false;
        Cell cell = block.GetPlacedCell;
        PathBlock path = block.GetComponent<PathBlock>();
        SpriteRenderer image = block.GetComponent<SpriteRenderer>();
        return cell != null && !cell.isObstacle && path != null && cell.placedBlock == path && image != null
            && !path.isStart && !path.isEnd && !IsCrossroad(path) && HasValidPrefab();
    }

    // Play feedback immediately, then commit the tile after the short visual delay.
    public bool TryUpgrade(DraggableBlock block)
    {
        if (upgradePending || !CanUpgrade(block) || BoosterInventory.GetCount(BoosterType.Upgrade) <= 0) return false;
        upgradePending = true;
        CancelBooster();
        OnUpgradeStarted?.Invoke(block.gameObject);
        StartCoroutine(UpgradeAfterDelay(block));
        return true;
    }
    private IEnumerator UpgradeAfterDelay(DraggableBlock block)
    {
        if (visualDelaySeconds > 0f) yield return new WaitForSeconds(visualDelaySeconds);
        // The selected tile may have moved or the game may have ended while waiting.
        if (CanUpgrade(block) && BoosterInventory.TryConsume(BoosterType.Upgrade))
        {
            var image = block.GetComponent<SpriteRenderer>();
            var path = block.GetComponent<PathBlock>();
            var source = crossroadPrefab.GetComponent<SpriteRenderer>();
            image.sprite = source.sprite;
            image.flipX = source.flipX;
            image.flipY = source.flipY;
            block.transform.localRotation = crossroadPrefab.transform.localRotation;
            path.connectUp = path.connectDown = path.connectLeft = path.connectRight = true;
            if (WinManager.Instance != null) WinManager.Instance.TriggerGameStateCheck(block.gameObject);
            Debug.Log("Upgrade: da doi manh thanh nga tu.");
        }
        upgradePending = false;
    }
}
