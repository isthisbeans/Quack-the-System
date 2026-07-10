using System;
using System.Collections;
using UnityEngine;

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

    private float health;
    private SpriteRenderer spriteRenderer;
    private Color baseColor = Color.white;
    private Coroutine flashRoutine;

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
        // Getting shot makes the enemy notice and chase the player, even from across the map.
        if (TryGetComponent<EnemyFollow>(out var follow))
        {
            follow.Aggro();
        }

        health = Mathf.Max(0f, health - amount);
        OnHealthChanged?.Invoke();

        if (health <= 0f)
        {
            Die();
            return;
        }

        Flash();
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
        OnDied?.Invoke();

        if (deathEffect != null)
        {
            Instantiate(deathEffect, transform.position, Quaternion.identity);
        }
        Destroy(gameObject);
    }
}
