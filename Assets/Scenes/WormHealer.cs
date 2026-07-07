using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A friendly worm that only shows up when the player is hurt. It appears at a random
/// spot near the player, crawls around the map on its own, and heals the player when
/// they stand close and press the interact key (E). Once it heals it burrows away again
/// until the next time the player is missing health.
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

    [Header("Wandering")]
    [Tooltip("How fast the worm crawls, in world units per second.")]
    [SerializeField] private float wanderSpeed = 1.5f;

    [Tooltip("How far from where it appeared the worm roams.")]
    [SerializeField] private float wanderRadius = 3f;

    [Tooltip("Seconds before the worm picks a fresh spot to crawl toward.")]
    [SerializeField] private float retargetInterval = 2f;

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
            Wander();

            // Show the outline (and allow healing) only while the player is in range.
            bool interactable = Vector2.Distance(transform.position, player.position) <= healRange;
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
    // enough that it isn't right on top of them.
    private void Appear()
    {
        float angle = Random.value * Mathf.PI * 2f;
        float distance = Random.Range(minSpawnDistance, maxSpawnDistance);
        Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;

        homePoint = (Vector2)player.position + offset;
        transform.position = homePoint;
        wanderTarget = homePoint;
        retargetTimer = 0f;

        Show();
    }

    // Crawl toward a random point near where it appeared, picking a new one whenever it
    // arrives or the retarget timer runs out.
    private void Wander()
    {
        retargetTimer -= Time.deltaTime;
        Vector2 pos = transform.position;

        if (retargetTimer <= 0f || Vector2.Distance(pos, wanderTarget) < 0.15f)
        {
            wanderTarget = homePoint + Random.insideUnitCircle * wanderRadius;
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
    }
}
