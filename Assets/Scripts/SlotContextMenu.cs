using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Right-click popup for inventory items, driven by two TMP texts that live on
/// the Inventory page. Right-clicking an item shows one of them:
///   - "Unequip"       (clickable)  when the clicked item is the equipped one
///   - "Equip"         (clickable)  when nothing is equipped yet
///   - "Unequip First" (message)    when a different item is already equipped
/// Attach to the Inventory page and assign the two texts. Clicking anywhere
/// else closes the popup. The texts stay where they were placed in the editor.
/// </summary>
public class SlotContextMenu : MonoBehaviour
{
    [Tooltip("The 'Equip' text. Also doubles as the 'Unequip First' message.")]
    [SerializeField] private TMP_Text equipText;

    [Tooltip("The 'Unequip' text.")]
    [SerializeField] private TMP_Text unequipText;

    [Tooltip("Gap between the clicked slot and the popup text.")]
    [SerializeField] private Vector2 offsetFromSlot = new Vector2(8f, 0f);

    private InventoryManager inventoryManager;
    private InventoryItem targetIcon;
    private Canvas canvas;
    private string equipLabel = "Equip";

    private void Awake()
    {
        if (equipText == null || unequipText == null)
        {
            Debug.LogWarning("SlotContextMenu: assign both the Equip and Unequip texts.", this);
            enabled = false;
            return;
        }

        canvas = GetComponentInParent<Canvas>();
        inventoryManager = GetComponentInParent<InventoryManager>();
        if (inventoryManager == null)
        {
            // Include inactive so the manager is found even while the menu page is closed.
            inventoryManager = FindAnyObjectByType<InventoryManager>(FindObjectsInactive.Include);
        }

        // Remember the authored label so it can be restored after "Unequip First".
        equipLabel = equipText.text;

        AddClickHandler(equipText, OnEquipClicked);
        AddClickHandler(unequipText, OnUnequipClicked);

        Hide();
    }

    private void Update()
    {
        if (targetIcon == null || Mouse.current == null)
        {
            return;
        }

        // Any click outside the visible texts closes the popup. This runs on
        // press while the click events that open it fire on release, so
        // right-clicking another slot closes this popup and reopens it there.
        if (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)
        {
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            if (!IsOver(equipText, mousePosition) && !IsOver(unequipText, mousePosition))
            {
                Hide();
            }
        }
    }

    /// <summary>Opens the popup for this icon (screenPosition kept for future use).</summary>
    public void Show(InventoryItem icon, Vector2 screenPosition)
    {
        if (icon == null || inventoryManager == null)
        {
            return;
        }

        targetIcon = icon;

        if (inventoryManager.IsEquipped(icon))
        {
            unequipText.gameObject.SetActive(true);
            equipText.gameObject.SetActive(false);
            PlaceNextToSlot(unequipText);
        }
        else
        {
            equipText.text = inventoryManager.HasEquippedItem ? "Unequip First !" : equipLabel;
            equipText.gameObject.SetActive(true);
            unequipText.gameObject.SetActive(false);
            PlaceNextToSlot(equipText);
        }
    }

    /// <summary>Moves the text so it sits just right of the clicked slot, vertically centered.</summary>
    private void PlaceNextToSlot(TMP_Text text)
    {
        RectTransform slotRect = targetIcon != null ? targetIcon.transform.parent as RectTransform : null;
        RectTransform textRect = (RectTransform)text.transform;
        if (slotRect == null || textRect.parent == null)
        {
            return;
        }

        // Middle of the slot's right edge, in the text's parent space.
        Vector3[] corners = new Vector3[4];
        slotRect.GetWorldCorners(corners);
        Vector3 rightMiddle = (corners[2] + corners[3]) * 0.5f;
        Vector3 local = textRect.parent.InverseTransformPoint(rightMiddle);

        // Shift by the text's own width so its left edge lines up with the slot.
        local.x += offsetFromSlot.x + textRect.rect.width * textRect.pivot.x;
        local.y += offsetFromSlot.y;
        local.z = 0f;
        textRect.localPosition = local;
    }

    /// <summary>Closes the popup.</summary>
    public void Hide()
    {
        targetIcon = null;
        equipText.gameObject.SetActive(false);
        unequipText.gameObject.SetActive(false);
    }

    private void OnEquipClicked()
    {
        // While "Unequip First" is showing this is just a message, not a button.
        if (targetIcon == null || inventoryManager.HasEquippedItem)
        {
            return;
        }

        inventoryManager.TryEquip(targetIcon);
        Hide();
    }

    private void OnUnequipClicked()
    {
        if (targetIcon != null)
        {
            inventoryManager.Unequip(targetIcon);
        }

        Hide();
    }

    private void AddClickHandler(TMP_Text text, Action onClick)
    {
        text.raycastTarget = true;
        ClickForwarder forwarder = text.gameObject.AddComponent<ClickForwarder>();
        forwarder.onClick = onClick;
    }

    private bool IsOver(TMP_Text text, Vector2 screenPosition)
    {
        return text.gameObject.activeSelf && RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)text.transform, screenPosition, GetEventCamera());
    }

    private Camera GetEventCamera()
    {
        return canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
    }

    /// <summary>Runtime-added helper that turns a text into a clickable button.</summary>
    private class ClickForwarder : MonoBehaviour, IPointerClickHandler
    {
        public Action onClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                onClick?.Invoke();
            }
        }
    }
}
