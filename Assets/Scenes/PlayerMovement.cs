using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField]private float moveSpeed = 5f;
    [SerializeField]private float dashSpeed = 20f;
    [SerializeField]private float dashDuration = 0.15f;
    [SerializeField]private float dashCooldown = 0.5f;

    [Tooltip("Trail that only emits while dashing. Optional.")]
    [SerializeField]private TrailRenderer dashTrail;

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private Animator animator;

    private Vector2 lastMoveDir = Vector2.down;
    private bool isDashing;
    private bool canDash = true;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

        // Physics impacts (bullets, bumping walls) should never spin the duck.
        rb.freezeRotation = true;

        if (dashTrail != null)
        {
            dashTrail.emitting = false;
        }
    }

    // Update is called once per frame
    void Update()
    {
        // While dashing the dash coroutine drives the velocity, so don't override it here.
        if (!isDashing)
        {
            rb.linearVelocity = moveInput * moveSpeed;
        }
    }

    public void Move(InputAction.CallbackContext context){
        animator.SetBool("isWalking", true);

        if (context.canceled)
        {
            animator.SetBool("isWalking", false);
            animator.SetFloat("LastInputX", moveInput.x);
            animator.SetFloat("LastInputY", moveInput.y);
        }

        moveInput = context.ReadValue<Vector2>();
        animator.SetFloat("InputX", moveInput.x);
        animator.SetFloat("InputY", moveInput.y);

        // Remember the latest direction we were actually moving in so we can dash that way.
        if (moveInput.sqrMagnitude > 0.01f)
        {
            lastMoveDir = moveInput.normalized;
        }
    }

    public void Dash(InputAction.CallbackContext context){
        if (context.performed && canDash && !isDashing)
        {
            StartCoroutine(DashRoutine());
        }
    }

    private IEnumerator DashRoutine()
    {
        isDashing = true;
        canDash = false;

        // Dash in the current move direction, or the last direction we faced if standing still.
        Vector2 dashDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : lastMoveDir;
        rb.linearVelocity = dashDir * dashSpeed;

        if (dashTrail != null)
        {
            dashTrail.emitting = true;
        }

        yield return new WaitForSeconds(dashDuration);

        isDashing = false;

        if (dashTrail != null)
        {
            dashTrail.emitting = false;
        }

        yield return new WaitForSeconds(dashCooldown);

        canDash = true;
    }
}
