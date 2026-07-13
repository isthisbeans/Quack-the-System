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
///   2. WIN — Zyn walks toward the key's hiding spot to guide the player there; the
///      GoldKey object appears when Zyn arrives. Once the player picks the key up, Zyn
///      warns them (taking it alerts the System) and hands over the gun, which goes
///      straight into their hand — and the hunters wake up along the path back.
///   3. LOSE — the garbage-trained model "finds" something anyway: on the first loss Zyn
///      leads the player to the trap robots, which wake up on arrival. Then (and on every
///      later loss) Zyn walks to the blue robot ("I need to consult a colleague...") and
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

    [Tooltip("Optional. The gun Item Zyn hands over (with a warning) once the player has " +
             "picked up the key. Hidden from the world until then. Leave empty to skip.")]
    [SerializeField] private Item gun;

    [Tooltip("Optional. The System's hunters (robotRed, robotFire...) placed along the " +
             "path back. Hidden at level start and released right after the gun handover, " +
             "so Zyn's warning comes true.")]
    [SerializeField] private GameObject[] hunters;

    [Tooltip("Optional. The robots Zyn confidently leads the player to after a FAILED " +
             "training — the 'nearest thing with those properties'. Hidden at level " +
             "start; they wake up when Zyn arrives. The detour plays on the first loss " +
             "only, after that Zyn heads straight for the reset.")]
    [SerializeField] private GameObject[] trapRobots;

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

    [Tooltip("Said when Zyn arrives at the trap robots and realises the model found the " +
             "wrong thing. The robots are already awake by now.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] trapLines =
    {
        "Found it! Signature match, one hundred percent, it's right he—",
        "...those are not keys. Those are VERY awake security robots.",
        "Bad data in, bad ducks out! To my blue colleague for a reset — RUN!",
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

    [Tooltip("Said right after the player picks up the key, before Zyn hands over the " +
             "gun. This is the warning about what taking the key means.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] gunGiftLines =
    {
        "You got it! Quack-tastic work.",
        "But listen carefully — pulling that key just tripped every alarm the System has.",
        "Its hunters are already on their way. They will NOT ask questions.",
        "Here, take my blaster. Point, shoot, and don't stop waddling until you're through that door.",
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

        // Zyn is holding onto the gun: it stays out of the world (and can't be walked
        // over and grabbed) until it's handed to the player after the key pickup.
        if (gun != null)
        {
            gun.gameObject.SetActive(false);
        }

        // The hunters lie in wait until the key has been taken and the gun handed over;
        // the trap robots until Zyn mistakenly leads the player to them.
        foreach (GameObject hunter in hunters)
        {
            if (hunter != null)
            {
                hunter.SetActive(false);
            }
        }
        bool anyTrapRobot = false;
        foreach (GameObject robot in trapRobots)
        {
            if (robot != null)
            {
                robot.SetActive(false);
                anyTrapRobot = true;
            }
        }

        // A list full of None entries means the wiring was lost (e.g. the robots were
        // deleted and recreated) — say so, otherwise the detour just silently skips.
        if (trapRobots.Length > 0 && !anyTrapRobot)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: all Trap Robots entries are None — " +
                             "the failed-training detour will be skipped. Re-assign " +
                             "robotRed (1) / robotFire (1) in the Inspector.");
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
                yield return Say(winLines);

                // The key stays hidden until Zyn has actually led the way there —
                // it appears when Zyn arrives, as if Zyn uncovered it.
                if (goldKey != null)
                {
                    yield return WalkZynTo(goldKey.transform.position);
                    goldKey.SetActive(true);
                }

                // Quest done: Zyn stays by the key as the guide, and once the player
                // actually grabs it, warns them and hands over the gun.
                if (highlight != null)
                {
                    highlight.SetShown(false, false);
                }
                yield return GiveGunWhenKeyTaken();
                yield break;
            }

            yield return Say(loseLines);

            // The garbage model "found" something: Zyn confidently leads the player to
            // the trap robots and wakes them up. First loss only — once sprung, later
            // losses go straight to the reset.
            if (HasSleepingTrapRobot())
            {
                yield return WalkZynTo(TrapRobotCenter());

                foreach (GameObject robot in trapRobots)
                {
                    if (robot != null)
                    {
                        robot.SetActive(true);
                    }
                }

                yield return Say(trapLines);
            }

            if (blueRobot != null)
            {
                yield return WalkZynTo(blueRobot.position);
            }
            // Loop: the player finds Zyn at the blue robot and can train again.
        }
    }

    // Waits for the key to enter the inventory, then Zyn (already standing right there)
    // delivers the warning, puts the gun straight into the player's hand, and releases
    // the hunters along the path back.
    private IEnumerator GiveGunWhenKeyTaken()
    {
        Item keyItem = goldKey != null ? goldKey.GetComponent<Item>() : null;
        bool anythingToDo = gun != null || hunters.Length > 0 ||
                            (gunGiftLines != null && gunGiftLines.Length > 0);
        if (keyItem == null || !anythingToDo)
        {
            yield break;
        }

        while (!keyItem.InInventory)
        {
            yield return null;
        }

        // Don't cut into a conversation that's still on screen (e.g. another trigger).
        while (DialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        yield return Say(gunGiftLines);
        GiveGun();
        ReleaseHunters();
    }

    private void GiveGun()
    {
        if (gun == null)
        {
            return;
        }

        InventoryManager inventory =
            FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
        if (inventory == null)
        {
            Debug.LogWarning("ZynKeyTrainingDirector: no InventoryManager found, the gun " +
                             "can't be given.");
            return;
        }

        // Straight into the player's hand (swapping the key back into storage).
        InventoryItem icon = inventory.AddItem(gun);
        if (icon != null)
        {
            inventory.EquipReplacing(icon);
        }
    }

    // True while any trap robot is still lying in wait — i.e. the trap hasn't sprung yet.
    private bool HasSleepingTrapRobot()
    {
        foreach (GameObject robot in trapRobots)
        {
            if (robot != null && !robot.activeSelf)
            {
                return true;
            }
        }
        return false;
    }

    // Where Zyn walks to spring the trap: the middle of the trap robots.
    private Vector2 TrapRobotCenter()
    {
        Vector2 sum = Vector2.zero;
        int count = 0;
        foreach (GameObject robot in trapRobots)
        {
            if (robot != null)
            {
                sum += (Vector2)robot.transform.position;
                count++;
            }
        }
        return count > 0 ? sum / count : (Vector2)zyn.position;
    }

    // The warning comes true: the hunters wake up along the player's path back.
    private void ReleaseHunters()
    {
        foreach (GameObject hunter in hunters)
        {
            if (hunter != null)
            {
                hunter.SetActive(true);
            }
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
