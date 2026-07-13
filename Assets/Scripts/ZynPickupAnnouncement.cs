using UnityEngine;

/// <summary>
/// Watches an inventory item; the first time the player picks it up, Zyn walks in
/// (via <see cref="ZynIntroTrigger.Summon"/>), delivers the lines, and walks away.
/// Used in Level 2 so that grabbing the Battery makes Zyn point out the way out.
///
/// Setup: put this anywhere in the scene (e.g. on the ZynTriggerMineField object) and
/// drag the item to watch (the Battery) into the Item field. The Zyn trigger is found
/// automatically; without one the lines show as a plain dialogue box instead.
/// </summary>
public class ZynPickupAnnouncement : MonoBehaviour
{
    [Tooltip("The item to watch (e.g. the Battery). The announcement plays the first " +
             "time it enters the inventory.")]
    [SerializeField] private Item item;

    [Tooltip("Optional. Found in the scene automatically if left empty. Used to make " +
             "Zyn walk in and deliver the lines; without one the lines show as a " +
             "plain dialogue box.")]
    [SerializeField] private ZynIntroTrigger zynTrigger;

    [Tooltip("Name shown in the dialogue box when there is no Zyn trigger to summon " +
             "(with one, its own speaker name is used).")]
    [SerializeField] private string speakerName = "Zyn";

    [Tooltip("What Zyn says when the item is picked up, one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] lines =
    {
        "You need to go back the same way to leave.",
    };

    private void Start()
    {
        if (item == null)
        {
            Debug.LogWarning("ZynPickupAnnouncement: no item assigned, disabled.");
            enabled = false;
            return;
        }

        if (zynTrigger == null)
        {
            zynTrigger = FindAnyObjectByType<ZynIntroTrigger>();
        }
    }

    private void Update()
    {
        if (!item.InInventory)
        {
            return;
        }

        // Don't cut into a conversation that is still on screen; announce right after.
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueActive)
        {
            return;
        }

        // One announcement only, the first time the item is picked up.
        enabled = false;

        if (zynTrigger != null)
        {
            zynTrigger.Summon(lines);
        }
        else
        {
            DialogueManager.Instance.StartDialogue(speakerName, lines);
        }
    }
}
