using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Makes an enemy chase the player. The enemy becomes "aggroed" when the player comes
/// within <see cref="followRange"/>, or when it gets hit (call <see cref="Aggro"/>, which
/// <see cref="Target"/> does on damage). Once aggroed it keeps chasing even if the player
/// runs back out of range, stopping only when the player enters its <see cref="attackRange"/>
/// to switch into attack mode.
///
/// A curious-but-not-yet-provoked enemy gives up: if it started chasing only because the
/// player wandered close (never actually attacked), it loses interest and stops once the
/// player gets more than <see cref="giveUpRange"/> away. But an enemy that has been hit
/// stays relentless and never gives up.
///
/// The player is found automatically by its <see cref="PlayerMovement"/> component,
/// so no tag setup is required. You can also assign <see cref="target"/> by hand.
/// </summary>
public class EnemyFollow : MonoBehaviour
{
    [Tooltip("How far the player can be before the enemy notices and starts following.")]
    [SerializeField] private float followRange = 5f;

    [Tooltip("The player must get this close for the enemy to stop and switch into attack mode.")]
    [SerializeField] private float attackRange = 1.5f;

    [Tooltip("A never-attacked enemy loses interest and stops chasing once the player gets " +
             "this far away. Should be larger than Follow Range. Ignored once the enemy is hit.")]
    [SerializeField] private float giveUpRange = 8f;

    [Tooltip("Movement speed while chasing, in units per second.")]
    [SerializeField] private float moveSpeed = 2.5f;

    [Tooltip("Who to chase. Leave empty to find the player automatically.")]
    [SerializeField] private Transform target;

    private bool aggroed;

    /// <summary>
    /// True while the target is within <see cref="attackRange"/>. Used internally to stop
    /// moving so the robot holds still (idle) while its attack animation plays.
    /// </summary>
    public bool InAttackRange { get; private set; }

    /// <summary>
    /// True once the enemy has noticed the player (entered follow range) and is actively
    /// hunting. The animator driver (<see cref="RobotFireAnimator"/>) reads this to turn on
    /// attack mode — the robot activates when this flips true and deactivates when it flips
    /// false. Mirrors <see cref="aggroed"/>.
    /// </summary>
    public bool IsAggroed => aggroed;

    // Once the enemy has actually been attacked it hunts the player forever and never
    // gives up, no matter how far they run.
    private bool provoked;

    private void Start()
    {
        if (target == null)
        {
            // Only the player has a PlayerMovement, so this reliably finds them.
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            if (player != null)
            {
                target = player.transform;
            }
        }
    }

    private void Update()
    {
        if (target == null)
        {
            InAttackRange = false;
            return;
        }

        Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
        float distance = toTarget.magnitude;

        // Close enough to attack — the animator driver reads this to enter attack mode.
        InAttackRange = distance <= attackRange;

        // Notice the player once they wander into range.
        if (!aggroed && distance <= followRange)
        {
            aggroed = true;
        }

        // An enemy that hasn't been attacked only follows so far: if the player outruns
        // it past the give-up range, it loses interest and settles down again. A provoked
        // enemy skips this and keeps hunting no matter what.
        if (aggroed && !provoked && distance > giveUpRange)
        {
            aggroed = false;
        }


        // The only reason to stop is to attack: hold position once the player is in attack
        // range so the robot stays put (idle) and its attack animation can play.
        if (!aggroed || InAttackRange)
        {
            return;
        }

        Vector2 step = toTarget.normalized * moveSpeed * Time.deltaTime;
        transform.position += (Vector3)step;
    }

    /// <summary>
    /// Start chasing the player regardless of distance (e.g. after being hit) and never
    /// give up again.
    /// </summary>
    public void Aggro()
    {
        aggroed = true;
        provoked = true;
    }

    // Draws the follow and give-up ranges in the editor so they're easy to tune.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, followRange);

        Gizmos.color = new Color(1f, 0.5f, 0f); // orange
        Gizmos.DrawWireSphere(transform.position, giveUpRange);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
