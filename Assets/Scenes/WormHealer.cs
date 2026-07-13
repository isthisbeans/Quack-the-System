using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A friendly worm that only shows up when the player is hurt. It appears at a random
/// spot near the player, crawls around the map on its own, and heals the player when
/// they stand close and press the interact key (E). Once it heals it burrows away again
/// until the next time the player is missing health. If the player wanders too far away
/// or the worm has gone unseen for too long, it burrows and resurfaces near the player —
/// but never while it's on camera, so it's never seen vanishing.
///
/// Attach to the Worm GameObject (needs a SpriteRenderer; a Rigidbody2D and Animator are
/// optional and used if present). Detection is range-based (center to center) because the
/// player has no Collider2D, matching <see cref="EnemyContactDamage"/>.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class WormHealer : MonoBehaviour
{
    [Header("Healing")]
    [Tooltip("Hearts restored when the player interacts (1 = one full heart).")]
    [SerializeField] private float healAmount = 1f;

    [Tooltip("How close the player must be (world units, center to center) to be healed.")]
    [SerializeField] private float healRange = 1.2f;

    [Tooltip("Key the player presses to be healed while near the worm.")]
    [SerializeField] private Key interactKey = Key.E;

    [Header("Appearing")]
    [Tooltip("Seconds the player must stay hurt before the worm shows up.")]
    [SerializeField] private float appearDelay = 2f;

    [Tooltip("The worm appears at a random point at least this far from the player.")]
    [SerializeField] private float minSpawnDistance = 3f;

    [Tooltip("...and at most this far from the player.")]
    [SerializeField] private float maxSpawnDistance = 7f;

    [Header("Relocating")]
    [Tooltip("If the player gets farther away than this (and the worm is off-screen), it " +
             "burrows and resurfaces near them.")]
    [SerializeField] private float maxPlayerDistance = 12f;

    [Tooltip("Seconds the worm can go unseen (off-screen) before burrowing to resurface " +
             "near the player. Seeing it resets the clock. 0 = never.")]
    [SerializeField] private float maxTimeVisible = 15f;

    [Tooltip("Seconds the worm stays burrowed before resurfacing after a relocate.")]
    [SerializeField] private float relocateDelay = 0.75f;

    [Header("Wandering")]
    [Tooltip("How fast the worm crawls, in world units per second.")]
    [SerializeField] private float wanderSpeed = 1.5f;

    [Tooltip("How far from where it appeared the worm roams.")]
    [SerializeField] private float wanderRadius = 3f;

    [Tooltip("Seconds before the worm picks a fresh spot to crawl toward.")]
    [SerializeField] private float retargetInterval = 2f;

    [Header("Obstacles")]
    [Tooltip("Layers the worm treats as solid: it won't surface inside them or crawl " +
             "into them. Triggers (pickups, dialogue tiles...) are always ignored.")]
    [SerializeField] private LayerMask obstacleMask = ~0;

    [Tooltip("Clearance the worm keeps from solid colliders, in world units (roughly " +
             "half the worm's size).")]
    [SerializeField] private float clearanceRadius = 0.25f;

    [Header("Interact outline")]
    [Tooltip("Colour of the outline that appears when the player is close enough to heal.")]
    [SerializeField] private Color outlineColor = Color.white;

    [Tooltip("Outline thickness in world units.")]
    [SerializeField] private float outlineThickness = 0.06f;

    private SpriteRenderer spriteRenderer;
    private Rigidbody2D rb;
    private Transform player;
    private PlayerHealth playerHealth;

    // Four white copies of the worm's sprite, offset up/down/left/right and drawn just
    // behind it, so only their edges peek out as an outline. Shown only while interactable.
    private SpriteRenderer[] outlineRenderers;

    private bool isVisible;
    private float appearTimer;
    private float visibleTimer;
    private Vector2 homePoint;
    private Vector2 wanderTarget;
    private float retargetTimer;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        BuildOutline();
    }

    private void Start()
    {
        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            player = playerMovement.transform;
            playerHealth = playerMovement.GetComponent<PlayerHealth>();
        }

        if (playerHealth == null)
        {
            Debug.LogWarning("WormHealer: no PlayerHealth found, the worm will stay hidden.");
        }

        // Start burrowed away; it only surfaces once the player takes damage.
        Hide();
    }

    private void Update()
    {
        if (playerHealth == null || player == null)
        {
            return;
        }

        if (isVisible)
        {
            // Burrow and resurface near the player if they wandered off or the worm has
            // gone unseen for too long — but never while it's on camera: watching it
            // vanish in plain sight looks like a bug. The timer measures continuous
            // off-screen time, so it resets whenever the player sees the worm.
            float playerDistance = Vector2.Distance(transform.position, player.position);
            if (spriteRenderer.isVisible)
            {
                visibleTimer = 0f;
            }
            else
            {
                visibleTimer += Time.deltaTime;
                bool tooFar = playerDistance > maxPlayerDistance;
                bool tooOld = maxTimeVisible > 0f && visibleTimer >= maxTimeVisible;
                if (tooFar || tooOld)
                {
                    Relocate();
                    return;
                }
            }

            Wander();

            // Show the outline (and allow healing) only while the player is in range.
            bool interactable = playerDistance <= healRange;
            SetOutlineShown(interactable);
            if (interactable)
            {
                TryHeal();
            }
        }
        else
        {
            WaitToAppear();
        }
    }

    // Count up while the player is hurt; surface once they've been hurt long enough.
    private void WaitToAppear()
    {
        bool isHurt = playerHealth.CurrentHealth < playerHealth.MaxHealth;
        if (!isHurt)
        {
            appearTimer = 0f;
            return;
        }

        appearTimer += Time.deltaTime;
        if (appearTimer >= appearDelay)
        {
            Appear();
        }
    }

    // Pop up at a random point ringed around the player: near enough to reach, far
    // enough that it isn't right on top of them — and never inside a wall or tree.
    // If every try lands in collision, stay burrowed; the appear timer is already
    // past the delay, so this simply retries next frame.
    private void Appear()
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            float distance = Random.Range(minSpawnDistance, maxSpawnDistance);
            Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            Vector2 candidate = (Vector2)player.position + offset;

            if (IsBlocked(candidate))
            {
                continue;
            }

            homePoint = candidate;
            transform.position = homePoint;
            wanderTarget = homePoint;
            retargetTimer = 0f;

            Show();
            return;
        }
    }

    // Crawl toward a random point near where it appeared, picking a new one whenever it
    // arrives or the retarget timer runs out.
    private void Wander()
    {
        retargetTimer -= Time.deltaTime;
        Vector2 pos = transform.position;

        if (retargetTimer <= 0f || Vector2.Distance(pos, wanderTarget) < 0.15f)
        {
            // Only accept a spot that is clear AND reachable in a straight crawl —
            // never a target behind (or inside) a wall or tree. If nothing suitable
            // comes up, stand still until the next retarget.
            wanderTarget = pos;
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector2 candidate = homePoint + Random.insideUnitCircle * wanderRadius;
                if (!IsBlocked(candidate) && !PathBlocked(pos, candidate))
                {
                    wanderTarget = candidate;
                    break;
                }
            }
            retargetTimer = retargetInterval;
        }

        Vector2 toTarget = wanderTarget - pos;
        Vector2 velocity = toTarget.sqrMagnitude > 0.0225f ? toTarget.normalized * wanderSpeed : Vector2.zero;

        if (rb != null)
        {
            rb.linearVelocity = velocity;
        }
        else
        {
            transform.position = Vector2.MoveTowards(pos, wanderTarget, wanderSpeed * Time.deltaTime);
        }

        // Face the way it's crawling.
        if (Mathf.Abs(toTarget.x) > 0.01f)
        {
            spriteRenderer.flipX = toTarget.x < 0f;
        }
    }

    // Burrow away, then resurface near the player after a short delay. Reuses the normal
    // appear flow (WaitToAppear), so if the player heals up in the meantime the worm
    // simply stays hidden.
    private void Relocate()
    {
        Hide();
        appearTimer = Mathf.Max(0f, appearDelay - relocateDelay);
    }

    // True when a solid (non-trigger) collider overlaps this point. Triggers don't
    // count: pickups, dialogue tiles and the like are all walkable.
    private bool IsBlocked(Vector2 point)
    {
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(point, clearanceRadius, obstacleMask))
        {
            if (!hit.isTrigger && !hit.transform.IsChildOf(transform))
            {
                return true;
            }
        }
        return false;
    }

    // True when a straight crawl from one point to the other would hit something solid.
    private bool PathBlocked(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float length = delta.magnitude;
        if (length < 0.001f)
        {
            return false;
        }

        foreach (RaycastHit2D hit in Physics2D.CircleCastAll(
                     from, clearanceRadius, delta / length, length, obstacleMask))
        {
            if (!hit.collider.isTrigger && !hit.collider.transform.IsChildOf(transform))
            {
                return true;
            }
        }
        return false;
    }

    // Called only while the player is already in range (see Update).
    private void TryHeal()
    {
        if (Keyboard.current == null || !Keyboard.current[interactKey].wasPressedThisFrame)
        {
            return;
        }

        playerHealth.Heal(healAmount);
        Hide();
    }

    // Create the four offset copies once, parented to the worm so they follow it around.
    private void BuildOutline()
    {
        Vector2[] directions =
        {
            Vector2.up, Vector2.down, Vector2.left, Vector2.right,
        };

        // The outline must draw ABOVE the ground (which shares the worm's sorting order
        // on the Default layer) but BEHIND the worm itself. There's no room below the
        // worm's current order, so lift the worm up and slot the outline just under it:
        //   ground (baseOrder)  <  outline (baseOrder+1)  <  worm (baseOrder+2)
        int baseOrder = spriteRenderer.sortingOrder;
        int outlineOrder = baseOrder + 1;
        spriteRenderer.sortingOrder = baseOrder + 2;

        // A material that paints the sprite a solid colour (masked by its alpha) instead
        // of just tinting it, so the outline can actually be pure white. Shared by all
        // four copies; each renderer still supplies its own animation frame as _MainTex.
        Material outlineMaterial = null;
        Shader solidColor = Shader.Find("Sprites/SolidColor");
        if (solidColor != null)
        {
            outlineMaterial = new Material(solidColor);
        }
        else
        {
            Debug.LogWarning("WormHealer: 'Sprites/SolidColor' shader not found; outline " +
                             "will show the worm's own colours instead of a solid outline.");
        }

        outlineRenderers = new SpriteRenderer[directions.Length];
        for (int i = 0; i < directions.Length; i++)
        {
            var outlineObject = new GameObject("Outline");
            outlineObject.transform.SetParent(transform, false);
            outlineObject.transform.localPosition = directions[i] * outlineThickness;

            var outline = outlineObject.AddComponent<SpriteRenderer>();
            if (outlineMaterial != null)
            {
                outline.sharedMaterial = outlineMaterial;
            }
            outline.color = outlineColor;
            outline.sortingLayerID = spriteRenderer.sortingLayerID;
            outline.sortingOrder = outlineOrder;
            outline.enabled = false;

            outlineRenderers[i] = outline;
        }
    }

    // Toggle the outline, keeping each copy matched to the worm's current animation frame.
    private void SetOutlineShown(bool shown)
    {
        if (outlineRenderers == null)
        {
            return;
        }

        foreach (SpriteRenderer outline in outlineRenderers)
        {
            outline.enabled = shown;
            if (shown)
            {
                outline.sprite = spriteRenderer.sprite;
                outline.flipX = spriteRenderer.flipX;
                outline.color = outlineColor;
            }
        }
    }

    private void Show()
    {
        isVisible = true;
        visibleTimer = 0f;
        spriteRenderer.enabled = true;
        if (rb != null)
        {
            rb.simulated = true;
        }
    }

    private void Hide()
    {
        isVisible = false;
        appearTimer = 0f;
        spriteRenderer.enabled = false;
        SetOutlineShown(false);
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.simulated = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, healRange);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, maxPlayerDistance);
    }
}
