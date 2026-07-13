using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Carries the inventory's items from one scene to the next, so what the player has
/// picked up (and what they had equipped) survives finishing a level.
///
/// Everything in the inventory is a live scene object (the Item in the world plus its
/// icon in a slot), so it would normally be destroyed with the scene. Just before the
/// exit door loads the next scene, <see cref="Capture"/> detaches every stored Item and
/// marks it DontDestroyOnLoad; the next scene's <see cref="InventoryManager"/> then calls
/// <see cref="RestoreInto"/> to move them back into that scene and its slots, re-equipping
/// whatever was in the player's hand.
/// </summary>
public static class InventoryCarryOver
{
    private struct CarriedItem
    {
        public Item item;
        public bool equipped;
    }

    private static readonly List<CarriedItem> carriedItems = new List<CarriedItem>();

    /// <summary>True while items are waiting to be restored into the next scene.</summary>
    public static bool HasCarriedItems => carriedItems.Count > 0;

    /// <summary>
    /// Call right before loading the next scene. Pulls every stored item out of the
    /// inventory and keeps its GameObject alive across the scene load.
    /// </summary>
    public static void Capture()
    {
        InventoryManager inventory =
            Object.FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            return;
        }

        foreach (InventoryItem icon in inventory.GetStoredIcons())
        {
            Item item = icon.sourceItem;
            if (item == null)
            {
                continue;
            }

            bool equipped = inventory.IsEquipped(icon);

            // Hidden and non-functional while travelling; also detached from the
            // player's hand, which is about to be destroyed with the scene.
            item.Unequip();
            item.transform.SetParent(null);
            Object.DontDestroyOnLoad(item.gameObject);

            carriedItems.Add(new CarriedItem { item = item, equipped = equipped });
        }
    }

    /// <summary>
    /// Puts every carried item back into the given inventory and re-equips the one the
    /// player was holding. Safe to call more than once — the first call consumes the list.
    /// </summary>
    public static void RestoreInto(InventoryManager inventory)
    {
        if (inventory == null || carriedItems.Count == 0)
        {
            return;
        }

        foreach (CarriedItem carried in carriedItems)
        {
            if (carried.item == null)
            {
                continue;
            }

            // Back into the current scene so the item is cleaned up normally with it
            // (instead of lingering forever in the DontDestroyOnLoad scene).
            SceneManager.MoveGameObjectToScene(
                carried.item.gameObject, SceneManager.GetActiveScene());

            InventoryItem icon = inventory.RestoreItem(carried.item);
            if (icon != null && carried.equipped)
            {
                inventory.EquipReplacing(icon);
            }
        }

        carriedItems.Clear();
    }

    /// <summary>
    /// Destroys any items still in transit. Call when starting a fresh game so a
    /// previous run's inventory doesn't leak into it.
    /// </summary>
    public static void Clear()
    {
        foreach (CarriedItem carried in carriedItems)
        {
            if (carried.item != null)
            {
                Object.Destroy(carried.item.gameObject);
            }
        }

        carriedItems.Clear();
    }
}
