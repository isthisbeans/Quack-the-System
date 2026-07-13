using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The robotFire's "learning AI". Ties into the game's message that AI gets more effective
/// as it gathers data: the robot studies the player before it becomes dangerous.
///
/// Three states:
///   Observe - Watches the player while it has line of sight, shooting slowly.
///             Progress only accumulates while the robot can actually see the player.
///   Analyze - Short pause showing "Analyzing...". Holds fire while it crunches the
///             recorded movement data.
///   Adapt   - Aims ahead of the player (predicts movement from the recorded velocity),
///             fires faster, and strafes side to side while keeping a preferred distance.
///
/// If the player breaks line of sight (or kills the robot) before analysis completes, the
/// observation progress resets and the robot never reaches Adapt. Once adapted it stays
/// adapted — it has learned.
///
/// Attach to the robotFire GameObject next to <see cref="RobotFireShoot"/> and
/// <see cref="EnemyFollow"/>. It drives the shoot component through its public hooks and
/// takes over movement from EnemyFollow once adapted (disables it and moves the transform
/// directly, so <see cref="RobotFireAnimator"/> keeps animating correctly).
/// </summary>
[RequireComponent(typeof(RobotFireShoot))]
public class RobotFireBrain : MonoBehaviour
{
    private enum State { Observe, Analyze, Adapt }

    [Header("Observe")]
    [Tooltip("Seconds the robot must watch the player (with line of sight) before analyzing.")]
    [SerializeField] private float observeDuration = 4f;

    [Tooltip("The player must be within this range for observation to progress.")]
    [SerializeField] private float observeRange = 7f;

    [Tooltip("Fire cooldown is multiplied by this while observing (2 = shoots half as often).")]
    [SerializeField] private float observeCooldownMultiplier = 2f;

    [Tooltip("Layers that block the robot's view of the player (walls etc.).")]
    [SerializeField] private LayerMask obstacleMask = Physics2D.DefaultRaycastLayers;

    [Header("Analyze")]
    [Tooltip("Seconds the 'Analyzing...' pause lasts. The robot holds fire during it.")]
    [SerializeField] private float analyzeDuration = 1.5f;

    [Tooltip("Text shown above the robot while analyzing.")]
    [SerializeField] private string analyzeText = "Analyzing...";

    [Tooltip("Text flashed above the robot when it finishes adapting. Empty to disable.")]
    [SerializeField] private string adaptedText = "Adapted!";

    [Tooltip("Seconds the adapted text stays visible.")]
    [SerializeField] private float adaptedTextDuration = 1.2f;

    [Header("Adapt")]
    [Tooltip("Fire cooldown multiplier once adapted (0.5 = shoots twice as fast).")]
    [SerializeField] private float adaptCooldownMultiplier = 0.5f;

    [Tooltip("How strongly shots lead the player's movement. 0 = aim straight at them, " +
             "1 = perfect prediction. Keep below 1 so it feels smart but stays dodgeable.")]
    [Range(0f, 1f)]
    [SerializeField] private float predictionStrength = 0.75f;

    [Tooltip("Distance the robot tries to keep from the player once adapted.")]
    [SerializeField] private float preferredDistance = 3.5f;

    [Tooltip("Slack around the preferred distance where the robot doesn't bother correcting.")]
    [SerializeField] private float distanceDeadzone = 0.5f;

    [Tooltip("Movement speed while adapted, in units per second.")]
    [SerializeField] private float adaptMoveSpeed = 3f;

    [Tooltip("Seconds between strafe direction flips (left <-> right).")]
    [SerializeField] private float strafeSwitchTime = 1.25f;

    // How far back the movement recording looks when estimating the player's velocity.
    private const float SampleWindow = 0.4f;

    private RobotFireShoot shoot;
    private EnemyFollow follow;
    private Transform player;

    private State state = State.Observe;
    private float observeProgress;
    private float analyzeEndTime;

    private float strafeSign = 1f;
    private float nextStrafeFlip;

    // Recent (time, position) samples of the player, used to estimate their velocity.
    private readonly Queue<(float time, Vector2 pos)> samples = new();
    private Vector2 playerVelocity;

    private EnemyStatusText statusText;

    private void Awake()
    {
        shoot = GetComponent<RobotFireShoot>();
        follow = GetComponent<EnemyFollow>();

        statusText = GetComponent<EnemyStatusText>();
        if (statusText == null)
        {
            statusText = gameObject.AddComponent<EnemyStatusText>();
        }
    }

    private void Start()
    {
        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement pm = FindAnyObjectByType<PlayerMovement>();
        if (pm != null)
        {
            player = pm.transform;
        }
    }

    private void Update()
    {
        if (player == null)
        {
            return;
        }

        RecordPlayerMovement();

        bool hasLineOfSight = HasLineOfSight();

        // Never shoot through walls, and hold fire during the analyzing pause.
        shoot.ShootingPaused = !hasLineOfSight || state == State.Analyze;

        switch (state)
        {
            case State.Observe:
                TickObserve(hasLineOfSight);
                break;
            case State.Analyze:
                TickAnalyze(hasLineOfSight);
                break;
            case State.Adapt:
                TickAdapt();
                break;
        }
    }

    private void TickObserve(bool hasLineOfSight)
    {
        shoot.CooldownMultiplier = observeCooldownMultiplier;

        // Losing sight of the player wipes the progress — the data went stale.
        if (!hasLineOfSight)
        {
            observeProgress = 0f;
            return;
        }

        bool engaged = follow == null || follow.IsAggroed;
        bool inRange = Vector2.Distance(transform.position, player.position) <= observeRange;
        if (!engaged || !inRange)
        {
            return; // Out of range just pauses progress, it doesn't reset it.
        }

        observeProgress += Time.deltaTime;
        if (observeProgress >= observeDuration)
        {
            state = State.Analyze;
            analyzeEndTime = Time.time + analyzeDuration;
            statusText.Show(analyzeText, analyzeDuration);
        }
    }

    private void TickAnalyze(bool hasLineOfSight)
    {
        // Break line of sight mid-analysis and the robot never adapts: back to square one.
        if (!hasLineOfSight)
        {
            state = State.Observe;
            observeProgress = 0f;
            statusText.Hide();
            return;
        }

        if (Time.time >= analyzeEndTime)
        {
            state = State.Adapt;
            shoot.CooldownMultiplier = adaptCooldownMultiplier;

            // Take over movement: strafing and distance-keeping replace plain chasing.
            if (follow != null)
            {
                follow.enabled = false;
            }

            if (!string.IsNullOrEmpty(adaptedText))
            {
                statusText.Show(adaptedText, adaptedTextDuration);
            }
        }
    }

    private void TickAdapt()
    {
        Vector2 toPlayer = (Vector2)player.position - (Vector2)transform.position;
        float distance = toPlayer.magnitude;
        if (distance < 0.001f)
        {
            return;
        }
        Vector2 dirToPlayer = toPlayer / distance;

        // Lead the shot: aim where the player will be when the bullet arrives.
        float travelTime = distance / Mathf.Max(0.01f, shoot.BulletSpeed);
        shoot.AimPointOverride = (Vector2)player.position
                                 + playerVelocity * travelTime * predictionStrength;

        // Strafe side to side, flipping direction on a timer.
        if (Time.time >= nextStrafeFlip)
        {
            strafeSign = -strafeSign;
            nextStrafeFlip = Time.time + strafeSwitchTime;
        }
        Vector2 strafe = new Vector2(-dirToPlayer.y, dirToPlayer.x) * strafeSign;

        // Drift toward the preferred distance: approach when too far, back off when too close.
        float error = distance - preferredDistance;
        Vector2 correction = Mathf.Abs(error) > distanceDeadzone
            ? dirToPlayer * Mathf.Sign(error)
            : Vector2.zero;

        Vector2 move = (strafe + correction).normalized;
        transform.position += (Vector3)(move * adaptMoveSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Keeps a short rolling window of the player's positions and derives their velocity
    /// from it. This is the "data" the robot gathers — prediction quality comes straight
    /// from having watched the player move.
    /// </summary>
    private void RecordPlayerMovement()
    {
        float now = Time.time;
        samples.Enqueue((now, player.position));
        while (samples.Count > 1 && now - samples.Peek().time > SampleWindow)
        {
            samples.Dequeue();
        }

        var oldest = samples.Peek();
        float dt = now - oldest.time;
        playerVelocity = dt > 0.01f ? ((Vector2)player.position - oldest.pos) / dt : Vector2.zero;
    }

    /// <summary>
    /// True when nothing solid stands between the robot and the player. Hits on the robot's
    /// or the player's own colliders (if any) are ignored.
    /// </summary>
    private bool HasLineOfSight()
    {
        RaycastHit2D[] hits = Physics2D.LinecastAll(transform.position, player.position, obstacleMask);
        foreach (RaycastHit2D hit in hits)
        {
            Transform t = hit.collider.transform;
            if (t != transform && !t.IsChildOf(transform) && t != player && !t.IsChildOf(player))
            {
                return false;
            }
        }
        return true;
    }

    // Draws the observe range and, once adapted, the preferred distance in the editor.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, observeRange);

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, preferredDistance);
    }
}
