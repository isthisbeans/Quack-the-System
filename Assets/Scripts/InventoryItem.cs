using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The draggable icon that represents an item inside an inventory slot.
/// Lives as a child of a Slot and can be dragged between slots with the mouse.
/// Dragging it onto empty space (outside the UI) drops the item into the world.
/// </summary>
public class InventoryItem : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
{
    [Tooltip("Name of the item this icon represents.")]
    public string itemName;

    [Tooltip("Image that displays the item's icon. Defaults to the Image on this object.")]
    [SerializeField] private Image image;

    /// <summary>The world item this icon represents.</summary>
    [HideInInspector] public Item sourceItem;

    /// <summary>The slot transform this icon should return to when a drag ends.</summary>
    [HideInInspector] public Transform parentAfterDrag;

    private Canvas canvas;
    private InventoryManager inventoryManager;
    private SlotContextMenu contextMenu;

    private void Awake()
    {
        if (image == null)
        {
            image = GetComponent<Image>();
        }

        canvas = GetComponentInParent<Canvas>();
        inventoryManager = GetComponentInParent<InventoryManager>();
    }

    /// <summary>Fills in this icon from a world item's data.</summary>
    public void SetItem(Item item)
    {
        sourceItem = item;
        itemName = item.itemName;

        if (image == null)
        {
            image = GetComponent<Image>();
        }

        image.sprite = item.icon;
        image.preserveAspect = true;
    }

    /// <summary>Right-clicking the icon opens the equip/unequip popup.</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right)
        {
            return;
        }

        if (contextMenu == null)
        {
            contextMenu = FindFirstObjectByType<SlotContextMenu>(FindObjectsInactive.Include);
        }

        if (contextMenu != null)
        {
            contextMenu.Show(this, eventData.position);
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        // Re-find the canvas in case this icon was spawned before it was parented.
        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }

        // Remember our slot, then move to the canvas root so the icon draws on
        // top of everything and slots underneath can receive the drop.
        parentAfterDrag = transform.parent;
        transform.SetParent(canvas != null ? canvas.transform : transform.root);
        transform.SetAsLastSibling();
        image.raycastTarget = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        // Convert the cursor position into the canvas' space so this works for
        // both Screen Space - Overlay and Screen Space - Camera canvases.
        RectTransform parentRect = transform.parent as RectTransform;
        if (parentRect != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(
                parentRect, eventData.position, eventData.pressEventCamera, out Vector3 worldPoint))
        {
            transform.position = worldPoint;
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        image.raycastTarget = true;

        // Released over empty space (no UI under the cursor) -> drop the item
        // into the world next to the player.
        if (eventData.pointerCurrentRaycast.gameObject == null
            && inventoryManager != null && sourceItem != null)
        {
            inventoryManager.DropItem(this);
            return;
        }

        // parentAfterDrag is updated by Slot.OnDrop if we landed on a new slot;
        // otherwise this snaps us back to where we came from.
        transform.SetParent(parentAfterDrag);
        RectTransform rectTransform = (RectTransform)transform;
        rectTransform.anchoredPosition = Vector2.zero;
    }
}
