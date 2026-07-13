using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Tracks the player's health, measured in hearts (1.0 = one full heart, 0.5 = half a heart).
/// Damage is ignored during a short invulnerability window after each hit so the player
/// isn't drained instantly while an enemy stays in contact.
/// Other scripts (like the heart UI) listen to <see cref="OnHealthChanged"/> to refresh.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("How many full hearts the player starts with / can hold.")]
    [SerializeField] private int maxHearts = 3;

    [Tooltip("Seconds of invulnerability after taking a hit.")]
    [SerializeField] private float invulnerabilityTime = 1f;

    [Tooltip("Color the player flashes to when hit.")]
    [SerializeField] private Color hitFlashColor = Color.red;

    [Tooltip("How long the hit flash lasts, in seconds.")]
    [SerializeField] private float hitFlashDuration = 0.1f;

    /// <summary>Maximum health, in hearts.</summary>
    public float MaxHealth => maxHearts;

    /// <summary>Current health, in hearts.</summary>
    public float CurrentHealth { get; private set; }

    /// <summary>True while the player can't be damaged (just got hit).</summary>
    public bool IsInvulnerable => invulnTimer > 0f;

    /// <summary>Raised whenever the health value changes (damage or heal).</summary>
    public event Action OnHealthChanged;

    /// <summary>Raised once when health reaches zero.</summary>
    public event Action OnDied;

    private float invulnTimer;
    private bool isDead;

    private SpriteRenderer spriteRenderer;
    private Color baseColor = Color.white;
    private Coroutine flashRoutine;

    private void Awake()
    {
        CurrentHealth = maxHearts;

        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
        }
    }

    private void Update()
    {
        if (invulnTimer > 0f)
        {
            invulnTimer -= Time.deltaTime;
        }
    }

    /// <summary>Deal <paramref name="amount"/> hearts of damage. No effect while invulnerable or dead.</summary>
    public void TakeDamage(float amount)
    {
        if (amount <= 0f || IsInvulnerable || isDead)
        {
            return;
        }

        CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
        invulnTimer = invulnerabilityTime;
        OnHealthChanged?.Invoke();
        Flash();

        if (CurrentHealth <= 0f)
        {
            isDead = true;
            OnDied?.Invoke();
            Die();
        }
    }

    /// <summary>Restore <paramref name="amount"/> hearts, never above the maximum.</summary>
    public void Heal(float amount)
    {
        if (amount <= 0f || isDead)
        {
            return;
        }

        CurrentHealth = Mathf.Min(maxHearts, CurrentHealth + amount);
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
        Debug.Log($"{name} died.");

        // Stop the player from moving once dead. Extend this with a game-over
        // screen, respawn, scene reload, etc. as the game grows.
        if (TryGetComponent<PlayerMovement>(out var movement))
        {
            movement.enabled = false;
        }
    }
}
