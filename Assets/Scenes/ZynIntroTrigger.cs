using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// An invisible trigger tile. When the player walks onto it, the player freezes and Zyn
/// (the assistant robot) walks in from outside the camera view and stops in front of the
/// player. The player is then released, and Zyn waits: whenever the player is close, Zyn
/// gets an <see cref="InteractableHighlight"/> (white outline + question mark, if one is
/// on the Zyn object) and the interact key (F) starts Zyn's introduction dialogue.
///
/// Setup:
///  1. Put this on an empty GameObject placed where the hidden tile should be
///     (a green box gizmo shows the area in the Scene view).
///  2. Drag the Zyn GameObject (SpriteRenderer + Animator with the Zyn controller)
///     into the Zyn field. This script hides Zyn until the cutscene starts.
///
/// Detection is position-based (the player has no Collider2D), matching how
/// <see cref="WormHealer"/> and <see cref="EnemyContactDamage"/> detect the player.
/// </summary>
public class ZynIntroTrigger : MonoBehaviour
{
    [Header("Trigger tile")]
    [Tooltip("Size of the hidden tile in world units (1x1 = one tile).")]
    [SerializeField] private Vector2 tileSize = Vector2.one;

    [Header("Zyn")]
    [Tooltip("The Zyn GameObject in the scene. Hidden until the cutscene plays.")]
    [SerializeField] private Transform zyn;

    [Tooltip("How fast Zyn walks in, in world units per second.")]
    [SerializeField] private float walkSpeed = 4f;

    [Tooltip("How far in front of the player Zyn stops.")]
    [SerializeField] private float stopDistance = 1.2f;

    [Tooltip("Extra distance outside the camera edge where Zyn starts walking from.")]
    [SerializeField] private float offScreenPadding = 1f;

    [Header("Cutscene")]
    [Tooltip("Seconds Zyn stands in front of the player before movement is unlocked.")]
    [SerializeField] private float pauseAfterArrival = 0.5f;

    [Header("Dialogue")]
    [Tooltip("Name shown in the dialogue box.")]
    [SerializeField] private string speakerName = "Zyn";

    [Tooltip("How close the player must be to Zyn to talk (world units, centre to centre).")]
    [SerializeField] private float interactRange = 1.5f;

    [Tooltip("What Zyn says when the player interacts with it after the walk-in, one " +
             "entry per box. Leave empty to skip dialogue.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] dialogueLines =
    {
        "Beep! Systems online.",
        "I'm Zyn, your assistant robot. I'll be tagging along from here.",
    };

    [Tooltip("On: after the conversation Zyn stays where it is instead of walking " +
             "off-screen, so another script (e.g. ZynKeyTrainingDirector) can take over.")]
    [SerializeField] private bool stayAfterDialogue;

    /// <summary>
    /// Raised once this trigger's conversation has fully played. With
    /// <see cref="StayAfterDialogue"/> on, Zyn is still standing in the scene when this
    /// fires — the listener owns Zyn from here.
    /// </summary>
    public event System.Action OnConversationFinished;

    /// <summary>Zyn, for scripts that take over after the conversation.</summary>
    public Transform ZynTransform => zyn;

    /// <summary>See the stayAfterDialogue tooltip; scripts taking over set this on.</summary>
    public bool StayAfterDialogue
    {
        get => stayAfterDialogue;
        set => stayAfterDialogue = value;
    }

    // The trigger currently in charge of Zyn. A new walk-in claims ownership, telling any
    // older trigger still waiting for its conversation to stand down — otherwise the
    // oldest trigger would win the F press and play its own (stale) dialogue.
    private static ZynIntroTrigger activeTrigger;

    private PlayerMovement player;
    private SpriteRenderer zynRenderer;
    private bool triggered;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("ZynIntroTrigger: no PlayerMovement found, trigger disabled.");
        }

        if (zyn == null)
        {
            Debug.LogWarning("ZynIntroTrigger: no Zyn assigned, trigger disabled.");
        }
        else
        {
            zynRenderer = zyn.GetComponentInChildren<SpriteRenderer>();
            // Stay hidden until the player steps on the tile.
            zyn.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (triggered || player == null || zyn == null)
        {
            return;
        }

        // Is the player's centre inside the tile?
        Vector2 delta = player.transform.position - transform.position;
        if (Mathf.Abs(delta.x) <= tileSize.x * 0.5f && Mathf.Abs(delta.y) <= tileSize.y * 0.5f)
        {
            triggered = true;
            StartCoroutine(PlayIntro());
        }
    }

    private IEnumerator PlayIntro()
    {
        activeTrigger = this;

        player.SetMovementLocked(true);

        yield return WalkIn();

        // Walk-in over: hand control back, then wait for the player to come talk to Zyn.
        player.SetMovementLocked(false);

        if (dialogueLines != null && dialogueLines.Length > 0)
        {
            yield return WaitForInteraction();
        }
    }

    /// <summary>
    /// Summon Zyn from off-screen right now, for other scripts (e.g.
    /// <see cref="LevelExitDoor"/> refusing an unqualified player): the player freezes,
    /// Zyn walks in, says <paramref name="lines"/> immediately (no interact key needed),
    /// walks away, and then <paramref name="onFinished"/> runs. Any ZynIntroTrigger in
    /// the scene can be used — they all drive the same Zyn.
    /// </summary>
    public void Summon(string[] lines, System.Action onFinished = null)
    {
        if (player == null || zyn == null)
        {
            // No Zyn to walk in; at least the message still plays.
            DialogueManager.Instance.StartDialogue(speakerName, lines, onFinished);
            return;
        }

        StartCoroutine(SummonRoutine(lines, onFinished));
    }

    private IEnumerator SummonRoutine(string[] lines, System.Action onFinished)
    {
        // Stand down any trigger still waiting for its own conversation — its
        // WaitForInteraction loop exits when it loses ownership. A summon never waits
        // for the interact key, so nothing needs to own Zyn afterwards. The waiting
        // trigger may have left Zyn's "talk to me" beacon on, so clear it too.
        activeTrigger = null;
        InteractableHighlight highlight = zyn.GetComponentInChildren<InteractableHighlight>();
        if (highlight != null)
        {
            highlight.SetShown(false, false);
        }

        player.SetMovementLocked(true);

        // A summon always enters from below the screen, never a random edge.
        yield return WalkIn(enterFromBottom: true);

        bool dialogueFinished = false;
        DialogueManager.Instance.StartDialogue(speakerName, lines,
            () => dialogueFinished = true);
        while (!dialogueFinished)
        {
            yield return null;
        }

        yield return WalkAway();

        onFinished?.Invoke();
    }

    // Zyn walks in and stops one step away from the player, ending with a small beat.
    // Normally he enters from a random screen edge and stops in front of wherever the
    // player is facing; from-bottom (summons) he enters from below the screen and stops
    // below the player, whichever way they face. The player should already be frozen.
    private IEnumerator WalkIn(bool enterFromBottom = false)
    {
        Vector2 approach = enterFromBottom ? Vector2.down : player.FacingDirection.normalized;
        Vector2 stopPoint = (Vector2)player.transform.position + approach * stopDistance;

        zyn.position = OffScreenPoint(stopPoint, enterFromBottom ? 3 : -1);
        zyn.gameObject.SetActive(true);

        // Walk in until Zyn reaches the stop point, facing the direction of travel.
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

        // Arrived: face the player, small beat.
        if (zynRenderer != null)
        {
            float toPlayerX = player.transform.position.x - zyn.position.x;
            if (Mathf.Abs(toPlayerX) > 0.01f)
            {
                zynRenderer.flipX = toPlayerX < 0f;
            }
        }

        yield return new WaitForSeconds(pauseAfterArrival);
    }

    // Zyn stands and waits. The question mark shows the whole time as a "talk to me"
    // beacon; the white outline appears only while the player is close enough to
    // interact. The interact key starts the introduction. One conversation, then done.
    private IEnumerator WaitForInteraction()
    {
        InteractableHighlight highlight = zyn.GetComponentInChildren<InteractableHighlight>();
        if (highlight == null)
        {
            Debug.LogWarning($"ZynIntroTrigger: no InteractableHighlight on '{zyn.name}' or " +
                             "its children, so no outline/question mark will show. Add the " +
                             "component to the same object that is in the Zyn field.");
        }

        while (true)
        {
            // Another trigger has summoned Zyn since — its dialogue takes over, ours is done.
            if (activeTrigger != this)
            {
                yield break;
            }

            bool inRange = Vector2.Distance(player.transform.position, zyn.position) <= interactRange;
            bool dialogueActive = DialogueManager.Instance.IsDialogueActive;
            bool canInteract = inRange && !dialogueActive;

            if (highlight != null)
            {
                highlight.SetShown(canInteract, !dialogueActive);
            }

            if (canInteract && InteractPressed())
            {
                if (highlight != null)
                {
                    highlight.SetShown(false, false);
                }

                bool dialogueFinished = false;
                DialogueManager.Instance.StartDialogue(speakerName, dialogueLines,
                    () => dialogueFinished = true);
                while (!dialogueFinished)
                {
                    yield return null;
                }

                if (stayAfterDialogue)
                {
                    // Zyn stays put; whoever listens for the conversation end owns it now.
                    if (activeTrigger == this)
                    {
                        activeTrigger = null;
                    }
                    OnConversationFinished?.Invoke();
                    yield break;
                }

                yield return WalkAway();
                OnConversationFinished?.Invoke();
                yield break;
            }

            yield return null;
        }
    }

    // After the conversation Zyn leaves: the player freezes again while Zyn walks off
    // toward a random screen edge, and is released once Zyn is out of view.
    private IEnumerator WalkAway()
    {
        player.SetMovementLocked(true);

        Vector2 exitPoint = OffScreenPoint(zyn.position);
        while ((Vector2)zyn.position != exitPoint)
        {
            float toTargetX = exitPoint.x - zyn.position.x;
            if (zynRenderer != null && Mathf.Abs(toTargetX) > 0.01f)
            {
                zynRenderer.flipX = toTargetX < 0f;
            }

            zyn.position = Vector2.MoveTowards(zyn.position, exitPoint, walkSpeed * Time.deltaTime);
            yield return null;
        }

        zyn.gameObject.SetActive(false);
        player.SetMovementLocked(false);

        if (activeTrigger == this)
        {
            activeTrigger = null;
        }
    }

    private void OnDestroy()
    {
        // Don't let a stale owner leak into the next scene (statics survive scene loads).
        if (activeTrigger == this)
        {
            activeTrigger = null;
        }
    }

    // Same key the dialogue box itself uses to advance (F by default).
    private static bool InteractPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               keyboard[DialogueManager.Instance.AdvanceKey].wasPressedThisFrame;
    }

    // A point just outside the camera view on a screen edge (0 left, 1 right, 2 top,
    // 3 bottom, -1 random), lined up with the given point so Zyn walks straight in
    // (or out) along one axis. Used for both the walk-in start point and the walk-away
    // exit point.
    private Vector2 OffScreenPoint(Vector2 stopPoint, int edge = -1)
    {
        Camera cam = Camera.main;
        if (cam == null)
        {
            // No camera to be "outside" of; just use a fixed distance away.
            return edge == 3 ? stopPoint + Vector2.down * 10f
                             : stopPoint + Random.insideUnitCircle.normalized * 10f;
        }

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        Vector2 camPos = cam.transform.position;

        switch (edge == -1 ? Random.Range(0, 4) : edge)
        {
            case 0: // left
                return new Vector2(camPos.x - halfWidth - offScreenPadding, stopPoint.y);
            case 1: // right
                return new Vector2(camPos.x + halfWidth + offScreenPadding, stopPoint.y);
            case 2: // top
                return new Vector2(stopPoint.x, camPos.y + halfHeight + offScreenPadding);
            default: // bottom
                return new Vector2(stopPoint.x, camPos.y - halfHeight - offScreenPadding);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(transform.position, tileSize);
    }
}
