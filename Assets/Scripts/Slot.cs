using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// One inventory slot. Holds at most one InventoryItem icon and accepts
/// icons dropped onto it, swapping items when the slot is already occupied.
/// </summary>
public class Slot : MonoBehaviour, IDropHandler
{
    [Tooltip("The InventoryItem icon currently stored in this slot (null when empty).")]
    public GameObject currentItem;

    public void OnDrop(PointerEventData eventData)
    {
        GameObject dropped = eventData.pointerDrag;
        if (dropped == null || dropped == currentItem)
        {
            return;
        }

        InventoryItem item = dropped.GetComponent<InventoryItem>();
        if (item == null)
        {
            return;
        }

        Slot oldSlot = item.parentAfterDrag != null ? item.parentAfterDrag.GetComponent<Slot>() : null;

        if (currentItem != null)
        {
            // Occupied: swap by sending our current item back to the slot the
            // dragged item came from.
            if (oldSlot == null)
            {
                return;
            }

            currentItem.transform.SetParent(oldSlot.transform);
            ((RectTransform)currentItem.transform).anchoredPosition = Vector2.zero;
            oldSlot.currentItem = currentItem;
        }
        else if (oldSlot != null)
        {
            oldSlot.currentItem = null;
        }

        currentItem = dropped;
        item.parentAfterDrag = transform;
    }
}
