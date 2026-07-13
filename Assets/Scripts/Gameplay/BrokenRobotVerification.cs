using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The Broken Robot's full interaction. The player walks up (outline + question mark via
/// <see cref="InteractableHighlight"/>) and presses the interact key (F):
///
///  1. The robot says its intro lines.
///  2. The "Two Buttons, One Truth" quiz opens as an overlay
///     (<see cref="TwoButtonsOneTruthController.Launch"/> — the player is frozen while
///     it is on screen).
///  3. When the player presses CONTINUE on the score summary, the robot gives the
///     verification/outro lines ("Verification complete...").
///
/// After that, talking to the robot again just repeats the outro lines as a reminder of
/// the objective — the quiz only plays once.
///
/// Setup: put this on the robot itself (or an empty GameObject over it) and type the
/// lines in the Inspector. Detection is position-based (the player has no Collider2D),
/// matching <see cref="DialogueTrigger"/> and <see cref="ZynIntroTrigger"/>.
/// </summary>
public class BrokenRobotVerification : MonoBehaviour
{
    [Header("Trigger tile")]
    [Tooltip("Size of the interact area in world units (1x1 = one tile).")]
    [SerializeField] private Vector2 tileSize = Vector2.one;

    [Tooltip("Optional. Outline + question mark shown while the player is in range. " +
             "Found on this GameObject automatically if left empty.")]
    [SerializeField] private InteractableHighlight highlight;

    [Header("Dialogue")]
    [Tooltip("Name shown in the dialogue box.")]
    [SerializeField] private string speakerName = "Broken Robot";

    [Tooltip("What the robot says before the quiz, one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] introLines;

    [Tooltip("What the robot says after the quiz — and on every later conversation, " +
             "one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] outroLines =
    {
        "Verification complete.",
        "You are qualified.",
        "Your next objective is to locate the nearest village.",
        "They may have the answers you seek... and they need your help.",
    };

    /// <summary>True once the quiz has been completed — <see cref="LevelExitDoor"/>
    /// checks this to refuse the exit until the player is qualified.</summary>
    public bool IsVerified => verified;

    private PlayerMovement player;
    private bool verified; // quiz finished at least once — only the outro plays now
    private bool busy;     // intro/quiz/outro sequence in progress

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("BrokenRobotVerification: no PlayerMovement found, trigger disabled.");
        }

        if (highlight == null)
        {
            highlight = GetComponentInChildren<InteractableHighlight>();
        }
    }

    private void Update()
    {
        if (player == null || busy)
        {
            return;
        }

        Vector2 delta = player.transform.position - transform.position;
        bool inside = Mathf.Abs(delta.x) <= tileSize.x * 0.5f &&
                      Mathf.Abs(delta.y) <= tileSize.y * 0.5f;

        // Once verified the beacon goes away: no more question mark or outline, though
        // talking to the robot still works.
        bool available = !verified && !DialogueManager.Instance.IsDialogueActive;
        bool canInteract = inside && !DialogueManager.Instance.IsDialogueActive;
        if (highlight != null)
        {
            highlight.SetShown(canInteract && available, available);
        }

        if (canInteract && InteractPressed())
        {
            if (highlight != null)
            {
                highlight.SetShown(false, false);
            }

            if (verified)
            {
                // Already qualified: just repeat the objective.
                DialogueManager.Instance.StartDialogue(speakerName, outroLines);
            }
            else
            {
                busy = true;
                DialogueManager.Instance.StartDialogue(speakerName, introLines, StartQuiz);
            }
        }
    }

    private void StartQuiz()
    {
        // The dialogue box released the player; freeze them again for the quiz overlay.
        // Rounds = 0: the quiz always runs through the whole claim pool.
        player.SetMovementLocked(true);
        TwoButtonsOneTruthController.Launch(0, OnQuizCompleted);
    }

    private void OnQuizCompleted()
    {
        verified = true;
        busy = false;
        player.SetMovementLocked(false);
        DialogueManager.Instance.StartDialogue(speakerName, outroLines);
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
        Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
        Gizmos.DrawWireCube(transform.position, tileSize);
    }
}
