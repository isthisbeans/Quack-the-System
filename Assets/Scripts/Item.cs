using UnityEngine;

/// <summary>
/// Marks a world object (like the player's gun) as an inventory item and
/// handles being picked up into the inventory or dropped back into the world.
/// Give the item a trigger Collider2D so the player can walk into it.
/// </summary>
public class Item : MonoBehaviour
{
    [Tooltip("Display name shown for this item.")]
    public string itemName;

    [Tooltip("Icon shown in the inventory slot. Defaults to this object's SpriteRenderer sprite.")]
    public Sprite icon;

    [Tooltip("Seconds after being dropped before the item can be picked up again.")]
    [SerializeField] private float pickupCooldown = 1f;
    [SerializeField] private SpriteRenderer Sprite;

    /// <summary>True while this item sits in an inventory slot.</summary>
    public bool InInventory { get; private set; }

    /// <summary>True while this item is in the inventory AND held by its holder (like the gun in the player's hand).</summary>
    public bool IsHeld => InInventory && holder != null;

    /// <summary>True when the player is allowed to pick this item up.</summary>
    public bool CanBePickedUp => !InInventory && Time.time >= nextPickupTime;

    // Items that start as a child of something (like the gun in the player's
    // hand) return there when picked up; free-standing items are hidden instead.
    private Transform holder;
    private Vector3 heldLocalPosition;
    private Quaternion heldLocalRotation;
    private float nextPickupTime;

    private void Awake()
    {
        holder = transform.parent;
        heldLocalPosition = transform.localPosition;
        heldLocalRotation = transform.localRotation;

        if (icon == null)
        {
            SpriteRenderer spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                icon = spriteRenderer.sprite;
            }
        }
        
        if (string.IsNullOrEmpty(itemName))
        {
            itemName = gameObject.name;
        }
    }

    public void Update()
    {
        if (Sprite.sortingOrder != 1)
        {
            Sprite.sortingOrder = 1;
        }       
    }

    /// <summary>Called by the InventoryManager when this item enters a slot.</summary>
    public void PickUp()
    {
        InInventory = true;

        if (holder != null)
        {
            // Back into the holder's hand, working again.
            transform.SetParent(holder);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = heldLocalRotation;
            SetOtherBehavioursEnabled(true);
            gameObject.SetActive(true);
        }
        else
        {
            // Free-standing items just disappear from the world while stored.
            gameObject.SetActive(false);
        }
    }

    /// <summary>Called by the InventoryManager when this item is dropped into the world.</summary>
    public void Drop(Vector3 position)
    {
        InInventory = false;
        nextPickupTime = Time.time + pickupCooldown;

        transform.SetParent(null);
        transform.position = position;
        transform.rotation = Quaternion.identity;
        gameObject.SetActive(true);

        if (holder != null)
        {
            // Turn off the item's function (e.g. GunAim / GunShoot) while it
            // lies on the ground.
            SetOtherBehavioursEnabled(false);
        }
    }

    private void SetOtherBehavioursEnabled(bool enabled)
    {
        foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
        {
            if (behaviour != this)
            {
                behaviour.enabled = enabled;
            }
        }
    }
}
