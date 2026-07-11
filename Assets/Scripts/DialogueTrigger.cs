using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Starts a conversation, in one of two ways:
///
///  * Walk-on (default): a hidden tile, the dialogue starts as soon as the player steps
///    into the area. Good for story moments.
///  * Interact: assign an <see cref="InteractableHighlight"/> (put one on the NPC/object
///    doing the talking). While the player is inside the area the object gets a white
///    outline and a question mark over its head, and the interact key (F) starts the
///    dialogue. Good for NPCs and signs.
///
/// Setup: put this on an empty GameObject placed where the area should be — or directly
/// on the NPC itself — and type the lines in the Inspector. A yellow box gizmo shows the
/// area in the Scene view. The player freezes while the box is open and is released
/// after the last line. (For Zyn's walk-in cutscene use <see cref="ZynIntroTrigger"/>.)
///
/// Detection is position-based (the player has no Collider2D), matching
/// <see cref="ZynIntroTrigger"/> and <see cref="WormHealer"/>.
/// </summary>
public class DialogueTrigger : MonoBehaviour
{
    [Header("Trigger tile")]
    [Tooltip("Size of the hidden tile in world units (1x1 = one tile).")]
    [SerializeField] private Vector2 tileSize = Vector2.one;

    [Header("Interact mode")]
    [Tooltip("Optional. If set (or found on this GameObject), the dialogue starts with " +
             "the interact key (F) instead of on walk-on, and this highlight (outline + " +
             "question mark) shows while the player is in range.")]
    [SerializeField] private InteractableHighlight highlight;

    [Tooltip("If on, the dialogue plays only once. If off, it plays again every time " +
             "the player leaves the tile and steps back on.")]
    [SerializeField] private bool oneShot = true;

    [Header("Dialogue")]
    [Tooltip("Name shown in the dialogue box.")]
    [SerializeField] private string speakerName = "???";

    [Tooltip("The conversation, one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] lines;

    private Transform player;
    private bool wasInside;
    private bool hasPlayed;

    private void Start()
    {
        PlayerMovement playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            player = playerMovement.transform;
        }
        else
        {
            Debug.LogWarning("DialogueTrigger: no PlayerMovement found, trigger disabled.");
        }

        // Convenience: a highlight sitting on the same GameObject (or a child) doesn't
        // need to be dragged into the field by hand.
        if (highlight == null)
        {
            highlight = GetComponentInChildren<InteractableHighlight>();
        }
    }

    private void Update()
    {
        if (player == null)
        {
            return;
        }

        bool spent = oneShot && hasPlayed;
        if (spent && highlight == null)
        {
            return;
        }

        Vector2 delta = player.position - transform.position;
        bool inside = Mathf.Abs(delta.x) <= tileSize.x * 0.5f &&
                      Mathf.Abs(delta.y) <= tileSize.y * 0.5f;

        if (highlight != null)
        {
            // Interact mode: the question mark shows as a "talk to me" beacon and the
            // outline while the player is close enough — but only until the conversation
            // has been seen once. After that both disappear for good, even if the
            // dialogue itself is repeatable (one-shot off).
            bool beacon = !hasPlayed && !DialogueManager.Instance.IsDialogueActive;
            bool canInteract = inside && !spent && !DialogueManager.Instance.IsDialogueActive;
            highlight.SetShown(inside && beacon, beacon);

            if (canInteract && InteractPressed())
            {
                hasPlayed = true;
                highlight.SetShown(false, false);
                DialogueManager.Instance.StartDialogue(speakerName, lines);
            }
        }
        else if (inside && !wasInside && !DialogueManager.Instance.IsDialogueActive)
        {
            // Walk-on mode: fire only on the step INTO the tile, so a repeatable trigger
            // doesn't restart while the player is still standing on it afterwards.
            hasPlayed = true;
            DialogueManager.Instance.StartDialogue(speakerName, lines);
        }

        wasInside = inside;
    }

    // Same key the dialogue box itself uses to advance (F by default).
    private static bool InteractPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               keyboard[DialogueManager.Instance.AdvanceKey].wasPressedThisFrame;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
        Gizmos.DrawWireCube(transform.position, tileSize);
    }
}
