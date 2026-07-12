using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// A mine that damages the player when touched, plays an explosion animation,
/// then removes itself. Drag your explosion AnimationClip into the
/// "Explosion Animation" slot in the Inspector — no Animator Controller needed.
///
/// Range-based rather than collision-based because the player has no Collider2D
/// (same approach as <see cref="EnemyContactDamage"/>).
/// </summary>
public class Mine : MonoBehaviour
{
    [Tooltip("Hearts of damage dealt by the explosion (0.5 = half a heart).")]
    [SerializeField] private float damage = 1f;

    [Tooltip("Explosion animation clip played when the mine goes off.")]
    [SerializeField] private AnimationClip explosionAnimation;

    [Tooltip("How close (in world units, center to center) counts as touching the mine.")]
    [SerializeField] private float triggerRange = 0.6f;

    private Transform target;
    private PlayerHealth playerHealth;
    private bool exploded;
    private PlayableGraph graph;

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
            Debug.LogWarning("Mine: player has no PlayerHealth, can't kill them.");
        }
    }

    private void Update()
    {
        if (exploded || target == null || playerHealth == null)
        {
            return;
        }

        // Wait out any invulnerability window (e.g. from a recent enemy hit) before
        // going off, so the one-shot explosion never fizzles harmlessly.
        if (playerHealth.IsInvulnerable)
        {
            return;
        }

        if (Vector2.Distance(transform.position, target.position) <= triggerRange)
        {
            Explode();
        }
    }

    private void Explode()
    {
        exploded = true;
        playerHealth.TakeDamage(damage);

        if (explosionAnimation != null)
        {
            // Play the clip directly through the Playables API so a plain clip
            // works without building an Animator Controller for it.
            if (!TryGetComponent<Animator>(out var animator))
            {
                animator = gameObject.AddComponent<Animator>();
            }
            AnimationPlayableUtilities.PlayClip(animator, explosionAnimation, out graph);
            Destroy(gameObject, explosionAnimation.length);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (graph.IsValid())
        {
            graph.Destroy();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, triggerRange);
    }
}
