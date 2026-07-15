using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player pick up items by walking into them and drop the current
/// item with the drop key. Attach to the Player (which needs its Rigidbody2D
/// and a Collider2D; items need a trigger Collider2D to be walked into).
/// </summary>
public class PlayerItemHandler : MonoBehaviour
{
    [Tooltip("The inventory items go into. Defaults to the first InventoryManager in the scene.")]
    [SerializeField] private InventoryManager inventory;

    [Tooltip("Key that drops the current item. Don't use Q — that's the dash.")]
    [SerializeField] private Key dropKey = Key.G;

    private void Awake()
    {
        if (inventory == null)
        {
            // Include inactive so the manager is found even while the menu is closed.
            inventory = FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
        }
    }

    private void Start()
    {
        // Items carried over from the previous level go back into the inventory as the
        // scene starts. The InventoryManager also does this in its own Start, but that
        // never runs while the menu page starts closed — so the always-active player
        // drives it too (only the first restore per scene does anything, so both
        // calling is harmless).
        InventoryCarryOver.RestoreInto(inventory);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current[dropKey].wasPressedThisFrame)
        {
            DropCurrentItem();
        }
    }

    // Stay (not Enter) so an item is still picked up when the player is
    // already standing on it when its pickup cooldown runs out.
    private void OnTriggerStay2D(Collider2D other)
    {
        Item item = other.GetComponent<Item>();
        if (item != null && item.CanBePickedUp && inventory != null)
        {
            // Auto-equip on pickup, swapping out whatever's currently held.
            InventoryItem icon = inventory.AddItem(item);
            if (icon != null)
            {
                inventory.EquipReplacing(icon);
            }
        }
    }

    /// <summary>Drops the held item (or the first stored item) next to the player.</summary>
    public void DropCurrentItem()
    {
        if (inventory == null)
        {
            return;
        }

        InventoryItem icon = inventory.GetItemToDrop();
        if (icon != null)
        {
            inventory.DropItem(icon);
        }
    }
}
