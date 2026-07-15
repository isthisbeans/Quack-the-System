using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Carries the inventory's items from one scene to the next, so what the player has
/// picked up (and what they had equipped) survives finishing a level.
///
/// The stash works like a checkpoint. <see cref="Capture"/> — called by the exit door
/// right before loading the next scene — detaches every stored Item, marks it
/// DontDestroyOnLoad and keeps it as the snapshot of what the player walked in with.
/// On every scene load <see cref="RestoreInto"/> spawns CLONES of the snapshot into
/// that scene's inventory, re-equipping whatever was in the player's hand; the
/// originals stay in the stash untouched. Dying and retrying reloads the scene and
/// simply restores the same snapshot again — items from previous levels aren't lost,
/// only what was picked up during the failed attempt. The snapshot is replaced the
/// next time an exit door captures, and destroyed by <see cref="Clear"/>.
/// </summary>
public static class InventoryCarryOver
{
    private struct StashedItem
    {
        public Item item;
        public bool equipped;
    }

    private static readonly List<StashedItem> stash = new List<StashedItem>();

    // The inventory most recently restored into. RestoreInto is called twice per
    // scene (from InventoryManager and PlayerItemHandler, whichever Start runs
    // first) and cloning the snapshot twice would duplicate every item.
    private static InventoryManager lastRestoredInto;

    /// <summary>True while snapshot items are waiting to be restored into a scene.</summary>
    public static bool HasCarriedItems => stash.Count > 0;

    /// <summary>
    /// Call right before loading the next scene. Replaces the snapshot with what the
    /// inventory holds right now, keeping those GameObjects alive across scene loads.
    /// </summary>
    public static void Capture()
    {
        InventoryManager inventory =
            Object.FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            return;
        }

        DestroyStash();

        foreach (InventoryItem icon in inventory.GetStoredIcons())
        {
            Item item = icon.sourceItem;
            if (item == null)
            {
                continue;
            }

            bool equipped = inventory.IsEquipped(icon);

            // Hidden and non-functional while stashed; also detached from the
            // player's hand, which is about to be destroyed with the scene.
            item.Unequip();
            item.transform.SetParent(null);
            Object.DontDestroyOnLoad(item.gameObject);

            stash.Add(new StashedItem { item = item, equipped = equipped });
        }
    }

    /// <summary>
    /// Clones every snapshot item into the given inventory and re-equips the one the
    /// player was holding. The snapshot itself is kept, so a death-retry can restore
    /// the same items again. Only the first call per scene does anything.
    /// </summary>
    public static void RestoreInto(InventoryManager inventory)
    {
        if (inventory == null || stash.Count == 0 ||
            ReferenceEquals(inventory, lastRestoredInto))
        {
            return;
        }

        lastRestoredInto = inventory;

        foreach (StashedItem stashed in stash)
        {
            if (stashed.item == null)
            {
                continue;
            }

            Item clone = Object.Instantiate(stashed.item);
            clone.name = stashed.item.name;

            // Activate while still detached so Awake runs now, capturing "no holder"
            // — deferred to the first Equip it would run inside the player's hand,
            // clobbering the pose and disabling the behaviours Equip just enabled.
            clone.gameObject.SetActive(true);
            clone.AdoptHeldPose(stashed.item);

            InventoryItem icon = inventory.RestoreItem(clone);
            if (icon == null)
            {
                // No free slot — don't leave the clone lying in the world.
                Object.Destroy(clone.gameObject);
                continue;
            }

            if (stashed.equipped)
            {
                inventory.EquipReplacing(icon);
            }
        }
    }

    /// <summary>
    /// Destroys the snapshot. Call when starting a fresh game so a previous run's
    /// inventory doesn't leak into it.
    /// </summary>
    public static void Clear()
    {
        DestroyStash();
    }

    private static void DestroyStash()
    {
        foreach (StashedItem stashed in stash)
        {
            if (stashed.item != null)
            {
                Object.Destroy(stashed.item.gameObject);
            }
        }

        stash.Clear();
    }
}
