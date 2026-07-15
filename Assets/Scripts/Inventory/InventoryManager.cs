using System.Collections.Generic;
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

    [Tooltip("Where equipped items attach, e.g. the player's hand. Leave empty to attach to the player itself.")]
    [SerializeField] private Transform equipPoint;

    private Slot[] slots;
    private PlayerItemHandler player;
    private bool initialized;

    /// <summary>The icon of the currently equipped item (null when nothing is equipped).</summary>
    public InventoryItem EquippedIcon { get; private set; }

    /// <summary>True when some item is currently equipped.</summary>
    public bool HasEquippedItem => EquippedIcon != null;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        InitializeItems();
    }

    /// <summary>
    /// Restores the items carried over from the previous level, then adds this
    /// scene's starting items. Runs once — called from both this Start and
    /// <see cref="PlayerItemHandler"/>'s, because this object's own Start never
    /// runs while the menu page starts closed.
    /// </summary>
    public void InitializeItems()
    {
        if (initialized)
        {
            return;
        }
        initialized = true;

        // Items carried over from the previous level go back into their slots first,
        // re-equipping whatever the player was holding.
        InventoryCarryOver.RestoreInto(this);

        // The first starting item (e.g. the gun) begins equipped in the
        // player's hand; the rest are stored.
        foreach (Item item in startingItems)
        {
            if (item == null)
            {
                continue;
            }

            // The player already carried this item in from the previous level —
            // remove the scene's copy so it doesn't show up twice.
            if (HasStoredItemNamed(item.itemName))
            {
                Destroy(item.gameObject);
                continue;
            }

            InventoryItem icon = AddItem(item);
            if (icon != null && !HasEquippedItem)
            {
                TryEquip(icon);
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
    /// Puts an item into the first empty slot and returns its icon.
    /// Returns null when the inventory is full or the item is already stored.
    /// </summary>
    public InventoryItem AddItem(Item item)
    {
        EnsureInitialized();

        if (item.InInventory)
        {
            return null;
        }

        return PlaceInSlot(item);
    }

    /// <summary>
    /// Puts an item carried over from a previous scene back into a slot. Unlike
    /// <see cref="AddItem"/> this skips the InInventory guard — a carried item is
    /// still flagged as stored from before the scene change.
    /// </summary>
    public InventoryItem RestoreItem(Item item)
    {
        EnsureInitialized();

        return PlaceInSlot(item);
    }

    private InventoryItem PlaceInSlot(Item item)
    {
        foreach (Slot slot in slots)
        {
            if (slot.currentItem != null)
            {
                continue;
            }

            GameObject icon = Instantiate(itemIconPrefab, slot.transform);
            InventoryItem inventoryItem = icon.GetComponent<InventoryItem>();
            inventoryItem.SetItem(item);
            ((RectTransform)icon.transform).anchoredPosition = Vector2.zero;
            slot.currentItem = icon;
            item.PickUp();
            return inventoryItem;
        }

        Debug.Log($"Inventory is full, could not add '{item.itemName}'.");
        return null;
    }

    /// <summary>All item icons currently sitting in slots, in slot order.</summary>
    public List<InventoryItem> GetStoredIcons()
    {
        EnsureInitialized();

        var icons = new List<InventoryItem>();
        foreach (Slot slot in slots)
        {
            if (slot.currentItem == null)
            {
                continue;
            }

            InventoryItem icon = slot.currentItem.GetComponent<InventoryItem>();
            if (icon != null)
            {
                icons.Add(icon);
            }
        }
        return icons;
    }

    /// <summary>True when a stored item has this display name.</summary>
    private bool HasStoredItemNamed(string itemName)
    {
        foreach (InventoryItem icon in GetStoredIcons())
        {
            if (icon.itemName == itemName)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>True when this icon's item is the one currently equipped.</summary>
    public bool IsEquipped(InventoryItem icon)
    {
        return icon != null && EquippedIcon == icon;
    }

    /// <summary>
    /// Equips the item behind this icon. Fails (returns false) when a
    /// different item is already equipped — unequip that one first.
    /// </summary>
    public bool TryEquip(InventoryItem icon)
    {
        if (icon == null || icon.sourceItem == null)
        {
            return false;
        }

        if (HasEquippedItem && EquippedIcon != icon)
        {
            return false;
        }

        icon.sourceItem.Equip(GetEquipPoint());
        EquippedIcon = icon;
        return true;
    }

    /// <summary>
    /// Equips this icon, swapping out whatever is currently held first. Used when
    /// picking an item up so it goes straight into the player's hand.
    /// </summary>
    public void EquipReplacing(InventoryItem icon)
    {
        if (icon == null || icon.sourceItem == null)
        {
            return;
        }

        if (HasEquippedItem && EquippedIcon != icon)
        {
            Unequip(EquippedIcon);
        }

        TryEquip(icon);
    }

    // The transform equipped items attach to: the assigned equip point, or the
    // player itself when none is set.
    private Transform GetEquipPoint()
    {
        if (equipPoint != null)
        {
            return equipPoint;
        }

        if (player == null)
        {
            player = FindFirstObjectByType<PlayerItemHandler>();
        }

        return player != null ? player.transform : null;
    }

    /// <summary>Unequips this icon's item, putting it back into storage.</summary>
    public void Unequip(InventoryItem icon)
    {
        if (icon == null || EquippedIcon != icon)
        {
            return;
        }

        if (icon.sourceItem != null)
        {
            icon.sourceItem.Unequip();
        }

        EquippedIcon = null;
    }

    /// <summary>Removes the icon from its slot and drops its item next to the player.</summary>
    public void DropItem(InventoryItem icon)
    {
        if (icon == null || icon.sourceItem == null)
        {
            return;
        }

        EnsureInitialized();

        if (EquippedIcon == icon)
        {
            EquippedIcon = null;
        }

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
    /// Takes an item out of the inventory for good — no world drop, both the slot
    /// icon and the item's GameObject are destroyed. Used for consumed items, like
    /// a key the exit door keeps. Does nothing when the item isn't stored here.
    /// </summary>
    public void RemoveItem(Item item)
    {
        if (item == null)
        {
            return;
        }

        EnsureInitialized();

        foreach (Slot slot in slots)
        {
            if (slot.currentItem == null)
            {
                continue;
            }

            InventoryItem icon = slot.currentItem.GetComponent<InventoryItem>();
            if (icon == null || icon.sourceItem != item)
            {
                continue;
            }

            if (EquippedIcon == icon)
            {
                EquippedIcon = null;
            }

            slot.currentItem = null;
            Destroy(icon.gameObject);
            Destroy(item.gameObject);
            return;
        }
    }

    /// <summary>
    /// The icon the player should drop next: only the equipped item can be
    /// dropped. Null when nothing is equipped.
    /// </summary>
    public InventoryItem GetItemToDrop()
    {
        EnsureInitialized();

        return EquippedIcon;
    }
}
