using System.Collections;
using UnityEngine;

/// <summary>
/// Gives the Ironjaw croc its two attack movesets. Attacks are paced by a single shared
/// <see cref="attackCooldown"/>: whenever it's ready (and the player is within
/// <see cref="attackRange"/>), the croc picks one of its movesets at random:
///
/// 1. Tail whack — plays the swipe animation (CrocSwipeLeft or CrocSwipeRight, whichever
///    side the player is on). On the animation's hit frame the player takes
///    <see cref="tailDamage"/> if they're inside <see cref="splashRadius"/>, and lightning
///    bolts shoot out from the tail toward the player.
///
/// 2. Water bullet — spits a water bullet at the player.
///
/// Projectiles are built at runtime from sprites via <see cref="EnemyBullet"/>, so no
/// prefabs are needed. While the swipe animation plays, <see cref="IronjawFacing"/> is
/// paused so it doesn't overwrite the attack frames. Attach to the same GameObject as
/// the SpriteRenderer and IronjawFacing.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class IronjawAttack : MonoBehaviour
{
    [Header("Attack cycle")]
    [Tooltip("The player must be within this range for the croc to attack at all.")]
    [SerializeField] private float attackRange = 6f;

    [Tooltip("Seconds between attacks. Each time it's ready, a random moveset is used.")]
    [SerializeField] private float attackCooldown = 3f;

    [Header("Tail whack moveset")]
    [Tooltip("Swipe animation frames used when the player is on the croc's LEFT side.")]
    [SerializeField] private Sprite[] swipeLeftFrames;

    [Tooltip("Swipe animation frames used when the player is on the croc's RIGHT side.")]
    [SerializeField] private Sprite[] swipeRightFrames;

    [Tooltip("The whack damages the player if they're within this radius when it lands.")]
    [SerializeField] private float splashRadius = 2.5f;

    [Tooltip("Hearts of damage the tail whack deals (0.5 = half a heart).")]
    [SerializeField] private float tailDamage = 1f;

    [Tooltip("How long the whole swipe animation takes, in seconds.")]
    [SerializeField] private float swipeDuration = 0.6f;

    [Tooltip("Which animation frame (0-based) the whack actually lands on: splash damage " +
             "is dealt and lightning fires when this frame shows.")]
    [SerializeField] private int hitFrame = 2;

    [Header("Lightning (shoots from the tail during the whack)")]
    [SerializeField] private Sprite lightningSprite;

    [Tooltip("How many lightning bolts the whack releases.")]
    [SerializeField] private int lightningCount = 3;

    [Tooltip("Total fan angle (degrees) the bolts spread across, centered on the player.")]
    [SerializeField] private float lightningSpreadAngle = 40f;

    [Tooltip("Speed lightning bolts travel at, in units per second.")]
    [SerializeField] private float lightningSpeed = 7f;

    [Tooltip("Hearts of damage each lightning bolt deals.")]
    [SerializeField] private float lightningDamage = 0.5f;

    [Tooltip("How far behind the croc (away from the player) its tail is — where lightning spawns.")]
    [SerializeField] private float tailDistance = 0.8f;

    [Header("Water bullet moveset")]
    [SerializeField] private Sprite waterBulletSprite;

    [Tooltip("Speed water bullets travel at, in units per second.")]
    [SerializeField] private float waterBulletSpeed = 8f;

    [Tooltip("Hearts of damage each water bullet deals.")]
    [SerializeField] private float waterBulletDamage = 0.5f;

    [Tooltip("How far in front of the croc (toward the player) water bullets spawn.")]
    [SerializeField] private float muzzleDistance = 0.8f;

    [Header("Projectiles")]
    [Tooltip("Scale applied to projectile sprites, in case they render too big or small.")]
    [SerializeField] private float projectileScale = 2f;

    [Tooltip("How close a projectile must pass to the player's center to count as a hit.")]
    [SerializeField] private float projectileHitRadius = 0.4f;

    [Tooltip("Seconds before a projectile that missed despawns on its own.")]
    [SerializeField] private float projectileLifetime = 3f;

    private Transform target;
    private PlayerHealth playerHealth;
    private SpriteRenderer spriteRenderer;
    private IronjawFacing facing;

    private float nextAttackTime;
    private bool isSwiping;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        facing = GetComponent<IronjawFacing>();
    }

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
            Debug.LogWarning($"{name}: player has no PlayerHealth, attacks can't deal damage.");
        }
    }

    private void Update()
    {
        // One attack at a time: wait for the current swipe to finish.
        if (isSwiping || target == null)
        {
            return;
        }

        float distance = Vector2.Distance(transform.position, target.position);
        if (distance > attackRange || Time.time < nextAttackTime)
        {
            return;
        }

        // Cooldown is ready: pick a random moveset. If one is missing its sprites,
        // fall back to the other so the croc never just stands there.
        bool tailReady = swipeLeftFrames.Length > 0 && swipeRightFrames.Length > 0;
        bool waterReady = waterBulletSprite != null;
        if (!tailReady && !waterReady)
        {
            return;
        }

        bool useTail = Random.value < 0.5f;
        if (useTail && !tailReady)
        {
            useTail = false;
        }
        else if (!useTail && !waterReady)
        {
            useTail = true;
        }

        nextAttackTime = Time.time + attackCooldown;
        if (useTail)
        {
            StartCoroutine(TailWhack());
        }
        else
        {
            ShootWaterBullet();
        }
    }

    private IEnumerator TailWhack()
    {
        isSwiping = true;

        // Swipe toward whichever side the player is on.
        bool playerOnLeft = target.position.x < transform.position.x;
        Sprite[] frames = playerOnLeft ? swipeLeftFrames : swipeRightFrames;

        // Pause the facing script so it doesn't overwrite the attack frames.
        if (facing != null)
        {
            facing.enabled = false;
        }

        float frameTime = swipeDuration / frames.Length;
        int landFrame = Mathf.Clamp(hitFrame, 0, frames.Length - 1);

        for (int i = 0; i < frames.Length; i++)
        {
            if (frames[i] != null)
            {
                spriteRenderer.sprite = frames[i];
            }

            if (i == landFrame)
            {
                LandTailWhack();
            }

            yield return new WaitForSeconds(frameTime);
        }

        if (facing != null)
        {
            facing.enabled = true;
        }

        isSwiping = false;
    }

    /// <summary>The moment the whack connects: splash damage plus lightning from the tail.</summary>
    private void LandTailWhack()
    {
        if (target == null)
        {
            return;
        }

        Vector2 toPlayer = (Vector2)target.position - (Vector2)transform.position;

        if (playerHealth != null && toPlayer.magnitude <= splashRadius)
        {
            // Ignored while the player is invulnerable, which paces the damage.
            playerHealth.TakeDamage(tailDamage);
        }

        if (lightningSprite == null || lightningCount <= 0)
        {
            return;
        }

        // The tail sits opposite the player (the croc faces them), so bolts start
        // behind the croc and fan out toward the player.
        Vector2 aim = toPlayer.normalized;
        Vector3 tailPos = transform.position - (Vector3)(aim * tailDistance);

        for (int i = 0; i < lightningCount; i++)
        {
            // Spread the bolts evenly across the fan, centered on the player.
            float offset = lightningCount > 1
                ? Mathf.Lerp(-lightningSpreadAngle / 2f, lightningSpreadAngle / 2f, (float)i / (lightningCount - 1))
                : 0f;
            Vector2 dir = Quaternion.Euler(0f, 0f, offset) * aim;

            SpawnProjectile(lightningSprite, tailPos, dir, lightningSpeed, lightningDamage);
        }
    }

    private void ShootWaterBullet()
    {
        Vector2 dir = ((Vector2)target.position - (Vector2)transform.position).normalized;
        Vector3 spawnPos = transform.position + (Vector3)(dir * muzzleDistance);
        SpawnProjectile(waterBulletSprite, spawnPos, dir, waterBulletSpeed, waterBulletDamage);
    }

    private void SpawnProjectile(Sprite sprite, Vector3 position, Vector2 direction, float speed, float damage)
    {
        var projectileObject = new GameObject("IronjawProjectile");
        projectileObject.transform.position = position;
        projectileObject.transform.localScale = Vector3.one * projectileScale;

        var renderer = projectileObject.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        // Draw just in front of the croc so projectiles are never hidden behind it.
        renderer.sortingLayerID = spriteRenderer.sortingLayerID;
        renderer.sortingOrder = spriteRenderer.sortingOrder + 1;

        var bullet = projectileObject.AddComponent<EnemyBullet>();
        bullet.Init(direction, speed, damage, projectileHitRadius, projectileLifetime);
    }

    // Draws the attack ranges in the editor so they're easy to tune.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f); // orange
        Gizmos.DrawWireSphere(transform.position, splashRadius);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
