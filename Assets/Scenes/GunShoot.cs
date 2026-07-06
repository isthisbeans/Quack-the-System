using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fires a bullet prefab on left mouse click, in the direction the gun is aiming.
/// Attach this to the same gun GameObject that has <see cref="GunAim"/>.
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

    private float nextFireTime;

    private void Update()
    {
        if (Mouse.current == null || bulletPrefab == null)
        {
            return;
        }

        // Don't shoot while the menu is open (clicks belong to the UI).
        if (MenuController.IsMenuOpen)
        {
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && Time.time >= nextFireTime )
        {
            Shoot();
            nextFireTime = Time.time + fireCooldown;
        }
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
    }
}
