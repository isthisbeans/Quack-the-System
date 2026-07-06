using UnityEngine;

/// <summary>
/// Manages the inventory UI. Attach this to the Inventory page object that
/// contains the Slot children. Spawns InventoryItem icons into the first
/// empty slot when items are added and drops items back into the world.
/// </summary>
public class InventoryManager : MonoBehaviour
{
    [Tooltip("Prefab of the draggable icon spawned inside a slot (must have an InventoryItem).")]
    [SerializeField] private GameObject itemIconPrefab;

    [Tooltip("Items already in the inventory when the game starts, e.g. the player's gun.")]
    [SerializeField] private Item[] startingItems;

    [Tooltip("Offset from the player where dropped items land.")]
    [SerializeField] private Vector2 dropOffset = new Vector2(1f, 0f);

    private Slot[] slots;
    private PlayerItemHandler player;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        foreach (Item item in startingItems)
        {
            if (item != null)
            {
                AddItem(item);
            }
        }
    }

    // Slots are collected lazily so AddItem works even if this object starts
    // inactive (Awake doesn't run until the menu page is first opened).
    private void EnsureInitialized()
    {
        if (slots == null)
        {
            // Include inactive so slots are found even while the menu page is closed.
            slots = GetComponentsInChildren<Slot>(true);
        }
    }

    /// <summary>
    /// Puts an item into the first empty slot.
    /// Returns false when the inventory is full or the item is already stored.
    /// </summary>
    public bool AddItem(Item item)
    {
        EnsureInitialized();

        if (item.InInventory)
        {
            return false;
        }

        foreach (Slot slot in slots)
        {
            if (slot.currentItem != null)
            {
                continue;
            }

            GameObject icon = Instantiate(itemIconPrefab, slot.transform);
            icon.GetComponent<InventoryItem>().SetItem(item);
            ((RectTransform)icon.transform).anchoredPosition = Vector2.zero;
            slot.currentItem = icon;
            item.PickUp();
            return true;
        }

        Debug.Log($"Inventory is full, could not add '{item.itemName}'.");
        return false;
    }

    /// <summary>Removes the icon from its slot and drops its item next to the player.</summary>
    public void DropItem(InventoryItem icon)
    {
        if (icon == null || icon.sourceItem == null)
        {
            return;
        }

        EnsureInitialized();

        foreach (Slot slot in slots)
        {
            if (slot.currentItem == icon.gameObject)
            {
                slot.currentItem = null;
                break;
            }
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerItemHandler>();
        }

        Vector3 dropPosition = player != null
            ? player.transform.position + (Vector3)dropOffset
            : icon.sourceItem.transform.position;

        icon.sourceItem.Drop(dropPosition);
        Destroy(icon.gameObject);
    }

    /// <summary>
    /// The icon the player should drop next: the held item (the gun in their
    /// hand) if there is one, otherwise the first stored item. Null when empty.
    /// </summary>
    public InventoryItem GetItemToDrop()
    {
        EnsureInitialized();

        InventoryItem first = null;
        foreach (Slot slot in slots)
        {
            if (slot.currentItem == null)
            {
                continue;
            }

            InventoryItem icon = slot.currentItem.GetComponent<InventoryItem>();
            if (icon == null || icon.sourceItem == null)
            {
                continue;
            }

            if (icon.sourceItem.IsHeld)
            {
                return icon;
            }

            if (first == null)
            {
                first = icon;
            }
        }

        return first;
    }
}
