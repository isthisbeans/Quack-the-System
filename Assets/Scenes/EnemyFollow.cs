using UnityEngine;

/// <summary>
/// Makes an enemy chase the player. The enemy becomes "aggroed" when the player comes
/// within <see cref="followRange"/>, or when it gets hit (call <see cref="Aggro"/>, which
/// <see cref="Target"/> does on damage). Once aggroed it keeps chasing even if the player
/// runs back out of range, stopping only when it gets within <see cref="stopDistance"/>.
///
/// The player is found automatically by its <see cref="PlayerMovement"/> component,
/// so no tag setup is required. You can also assign <see cref="target"/> by hand.
/// </summary>
public class EnemyFollow : MonoBehaviour
{
    [Tooltip("How far the player can be before the enemy notices and starts following.")]
    [SerializeField] private float followRange = 5f;

    [Tooltip("How close the enemy gets before it stops, so it doesn't overlap the player.")]
    [SerializeField] private float stopDistance = 0.75f;

    [Tooltip("Movement speed while chasing, in units per second.")]
    [SerializeField] private float moveSpeed = 2.5f;

    [Tooltip("Who to chase. Leave empty to find the player automatically.")]
    [SerializeField] private Transform target;

    private bool aggroed;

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
            return;
        }

        Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
        float distance = toTarget.magnitude;

        // Notice the player once they wander into range. After that we stay aggroed
        // and keep chasing even if they leave the range again.
        if (!aggroed && distance <= followRange)
        {
            aggroed = true;
        }

        // Not chasing yet, or close enough already — hold position.
        if (!aggroed || distance <= stopDistance)
        {
            return;
        }

        Vector2 step = toTarget.normalized * moveSpeed * Time.deltaTime;
        transform.position += (Vector3)step;
    }

    /// <summary>Start chasing the player regardless of distance (e.g. after being hit).</summary>
    public void Aggro()
    {
        aggroed = true;
    }

    // Draws the follow range in the editor so it's easy to tune.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, followRange);
    }
}
