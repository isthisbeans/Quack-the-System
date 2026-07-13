using UnityEngine;

/// <summary>
/// Drives the robotFire enemy's Animator through its blend-tree parameters so it plays the
/// Walk blend tree while moving and the Idle blend tree when stopped, each facing the right way.
///
/// Parameters set every frame:
///   InputX / InputY        - current move direction, feeds the Walk blend tree.
///   LastInputX / LastInputY - last direction actually moved, feeds the Idle blend tree so a
///                             stopped enemy keeps facing the way it last walked.
///   isWalking (bool)        - true while moving, switches between the Walk and Idle trees.
///
/// Movement is measured from how far the transform moves each frame, so this works with
/// <see cref="EnemyFollow"/> (which moves the transform directly) and needs no Rigidbody.
/// Attach it to the same GameObject as the Animator. If your parameter names differ, adjust
/// them in the Inspector.
/// </summary>
[RequireComponent(typeof(Animator))]
public class RobotFireAnimator : MonoBehaviour
{
    [Tooltip("Animator to drive. Defaults to the one on this GameObject.")]
    [SerializeField] private Animator animator;

    [Tooltip("Enemy chase behaviour, used to know when the player is in attack range. " +
             "Defaults to the one on this GameObject.")]
    [SerializeField] private EnemyFollow enemyFollow;

    [Tooltip("Minimum speed (units/second) before the enemy counts as walking rather than idle.")]
    [SerializeField] private float moveThreshold = 0.05f;

    [Header("Animator parameter names")]
    [SerializeField] private string inputXParam = "InputX";
    [SerializeField] private string inputYParam = "InputY";
    [SerializeField] private string lastInputXParam = "LastInputX";
    [SerializeField] private string lastInputYParam = "LastInputY";
    [SerializeField] private string IsWalkingParam = "IsWalking";
    [SerializeField] private string attackModeParam = "AttackMode";

    private Vector3 lastPosition;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
        }

        if (enemyFollow == null)
        {
            enemyFollow = GetComponent<EnemyFollow>();
        }

        lastPosition = transform.position;
    }

    private void Update()
    {
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;

        // deltaTime is 0 on the very first frame and while paused; guard the divide.
        float speed = Time.deltaTime > 0f ? delta.magnitude / Time.deltaTime : 0f;
        bool moving = speed >= moveThreshold;

        // Normalized direction so the blend trees get clean -1..1 values; zero when idle.
        Vector2 dir = moving ? ((Vector2)delta).normalized : Vector2.zero;

        animator.SetFloat(inputXParam, dir.x);
        animator.SetFloat(inputYParam, dir.y);
        animator.SetBool(IsWalkingParam, moving);

        // Attack mode is on the whole time the robot is hunting the player (from when it
        // notices them in follow range). Turning it on/off drives the activate/deactivate
        // transitions; the robot only enters it once per activation, on the rising edge.
        animator.SetBool(attackModeParam, enemyFollow != null && enemyFollow.IsAggroed);

        // Only remember facing while actually moving, so Idle keeps the last real direction.
        if (moving)
        {
            animator.SetFloat(lastInputXParam, dir.x);
            animator.SetFloat(lastInputYParam, dir.y);
        }
    }
}
