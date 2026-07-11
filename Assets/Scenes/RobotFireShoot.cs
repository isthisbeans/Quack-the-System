using UnityEngine;

/// <summary>
/// Makes the robotFire enemy shoot bullets at the player. Once the player comes within
/// <see cref="attackRange"/>, the robot fires an <see cref="EnemyBullet"/> at them every
/// <see cref="fireCooldown"/> seconds. Bullets are built at runtime from
/// <see cref="bulletSprite"/>, so no prefab setup is needed — just assign the sprite.
///
/// This range is independent of <see cref="EnemyFollow"/>'s Attack Range (which controls
/// where the robot stops moving), so you can tune "starts shooting" and "stops walking"
/// separately. Attach to the same GameObject as <see cref="EnemyFollow"/>.
/// </summary>
public class RobotFireShoot : MonoBehaviour
{
    [Tooltip("Sprite used for the bullet. The bullet is created at runtime from this, no prefab needed.")]
    [SerializeField] private Sprite bulletSprite;

    [Tooltip("The player must be within this range for the robot to start shooting.")]
    [SerializeField] private float attackRange = 5f;

    [Tooltip("Seconds between shots.")]
    [SerializeField] private float fireCooldown = 1f;

    [Tooltip("Speed bullets travel at, in units per second.")]
    [SerializeField] private float bulletSpeed = 8f;

    [Tooltip("Hearts of damage dealt per bullet (0.5 = half a heart).")]
    [SerializeField] private float damage = 0.5f;

    [Tooltip("How close a bullet must pass to the player's center to count as a hit.")]
    [SerializeField] private float hitRadius = 0.4f;

    [Tooltip("Seconds before a bullet that missed despawns on its own.")]
    [SerializeField] private float bulletLifetime = 3f;

    [Tooltip("Scale applied to the bullet sprite, in case it renders too big or small.")]
    [SerializeField] private float bulletScale = 1f;

    [Tooltip("How far in front of the robot (toward the player) bullets spawn, so they " +
             "don't pop out of its center.")]
    [SerializeField] private float muzzleDistance = 0.5f;

    private Transform target;
    private float nextFireTime;
    private SpriteRenderer ownRenderer;

    /// <summary>
    /// Scales the time between shots. 1 = normal, 2 = twice as slow, 0.5 = twice as fast.
    /// <see cref="RobotFireBrain"/> uses this to shoot slowly while observing and faster
    /// once adapted. Without a brain it stays at 1 and behaves exactly as before.
    /// </summary>
    public float CooldownMultiplier { get; set; } = 1f;

    /// <summary>
    /// While true the robot holds fire (e.g. during the "Analyzing..." pause, or when a
    /// wall blocks line of sight). The range check still uses the player's real position.
    /// </summary>
    public bool ShootingPaused { get; set; }

    /// <summary>
    /// When set, bullets are aimed at this point instead of straight at the player.
    /// <see cref="RobotFireBrain"/> sets it to a predicted position once adapted.
    /// </summary>
    public Vector2? AimPointOverride { get; set; }

    /// <summary>Bullet travel speed, exposed so the brain can compute lead time.</summary>
    public float BulletSpeed => bulletSpeed;

    private void Start()
    {
        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        if (player != null)
        {
            target = player.transform;
        }

        // Used to copy sorting settings so bullets draw on the same layer as the robot.
        ownRenderer = GetComponent<SpriteRenderer>();

        if (bulletSprite == null)
        {
            Debug.LogWarning($"{name}: RobotFireShoot has no bullet sprite assigned, can't shoot.");
        }
    }

    private void Update()
    {
        if (target == null || bulletSprite == null)
        {
            return;
        }

        if (ShootingPaused)
        {
            return;
        }

        float distance = Vector2.Distance(transform.position, target.position);
        if (distance <= attackRange && Time.time >= nextFireTime)
        {
            Shoot();
            nextFireTime = Time.time + fireCooldown * Mathf.Max(0.05f, CooldownMultiplier);
        }
    }

    private void Shoot()
    {
        Vector2 aimPoint = AimPointOverride ?? (Vector2)target.position;
        Vector2 dir = (aimPoint - (Vector2)transform.position).normalized;
        Vector3 spawnPos = transform.position + (Vector3)(dir * muzzleDistance);

        var bulletObject = new GameObject("EnemyBullet");
        bulletObject.transform.position = spawnPos;
        bulletObject.transform.localScale = Vector3.one * bulletScale;

        var renderer = bulletObject.AddComponent<SpriteRenderer>();
        renderer.sprite = bulletSprite;
        if (ownRenderer != null)
        {
            // Draw just in front of the robot so bullets are never hidden behind it.
            renderer.sortingLayerID = ownRenderer.sortingLayerID;
            renderer.sortingOrder = ownRenderer.sortingOrder + 1;
        }

        var bullet = bulletObject.AddComponent<EnemyBullet>();
        bullet.Init(dir, bulletSpeed, damage, hitRadius, bulletLifetime);
    }

    // Draws the shooting range in the editor so it's easy to tune.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
