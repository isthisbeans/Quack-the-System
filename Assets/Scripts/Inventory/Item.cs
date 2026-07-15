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

    /// <summary>True while this item is in the inventory AND equipped (like the gun in the player's hand).</summary>
    public bool IsEquipped { get; private set; }

    /// <summary>True when the player is allowed to pick this item up.</summary>
    public bool CanBePickedUp => !InInventory && Time.time >= nextPickupTime;

    // The transform an equipped item returns to (e.g. the player's hand) when
    // it starts as a child of something. Null for free-standing world items,
    // which stay where they are when equipped.
    private Transform holder;
    private bool hadHolder;
    private Vector3 heldLocalPosition;
    private Quaternion heldLocalRotation;
    private float nextPickupTime;

    private void Awake()
    {
        holder = transform.parent;
        hadHolder = holder != null;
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

        // Not equipped yet, so its function (e.g. GunAim / GunShoot) is off.
        // A gun left sitting in the scene shouldn't aim or shoot until equipped.
        SetOtherBehavioursEnabled(false);
    }

    public void Update()
    {
        // While equipped, GunAim owns the sorting order so it can draw the gun in
        // front of / behind the player based on aim. Don't fight it — only pin the
        // resting order while the item is sitting out in the world.
        if (IsEquipped)
        {
            return;
        }

        if (Sprite.sortingOrder != 1)
        {
            Sprite.sortingOrder = 1;
        }
    }

    /// <summary>Called by the InventoryManager when this item enters a slot.</summary>
    public void PickUp()
    {
        InInventory = true;

        // Items are stored unequipped; Equip() brings them into the holder's hand.
        Unequip();
    }

    /// <summary>
    /// Brings this stored item out into the player's hand. Items that started
    /// as a child of something return to that spot; free-standing items attach
    /// to <paramref name="fallbackHolder"/> (the player's hand/transform).
    /// </summary>
    public void Equip(Transform fallbackHolder = null)
    {
        if (!InInventory)
        {
            return;
        }

        IsEquipped = true;

        if (holder != null)
        {
            // Back into the spot it started in (its captured hand pose).
            transform.SetParent(holder);
            transform.localPosition = heldLocalPosition;
            transform.localRotation = heldLocalRotation;
        }
        else if (fallbackHolder != null)
        {
            transform.SetParent(fallbackHolder);

            // An item that originally sat in a hand but lost it (carried over from a
            // previous level, whose player was destroyed) reuses its captured hand
            // pose in the new hand; a free-standing item attaches at the origin.
            transform.localPosition = hadHolder ? heldLocalPosition : Vector3.zero;
            transform.localRotation = hadHolder ? heldLocalRotation : Quaternion.identity;
        }

        // Function turns on only while equipped, whether or not there's a hand.
        SetOtherBehavioursEnabled(true);
        gameObject.SetActive(true);
    }

    /// <summary>Puts this item back into storage (hidden, not functional).</summary>
    public void Unequip()
    {
        IsEquipped = false;
        SetOtherBehavioursEnabled(false);
        gameObject.SetActive(false);
    }

    /// <summary>
    /// Copies the captured hand pose from another item. Used on clones restored from
    /// the inventory snapshot (<see cref="InventoryCarryOver"/>): a clone's Awake runs
    /// detached, so it can't see the hand its original was captured from. Call after
    /// the clone's Awake has run, or Awake overwrites the adopted pose.
    /// </summary>
    public void AdoptHeldPose(Item source)
    {
        hadHolder = source.hadHolder;
        heldLocalPosition = source.heldLocalPosition;
        heldLocalRotation = source.heldLocalRotation;
    }

    /// <summary>Called by the InventoryManager when this item is dropped into the world.</summary>
    public void Drop(Vector3 position)
    {
        InInventory = false;
        IsEquipped = false;
        nextPickupTime = Time.time + pickupCooldown;

        transform.SetParent(null);
        transform.position = position;
        transform.rotation = Quaternion.identity;
        gameObject.SetActive(true);

        // Turn off the item's function (e.g. GunAim / GunShoot) while it lies
        // on the ground.
        SetOtherBehavioursEnabled(false);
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
