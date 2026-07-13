using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs Level 3's "train Zyn to find the key" quest. It waits for a
/// <see cref="ZynIntroTrigger"/> (the ZynTriggerDoor) to finish its walk-in and
/// conversation, then keeps Zyn in the scene as a trainer:
///
///   1. Talking to Zyn (F, with the usual outline + question mark) launches the
///      <see cref="KeyDataTrainingController"/> drag-and-drop mini-game, using the data
///      chips edited on this component. Its LEAVE button backs out without a result —
///      Zyn stays put and offers the training again on the next talk.
///   2. WIN — the GoldKey object appears, and Zyn walks to it to guide the player there.
///   3. LOSE — Zyn walks to the blue robot ("I need to consult a colleague...") and
///      waits there; talking to it again replays the mini-game. Repeats until won.
///
/// Wiring: drop on an empty GameObject in the level and assign the door trigger, the
/// GoldKey object (hidden until won) and the blue robot. The Chips list is this level's
/// mini-game data — edit each entry's text and Is Correct to change the puzzle.
///
/// Detection is position-based (the player has no Collider2D), matching
/// <see cref="ZynIntroTrigger"/> and <see cref="DialogueTrigger"/>.
/// </summary>
public class ZynKeyTrainingDirector : MonoBehaviour
{
    [Header("Scene objects")]
    [Tooltip("The ZynIntroTrigger whose conversation unlocks training (ZynTriggerDoor). " +
             "Its Stay After Dialogue is forced on so Zyn remains after talking.")]
    [SerializeField] private ZynIntroTrigger doorTrigger;

    [Tooltip("Appears when the training is won. Keep it disabled in the scene.")]
    [SerializeField] private GameObject goldKey;

    [Tooltip("Where Zyn retreats to after a failed training (robotBlue). The mini-game " +
             "can be replayed there.")]
    [SerializeField] private Transform blueRobot;

    [Header("Zyn")]
    [Tooltip("How close the player must be to Zyn to talk (world units, centre to centre).")]
    [SerializeField] private float interactRange = 1.5f;

    [Tooltip("How fast Zyn walks when guiding, in world units per second.")]
    [SerializeField] private float walkSpeed = 3f;

    [Tooltip("How far short of the key / blue robot Zyn stops.")]
    [SerializeField] private float stopShort = 1.2f;

    [Tooltip("Name shown in the dialogue box.")]
    [SerializeField] private string speakerName = "Zyn";

    [Header("Dialogue")]
    [Tooltip("Zyn's offer when the player first talks to it after the door conversation.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] offerLines =
    {
        "My locator model is untrained — I can't find the key like this.",
        "Feed me ONLY verified data and I'll pinpoint it. Ready?",
    };

    [Tooltip("Said after a won training, before Zyn walks to the key.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] winLines =
    {
        "Model converged! The key's location is crystal clear.",
        "Follow me!",
    };

    [Tooltip("Said after a failed training, before Zyn walks to the blue robot.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] loseLines =
    {
        "Bzzt... my model is full of garbage now. I think the key is... under a rug?",
        "I need a factory reset from my blue colleague. Meet me there and we try again.",
    };

    [Tooltip("Zyn's offer on retries at the blue robot.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] retryLines =
    {
        "Model wiped clean. Let's try again — verified data only this time!",
    };

    [Tooltip("Said when the player leaves the mini-game with the LEAVE button. Zyn stays " +
             "put and offers the training again on the next talk.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] notReadyLines =
    {
        "No rush. Come talk to me when you're ready to feed me clean data.",
    };

    [Header("Mini-game data")]
    [Tooltip("This level's data chips: edit each entry's text and Is Correct to change " +
             "the puzzle. Left empty = the mini-game's built-in set.")]
    [SerializeField] private List<KeyDataTrainingController.ChipData> chips =
        KeyDataTrainingController.BuildDefaultChips();

    private PlayerMovement player;
    private Transform zyn;
    private SpriteRenderer zynRenderer;
    private InteractableHighlight highlight;
    private bool firstOfferMade;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: no PlayerMovement found, disabled.");
            return;
        }

        if (doorTrigger == null)
        {
            doorTrigger = FindAnyObjectByType<ZynIntroTrigger>();
        }
        if (doorTrigger == null)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: no ZynIntroTrigger found, disabled.");
            return;
        }

        if (goldKey != null)
        {
            goldKey.SetActive(false); // hidden until the training is won
        }
        else
        {
            Debug.LogWarning("ZynKeyTrainingDirector: no GoldKey assigned, nothing will " +
                             "appear on a win.");
        }

        if (blueRobot == null)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: no blue robot assigned, Zyn will " +
                             "stay put after a failed training.");
        }

        // Zyn must survive its conversation for the training phase to happen.
        doorTrigger.StayAfterDialogue = true;
        doorTrigger.OnConversationFinished += BeginTrainingPhase;
    }

    private void OnDestroy()
    {
        if (doorTrigger != null)
        {
            doorTrigger.OnConversationFinished -= BeginTrainingPhase;
        }
    }

    private void BeginTrainingPhase()
    {
        doorTrigger.OnConversationFinished -= BeginTrainingPhase;

        zyn = doorTrigger.ZynTransform;
        if (zyn == null)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: the door trigger has no Zyn, disabled.");
            return;
        }
        zynRenderer = zyn.GetComponentInChildren<SpriteRenderer>();
        highlight = zyn.GetComponentInChildren<InteractableHighlight>();

        StartCoroutine(TrainingLoop());
    }

    // Wait near Zyn → mini-game → win: guide to key / lose: retreat to the blue robot
    // and loop. Mirrors ZynIntroTrigger.WaitForInteraction's beacon behaviour.
    private IEnumerator TrainingLoop()
    {
        while (true)
        {
            // --- wait for the player to come talk to Zyn ---
            bool startRequested = false;
            while (!startRequested)
            {
                bool dialogueActive = DialogueManager.Instance.IsDialogueActive;
                bool inRange = Vector2.Distance(player.transform.position, zyn.position) <= interactRange;
                bool canInteract = inRange && !dialogueActive && !KeyDataTrainingController.IsSessionOpen;

                if (highlight != null)
                {
                    highlight.SetShown(canInteract, !dialogueActive);
                }

                if (canInteract && InteractPressed())
                {
                    startRequested = true;
                }

                yield return null;
            }

            if (highlight != null)
            {
                highlight.SetShown(false, false);
            }

            // --- Zyn offers the training, then the mini-game runs ---
            string[] intro = firstOfferMade ? retryLines : offerLines;
            yield return Say(intro);

            // Freeze the duck while the overlay is up — WASD isn't captured by the UI.
            player.SetMovementLocked(true);

            bool finished = false;
            bool won = false;
            bool left = false;
            KeyDataTrainingController.Launch(result => { finished = true; won = result; }, chips,
                () => { finished = true; left = true; });
            while (!finished)
            {
                yield return null;
            }

            player.SetMovementLocked(false);

            // Backed out with LEAVE: no win, no loss. Zyn stays put, the next talk
            // makes the same offer again (not the "model wiped" retry lines).
            if (left)
            {
                yield return Say(notReadyLines);
                continue;
            }

            firstOfferMade = true;

            if (won)
            {
                if (goldKey != null)
                {
                    goldKey.SetActive(true);
                }

                yield return Say(winLines);

                if (goldKey != null)
                {
                    yield return WalkZynTo(goldKey.transform.position);
                }

                // Quest done: Zyn stays by the key as the guide.
                if (highlight != null)
                {
                    highlight.SetShown(false, false);
                }
                yield break;
            }

            yield return Say(loseLines);

            if (blueRobot != null)
            {
                yield return WalkZynTo(blueRobot.position);
            }
            // Loop: the player finds Zyn at the blue robot and can train again.
        }
    }

    /// <summary>One dialogue box sequence; the player is frozen by DialogueManager itself.</summary>
    private IEnumerator Say(string[] lines)
    {
        if (lines == null || lines.Length == 0)
        {
            yield break;
        }

        bool done = false;
        DialogueManager.Instance.StartDialogue(speakerName, lines, () => done = true);
        while (!done)
        {
            yield return null;
        }
    }

    // Zyn walks toward the target and stops just short of it, facing the direction of
    // travel. The player stays free so they can follow — this is the "guiding" part.
    private IEnumerator WalkZynTo(Vector2 target)
    {
        Vector2 toTarget = target - (Vector2)zyn.position;
        Vector2 stopPoint = toTarget.magnitude > stopShort
            ? target - toTarget.normalized * stopShort
            : (Vector2)zyn.position;

        while ((Vector2)zyn.position != stopPoint)
        {
            float toTargetX = stopPoint.x - zyn.position.x;
            if (zynRenderer != null && Mathf.Abs(toTargetX) > 0.01f)
            {
                zynRenderer.flipX = toTargetX < 0f;
            }

            zyn.position = Vector2.MoveTowards(zyn.position, stopPoint, walkSpeed * Time.deltaTime);
            yield return null;
        }

        // Face back toward the player, ready to be talked to again.
        if (zynRenderer != null)
        {
            float toPlayerX = player.transform.position.x - zyn.position.x;
            if (Mathf.Abs(toPlayerX) > 0.01f)
            {
                zynRenderer.flipX = toPlayerX < 0f;
            }
        }
    }

    // Same key the dialogue box itself uses to advance (F by default).
    private static bool InteractPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               keyboard[DialogueManager.Instance.AdvanceKey].wasPressedThisFrame;
    }
}
