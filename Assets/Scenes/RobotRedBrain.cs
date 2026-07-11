using UnityEngine;

/// <summary>
/// The melee robotRed's "learning AI", the close-range counterpart of
/// <see cref="RobotFireBrain"/>. It starts as a dumb chaser, but landing a hit gives it
/// the data it needs to fight smarter:
///
///   Attack  - Normal behaviour: <see cref="EnemyFollow"/> chases and
///             <see cref="EnemyContactDamage"/> hurts the player on touch.
///   Analyze - Triggered by its first landed hit. Stands still showing "Analyzing..."
///             (contact damage is off during the pause).
///   Adapt   - Fights hit-and-run: charges in, and after each touch steps back out to a
///             safe distance instead of face-tanking. While adapted it also watches the
///             player's bullets and strafes sideways to dodge ones heading its way.
///
/// Kill it before it finishes analyzing and it never adapts. Once adapted it stays
/// adapted — it has learned.
///
/// Attach to the robotRed GameObject next to <see cref="EnemyFollow"/> and
/// <see cref="EnemyContactDamage"/>. From Analyze onward it disables EnemyFollow and
/// moves the transform directly, so a movement-based animator keeps working.
/// </summary>
[RequireComponent(typeof(EnemyContactDamage))]
public class RobotRedBrain : MonoBehaviour
{
    private enum State { Attack, Analyze, Adapt }

    // Once adapted, the robot alternates between charging in and backing off.
    private enum AdaptMode { Approach, Retreat }

    [Header("Analyze")]
    [Tooltip("Seconds the 'Analyzing...' pause lasts after the first landed hit.")]
    [SerializeField] private float analyzeDuration = 1.5f;

    [Tooltip("Text shown above the robot while analyzing.")]
    [SerializeField] private string analyzeText = "Analyzing...";

    [Tooltip("Text flashed above the robot when it finishes adapting. Empty to disable.")]
    [SerializeField] private string adaptedText = "Adapted!";

    [Tooltip("Seconds the adapted text stays visible.")]
    [SerializeField] private float adaptedTextDuration = 1.2f;

    [Header("Adapt - hit and run")]
    [Tooltip("Movement speed once adapted, in units per second (both charging and retreating).")]
    [SerializeField] private float adaptMoveSpeed = 3f;

    [Tooltip("After landing a hit, the robot backs off until it's this far from the player.")]
    [SerializeField] private float retreatDistance = 3f;

    [Header("Adapt - bullet dodging")]
    [Tooltip("Player bullets closer than this are considered for dodging.")]
    [SerializeField] private float dodgeRadius = 4f;

    [Tooltip("A bullet whose flight path passes within this distance of the robot " +
             "triggers a dodge. Roughly the robot's half-width plus some margin.")]
    [SerializeField] private float dodgeClearance = 0.75f;

    [Tooltip("Sidestep speed while dodging a bullet, in units per second.")]
    [SerializeField] private float dodgeSpeed = 4.5f;

    private EnemyFollow follow;
    private EnemyContactDamage contactDamage;
    private EnemyStatusText statusText;
    private Transform player;

    private State state = State.Attack;
    private AdaptMode adaptMode = AdaptMode.Approach;
    private float analyzeEndTime;

    private void Awake()
    {
        follow = GetComponent<EnemyFollow>();
        contactDamage = GetComponent<EnemyContactDamage>();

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

        switch (state)
        {
            case State.Attack:
                TickAttack();
                break;
            case State.Analyze:
                TickAnalyze();
                break;
            case State.Adapt:
                TickAdapt();
                break;
        }
    }

    // Touch distance, matching what EnemyContactDamage counts as a hit.
    private float HitRange => contactDamage.DamageRange;

    private float DistanceToPlayer => Vector2.Distance(transform.position, player.position);

    private void TickAttack()
    {
        // EnemyFollow does the chasing; the brain just waits for the first landed hit.
        // Touching the player is the "data collection" that kicks off the analysis.
        if (DistanceToPlayer <= HitRange)
        {
            state = State.Analyze;
            analyzeEndTime = Time.time + analyzeDuration;
            statusText.Show(analyzeText, analyzeDuration);

            // Stand still and stop hurting the player while thinking it over.
            if (follow != null)
            {
                follow.enabled = false;
            }
            contactDamage.enabled = false;
        }
    }

    private void TickAnalyze()
    {
        if (Time.time < analyzeEndTime)
        {
            return;
        }

        state = State.Adapt;
        adaptMode = AdaptMode.Retreat; // It just hit the player, so start by backing off.
        contactDamage.enabled = true;

        if (!string.IsNullOrEmpty(adaptedText))
        {
            statusText.Show(adaptedText, adaptedTextDuration);
        }
    }

    private void TickAdapt()
    {
        // Dodging an incoming bullet takes priority over everything else this frame.
        if (TryDodgeBullet())
        {
            return;
        }

        float distance = DistanceToPlayer;
        if (distance < 0.001f)
        {
            return;
        }
        Vector2 dirToPlayer = ((Vector2)player.position - (Vector2)transform.position) / distance;

        if (adaptMode == AdaptMode.Approach)
        {
            transform.position += (Vector3)(dirToPlayer * adaptMoveSpeed * Time.deltaTime);
            if (distance <= HitRange)
            {
                // Contact damage lands the hit; immediately break off instead of lingering.
                adaptMode = AdaptMode.Retreat;
            }
        }
        else
        {
            transform.position -= (Vector3)(dirToPlayer * adaptMoveSpeed * Time.deltaTime);
            if (distance >= retreatDistance)
            {
                adaptMode = AdaptMode.Approach;
            }
        }
    }

    /// <summary>
    /// Looks for a player bullet on a collision course and sidesteps it. Returns true if
    /// the robot spent this frame dodging. A bullet is dodged when it's inside
    /// <see cref="dodgeRadius"/>, flying toward the robot, and its flight line passes
    /// within <see cref="dodgeClearance"/> of the robot's center.
    /// </summary>
    private bool TryDodgeBullet()
    {
        foreach (Bullet bullet in FindObjectsByType<Bullet>(FindObjectsSortMode.None))
        {
            Vector2 toRobot = (Vector2)transform.position - (Vector2)bullet.transform.position;
            float bulletDistance = toRobot.magnitude;
            if (bulletDistance > dodgeRadius || bulletDistance < 0.001f)
            {
                continue;
            }

            if (!bullet.TryGetComponent<Rigidbody2D>(out var rb))
            {
                continue;
            }
            Vector2 bulletDir = rb.linearVelocity.normalized;
            if (bulletDir == Vector2.zero || Vector2.Dot(bulletDir, toRobot / bulletDistance) <= 0f)
            {
                continue; // Standing still or flying away — not a threat.
            }

            // Perpendicular offset of the robot from the bullet's flight line. Small
            // offset = the bullet would hit; its sign says which side to escape toward.
            Vector2 perp = new Vector2(-bulletDir.y, bulletDir.x);
            float offset = Vector2.Dot(perp, toRobot);
            if (Mathf.Abs(offset) > dodgeClearance)
            {
                continue; // Already going to miss.
            }

            float side = offset >= 0f ? 1f : -1f;
            transform.position += (Vector3)(perp * side * dodgeSpeed * Time.deltaTime);
            return true;
        }

        return false;
    }

    // Draws the retreat distance and dodge radius in the editor so they're easy to tune.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, retreatDistance);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, dodgeRadius);
    }
}
