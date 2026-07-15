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
/// Before any of that, the croc can hold a short intro dialogue: it waits without
/// attacking until the player first comes within <see cref="introTriggerRange"/>, speaks
/// its <see cref="introLines"/> through the <see cref="DialogueManager"/>, and only then
/// starts the fight (after <see cref="introGraceDelay"/> seconds of mercy). Until the
/// dialogue is dismissed the croc is immune to damage, so the fight can't start early.
///
/// The fight has two phases: when its first health bar (read from the <see cref="Target"/>
/// on this GameObject) is fully depleted, the croc survives instead of dying — it holds
/// fire, speaks its <see cref="phase2Lines"/>, visibly regenerates back to full health
/// over <see cref="phase2RegenDuration"/> seconds, takes on a tell-tale tint and comes
/// back meaner — faster attacks, quicker projectiles, more lightning, and a fan of water
/// bullets. Depleting the second bar kills it for real.
///
/// Projectiles are built at runtime from sprites via <see cref="EnemyBullet"/>, so no
/// prefabs are needed. While the swipe animation plays, <see cref="IronjawFacing"/> is
/// paused so it doesn't overwrite the attack frames. Attach to the same GameObject as
/// the SpriteRenderer and IronjawFacing.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class IronjawAttack : MonoBehaviour
{
    [Header("Intro dialogue")]
    [Tooltip("Speak once before the fight starts. The croc doesn't attack until the " +
             "player has come close and the dialogue has been dismissed.")]
    [SerializeField] private bool playIntroDialogue = true;

    [Tooltip("The player must be within this range (world units) to trigger the intro.")]
    [SerializeField] private float introTriggerRange = 8f;

    [Tooltip("Name shown in the dialogue box while the croc speaks.")]
    [SerializeField] private string introSpeakerName = "Ironjaw";

    [Tooltip("What the croc says before attacking, one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] introLines =
    {
        "Well, well. The little duck waddled all the way into my pond.",
        "The System feeds me well for guarding this place. You? You're just dessert.",
        "Come closer, featherball. Let's see if you float.",
    };

    [Tooltip("Seconds after the dialogue closes before the first attack can land.")]
    [SerializeField] private float introGraceDelay = 1f;

    [Tooltip("The croc can't be damaged until the intro dialogue has been dismissed.")]
    [SerializeField] private bool immuneBeforeIntro = true;

    [Header("Phase 2")]
    [Tooltip("The croc survives its first health bar: when it's fully depleted, phase 2 " +
             "starts and the bar regenerates to full. Off = single-phase fight. Needs a " +
             "Target component on this GameObject for its health.")]
    [SerializeField] private bool enablePhase2 = true;

    [Tooltip("Seconds the phase 2 regeneration takes to climb back to full health. The " +
             "boss health bar animates up along with it.")]
    [SerializeField] private float phase2RegenDuration = 2.5f;

    [Tooltip("What the croc says between the phases, one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] phase2Lines =
    {
        "CRACK. You actually dented my hide, duck.",
        "The System paid for my armor. The mercy was my own idea...",
        "...and I just cancelled it. The pond gets HUNGRY now.",
    };

    [Tooltip("Attack cooldown is multiplied by this in phase 2 (0.6 = attacks ~40% more often).")]
    [SerializeField] private float phase2CooldownMultiplier = 0.6f;

    [Tooltip("Lightning and water bullet speed are multiplied by this in phase 2.")]
    [SerializeField] private float phase2ProjectileSpeedMultiplier = 1.3f;

    [Tooltip("Extra lightning bolts per tail whack in phase 2.")]
    [SerializeField] private int phase2ExtraLightning = 2;

    [Tooltip("Water bullets per spit in phase 2, fired as a fan (1 = same as phase 1).")]
    [SerializeField] private int phase2WaterBulletCount = 3;

    [Tooltip("Total fan angle (degrees) the phase 2 water bullets spread across.")]
    [SerializeField] private float phase2WaterFanAngle = 30f;

    [Tooltip("Tint applied to the croc's sprite in phase 2, as a visual tell.")]
    [SerializeField] private Color phase2Tint = new Color(1f, 0.55f, 0.55f);

    [Tooltip("Seconds after the phase 2 dialogue closes before the next attack can come.")]
    [SerializeField] private float phase2GraceDelay = 1f;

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
    private Target bossHealth;

    private float nextAttackTime;
    private bool isSwiping;
    private bool introStarted;
    private bool introFinished;

    // Triggered = health has crossed the threshold (transition underway).
    // Active = the dialogue has played and the buffs are live.
    private bool phase2Triggered;
    private bool phase2Active;

    /// <summary>
    /// True once the croc is ready to fight: the intro dialogue has been dismissed (or is
    /// disabled). <see cref="BossHealthBar"/> waits for this before showing itself.
    /// </summary>
    public bool IntroDone => !playIntroDialogue || introFinished;

    /// <summary>
    /// True from the moment the first health bar is depleted, i.e. as soon as the phase 2
    /// transition (dialogue + regeneration) begins. <see cref="BossMusic"/> watches this
    /// to switch to the phase 2 track.
    /// </summary>
    public bool InPhase2 => phase2Triggered;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        facing = GetComponent<IronjawFacing>();
        bossHealth = GetComponent<Target>();

        if (bossHealth == null && enablePhase2)
        {
            Debug.LogWarning($"{name}: no Target component, the phase 2 trigger can't " +
                             "read health — the fight stays in phase 1.");
        }

        if (bossHealth != null)
        {
            // Shots bounce off until the croc has had its say.
            bossHealth.Invulnerable = immuneBeforeIntro && playIntroDialogue;

            // The first health bar emptying starts phase 2 instead of killing the croc.
            bossHealth.SuppressDeath = enablePhase2;
        }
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

        // No attacking until the croc has had its say.
        if (playIntroDialogue && !introFinished)
        {
            TryStartIntro();
            return;
        }

        // First health bar emptied: stop fighting, speak, refill, and come back meaner.
        if (!phase2Triggered && enablePhase2 && bossHealth != null
            && bossHealth.CurrentHealth <= 0f)
        {
            phase2Triggered = true;
            StartCoroutine(EnterPhase2());
        }

        // No attacks while the phase transition (waiting + dialogue) is playing out.
        if (phase2Triggered && !phase2Active)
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

    // Speak once when the player first comes close, then unlock attacking when the
    // dialogue is dismissed.
    private void TryStartIntro()
    {
        if (introStarted)
        {
            return;
        }

        // Nothing to say: skip straight to the fight.
        if (introLines == null || introLines.Length == 0)
        {
            introFinished = true;
            DropIntroImmunity();
            return;
        }

        if (Vector2.Distance(transform.position, target.position) > introTriggerRange)
        {
            return;
        }

        // Someone else is talking (e.g. a level intro) — try again next frame.
        if (DialogueManager.Instance.IsDialogueActive)
        {
            return;
        }

        introStarted = true;
        DialogueManager.Instance.StartDialogue(introSpeakerName, introLines, () =>
        {
            introFinished = true;
            DropIntroImmunity();

            // A moment of mercy before the first attack.
            nextAttackTime = Time.time + introGraceDelay;
        });
    }

    // Talk's over — the hide can be dented now.
    private void DropIntroImmunity()
    {
        if (bossHealth != null)
        {
            bossHealth.Invulnerable = false;
        }
    }

    // The mid-fight break: let a swipe in the air land first, hold fire, speak, refill
    // the health bar, then come back faster and nastier.
    private IEnumerator EnterPhase2()
    {
        // At zero health but not dead: nothing can hurt it during the transition.
        bossHealth.Invulnerable = true;

        while (isSwiping || DialogueManager.Instance.IsDialogueActive)
        {
            yield return null;
        }

        if (phase2Lines != null && phase2Lines.Length > 0)
        {
            bool done = false;
            DialogueManager.Instance.StartDialogue(introSpeakerName, phase2Lines,
                () => done = true);
            while (!done)
            {
                yield return null;
            }
        }

        // The second health bar: health climbs back to full while the boss bar
        // animates up with it.
        float start = bossHealth.CurrentHealth;
        float duration = Mathf.Max(0.01f, phase2RegenDuration);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            bossHealth.SetHealth(Mathf.Lerp(start, bossHealth.MaxHealth, t / duration));
            yield return null;
        }
        bossHealth.SetHealth(bossHealth.MaxHealth);

        // This bar is the last one: depleting it now kills the croc for real.
        bossHealth.SuppressDeath = false;
        bossHealth.Invulnerable = false;

        // The buffs. Serialized values are mutated in place — fine for a fight that
        // only ever escalates once and ends with the scene.
        attackCooldown *= phase2CooldownMultiplier;
        lightningSpeed *= phase2ProjectileSpeedMultiplier;
        waterBulletSpeed *= phase2ProjectileSpeedMultiplier;
        lightningCount += phase2ExtraLightning;
        spriteRenderer.color = phase2Tint;

        phase2Active = true;

        // A beat of mercy before the storm.
        nextAttackTime = Time.time + phase2GraceDelay;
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
        Vector2 aim = ((Vector2)target.position - (Vector2)transform.position).normalized;

        // Phase 1 spits one bullet; phase 2 a whole fan, centered on the player.
        int count = phase2Active ? Mathf.Max(1, phase2WaterBulletCount) : 1;
        for (int i = 0; i < count; i++)
        {
            float offset = count > 1
                ? Mathf.Lerp(-phase2WaterFanAngle / 2f, phase2WaterFanAngle / 2f, (float)i / (count - 1))
                : 0f;
            Vector2 dir = Quaternion.Euler(0f, 0f, offset) * aim;

            Vector3 spawnPos = transform.position + (Vector3)(dir * muzzleDistance);
            SpawnProjectile(waterBulletSprite, spawnPos, dir, waterBulletSpeed, waterBulletDamage);
        }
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

        if (playIntroDialogue)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireSphere(transform.position, introTriggerRange);
        }
    }
}
