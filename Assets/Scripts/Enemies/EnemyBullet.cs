using UnityEngine;

/// <summary>
/// A projectile fired by an enemy at the player. Built at runtime by
/// <see cref="RobotFireShoot"/> from a plain sprite (no prefab needed), it flies in a
/// straight line and deals damage when it passes within <see cref="hitRadius"/> of the
/// player, then destroys itself. Range-based rather than collision-based because the
/// player has no Collider2D (same approach as <see cref="EnemyContactDamage"/>).
/// Despawns on its own after a lifetime so missed shots don't pile up.
/// </summary>
public class EnemyBullet : MonoBehaviour
{
    // Hostile shots glow red so they read as dangerous in the dark/fog.
    private static readonly Color GlowColor = new Color(1f, 0.35f, 0.25f);
    private const float GlowRadius = 2f;
    private const float GlowIntensity = 0.6f;

    private Vector2 velocity;
    private float damage;
    private float hitRadius;

    private Transform target;
    private PlayerHealth playerHealth;

    /// <summary>
    /// Configure and launch the bullet. Called by the shooter right after creating it.
    /// </summary>
    public void Init(Vector2 direction, float speed, float damage, float hitRadius, float lifetime)
    {
        velocity = direction.normalized * speed;
        this.damage = damage;
        this.hitRadius = hitRadius;

        // Point the sprite along its direction of travel.
        transform.right = direction;

        if (GetComponent<LightSource2D>() == null)
        {
            gameObject.AddComponent<LightSource2D>().Configure(GlowRadius, GlowIntensity, GlowColor);
        }

        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            target = player.transform;
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        Destroy(gameObject, lifetime);
    }

    private void Update()
    {
        transform.position += (Vector3)(velocity * Time.deltaTime);

        if (target == null || playerHealth == null)
        {
            return;
        }

        if (Vector2.Distance(transform.position, target.position) <= hitRadius)
        {
            // Ignored while the player is invulnerable, but the bullet still
            // connected, so it disappears either way.
            playerHealth.TakeDamage(damage);
            Destroy(gameObject);
        }
    }
}
