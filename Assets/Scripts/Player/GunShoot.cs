using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fires a bullet prefab on left mouse click, in the direction the gun is aiming.
/// Attach this to the same gun GameObject that has <see cref="GunAim"/>.
///
/// The gun holds a magazine of <see cref="magazineSize"/> bullets: each shot uses one,
/// firing stops at zero, and the player presses <see cref="reloadKey"/> (R) to refill.
/// <see cref="AmmoUI"/> listens to <see cref="OnAmmoChanged"/> to draw the bullets.
/// </summary>
public class GunShoot : MonoBehaviour
{
    [Tooltip("The projectile prefab to spawn. Should have a Rigidbody2D and the Bullet component.")]
    [SerializeField] private Bullet bulletPrefab;

    [Tooltip("Where bullets spawn from. Defaults to this object's position. Place at the gun's muzzle.")]
    [SerializeField] private Transform muzzle;

    [Tooltip("Speed bullets are launched at, in units per second.")]
    [SerializeField] private float bulletSpeed = 20f;

    [Tooltip("Minimum seconds between shots.")]
    [SerializeField] private float fireCooldown = 0.15f;

    [Header("Ammo")]
    [Tooltip("Bullets in a full magazine.")]
    [SerializeField] private int magazineSize = 5;

    [Tooltip("Seconds it takes to reload a full magazine.")]
    [SerializeField] private float reloadTime = 1f;

    [Tooltip("Key that reloads the magazine.")]
    [SerializeField] private Key reloadKey = Key.R;

    /// <summary>Bullets in a full magazine.</summary>
    public int MagazineSize => magazineSize;

    /// <summary>Bullets left in the current magazine.</summary>
    public int CurrentAmmo { get; private set; }

    /// <summary>True while a reload is in progress (can't fire).</summary>
    public bool IsReloading { get; private set; }

    /// <summary>Raised whenever the ammo count or reload state changes.</summary>
    public event Action OnAmmoChanged;

    private float nextFireTime;

    private void Awake()
    {
        CurrentAmmo = magazineSize;
    }

    private void Update()
    {
        if (Mouse.current == null || bulletPrefab == null)
        {
            return;
        }

        // Don't shoot or reload while the menu, death screen, level finished screen,
        // a dialogue box, or the Two Buttons One Truth quiz is open (input belongs to
        // a mini-game is open (input belongs to the UI — clicking a button or dragging
        // a data chip shouldn't also fire the gun).
        // the UI — clicking Retry or an answer button shouldn't also fire the gun).
        if (MenuController.IsMenuOpen || DeathUI.IsDeathScreenOpen ||
            LevelExitDoor.IsLevelFinishedOpen || TwoButtonsOneTruthController.IsSessionOpen ||
            DialogueManager.IsAnyDialogueActive || KeyDataTrainingController.IsSessionOpen)
        {
            return;
        }

        if (Keyboard.current != null && Keyboard.current[reloadKey].wasPressedThisFrame)
        {
            StartReload();
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= nextFireTime
            && !IsReloading && CurrentAmmo > 0)
        {
            Shoot();
            nextFireTime = Time.time + fireCooldown;
        }
    }

    /// <summary>Begin reloading, unless already reloading or the magazine is already full.</summary>
    public void StartReload()
    {
        if (IsReloading || CurrentAmmo >= magazineSize)
        {
            return;
        }
        StartCoroutine(ReloadRoutine());
    }

    private IEnumerator ReloadRoutine()
    {
        IsReloading = true;
        OnAmmoChanged?.Invoke();

        yield return new WaitForSeconds(reloadTime);

        CurrentAmmo = magazineSize;
        IsReloading = false;
        OnAmmoChanged?.Invoke();
    }

    private void Shoot()
    {
        // The gun is rotated so its local right (+X) points toward the cursor.
        Vector2 dir = transform.right;
        Transform spawn = muzzle != null ? muzzle : transform;

        Bullet bullet = Instantiate(bulletPrefab, spawn.position, Quaternion.identity);
        bullet.transform.right = dir;

        // The bullet spawns inside the shooter, so ignore the shooter's own
        // colliders (the gun's pickup trigger and the player's body) or it
        // would explode instantly and shove the player around.
        if (bullet.TryGetComponent<Collider2D>(out var bulletCollider))
        {
            foreach (Collider2D ownerCollider in GetComponentsInParent<Collider2D>())
            {
                Physics2D.IgnoreCollision(bulletCollider, ownerCollider);
            }
        }

        if (bullet.TryGetComponent<Rigidbody2D>(out var rb))
        {
            rb.linearVelocity = dir * bulletSpeed;
        }

        CurrentAmmo--;
        OnAmmoChanged?.Invoke();
    }
}
