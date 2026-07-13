using UnityEngine;

/// <summary>
/// Damages the player when this enemy gets close enough to touch them. Works alongside
/// <see cref="EnemyFollow"/>: the enemy chases the player, and once it's within
/// <see cref="damageRange"/> it deals <see cref="damage"/> hearts. The player's own
/// invulnerability window (see <see cref="PlayerHealth"/>) controls how often hits land,
/// so this can safely check every frame. Attach to robotRed (or any contact enemy).
///
/// Range-based rather than collision-based because the player has no Collider2D.
/// </summary>
public class EnemyContactDamage : MonoBehaviour
{
    [Tooltip("Hearts of damage dealt per hit (0.5 = half a heart).")]
    [SerializeField] private float damage = 0.5f;

    [Tooltip("How close (in world units, center to center) counts as touching the player.")]
    [SerializeField] private float damageRange = 1f;

    /// <summary>Touch distance, exposed so <see cref="RobotRedBrain"/> can tell when a hit lands.</summary>
    public float DamageRange => damageRange;

    private Transform target;
    private PlayerHealth playerHealth;

    private void Start()
    {
        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            target = player.transform;
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        if (playerHealth == null)
        {
            Debug.LogWarning("EnemyContactDamage: player has no PlayerHealth, can't deal damage.");
        }
    }

    private void Update()
    {
        if (target == null || playerHealth == null)
        {
            return;
        }

        float distance = Vector2.Distance(transform.position, target.position);
        if (distance <= damageRange)
        {
            // Ignored while the player is invulnerable, which paces the damage.
            playerHealth.TakeDamage(damage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, damageRange);
    }
}
