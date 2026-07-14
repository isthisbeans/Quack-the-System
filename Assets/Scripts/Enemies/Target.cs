using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// A shootable target. Takes damage from <see cref="Bullet"/>s and is destroyed when
/// its health runs out. Attach this to robotRed (or any object that should be shootable).
/// Requires a Collider2D so bullets can hit it.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Target : MonoBehaviour
{
    [Tooltip("How much damage the target can take before it dies.")]
    [SerializeField] private float maxHealth = 3f;

    [Tooltip("Optional effect to spawn when the target dies (explosion, etc.).")]
    [SerializeField] private GameObject deathEffect;

    [Tooltip("Optional animation clip played on this target when it dies. " +
             "The target is destroyed once the clip finishes.")]
    [SerializeField] private AnimationClip deathAnimation;

    [Tooltip("Color the sprite flashes to when hit.")]
    [SerializeField] private Color hitFlashColor = Color.white;

    [Tooltip("How long the hit flash lasts, in seconds.")]
    [SerializeField] private float hitFlashDuration = 0.08f;

    /// <summary>Maximum health this target starts with.</summary>
    public float MaxHealth => maxHealth;

    /// <summary>Health remaining right now.</summary>
    public float CurrentHealth => health;

    /// <summary>Raised whenever the health value changes (e.g. for health bars).</summary>
    public event Action OnHealthChanged;

    /// <summary>Raised once when health reaches zero, just before the target is destroyed.</summary>
    public event Action OnDied;

    /// <summary>While true, all incoming damage is ignored (no flash, no aggro).</summary>
    public bool Invulnerable { get; set; }

    /// <summary>
    /// While true, health can reach zero without the target dying — it just stays at
    /// zero. Used by bosses that survive their first health bar (see IronjawAttack).
    /// </summary>
    public bool SuppressDeath { get; set; }

    private float health;
    private SpriteRenderer spriteRenderer;
    private Color baseColor = Color.white;
    private Coroutine flashRoutine;
    private bool isDead;
    private PlayableGraph deathGraph;

    private void Awake()
    {
        health = maxHealth;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
        }

        // Don't let bullet impacts shove the target around.
        if (TryGetComponent<Rigidbody2D>(out var rb))
        {
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        TryTakeHit(collision.collider);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryTakeHit(other);
    }

    private void TryTakeHit(Collider2D other)
    {
        if (other.TryGetComponent<Bullet>(out var bullet))
        {
            TakeDamage(bullet.Damage);
        }
    }

    public void TakeDamage(float amount)
    {
        if (isDead || Invulnerable)
        {
            return;
        }

        // Getting shot makes the enemy notice and chase the player, even from across the map.
        if (TryGetComponent<EnemyFollow>(out var follow))
        {
            follow.Aggro();
        }

        health = Mathf.Max(0f, health - amount);
        OnHealthChanged?.Invoke();

        if (health <= 0f && !SuppressDeath)
        {
            Die();
            return;
        }

        Flash();
    }

    /// <summary>
    /// Set health directly (clamped to 0..max), e.g. for a boss regenerating between
    /// phases. Never triggers death; use <see cref="TakeDamage"/> for lethal damage.
    /// </summary>
    public void SetHealth(float value)
    {
        health = Mathf.Clamp(value, 0f, maxHealth);
        OnHealthChanged?.Invoke();
    }

    private void Flash()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(hitFlashDuration);
        spriteRenderer.color = baseColor;
        flashRoutine = null;
    }

    private void Die()
    {
        isDead = true;
        OnDied?.Invoke();

        if (deathEffect != null)
        {
            Instantiate(deathEffect, transform.position, Quaternion.identity);
        }

        if (deathAnimation != null)
        {
            StartCoroutine(DeathAnimationRoutine());
            return;
        }

        Destroy(gameObject);
    }

    private IEnumerator DeathAnimationRoutine()
    {
        // The corpse shouldn't chase the player or soak up bullets while the clip plays.
        foreach (var col in GetComponents<Collider2D>())
        {
            col.enabled = false;
        }
        if (TryGetComponent<EnemyFollow>(out var follow))
        {
            follow.enabled = false;
        }
        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = baseColor;
            }
        }

        if (!TryGetComponent<Animator>(out var animator))
        {
            animator = gameObject.AddComponent<Animator>();
        }
        AnimationPlayableUtilities.PlayClip(animator, deathAnimation, out deathGraph);

        yield return new WaitForSeconds(deathAnimation.length);

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // Playable graphs aren't cleaned up with the GameObject.
        if (deathGraph.IsValid())
        {
            deathGraph.Destroy();
        }
    }
}
