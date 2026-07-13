using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Rotates a gun so it always points toward the mouse cursor.
/// Attach this to a gun GameObject that is a child of the player.
/// The gun should be positioned slightly offset from the player so it pivots
/// around the player as the cursor moves.
/// </summary>
public class GunAim : MonoBehaviour
{
    [Tooltip("Camera used to convert the cursor's screen position into the world. Defaults to Camera.main.")]
    [SerializeField] private Camera aimCamera;

    [Tooltip("The point the gun rotates around. Defaults to this object's parent (the player), or itself.")]
    [SerializeField] private Transform pivot;

    [Tooltip("Sprite to flip vertically so the gun isn't upside-down when aiming left.")]
    [SerializeField] private SpriteRenderer gunSprite;

    [Tooltip("The player's SpriteRenderer. Used to draw the gun in front of / behind the player based on aim.")]
    [SerializeField] private SpriteRenderer playerSprite;

    [Tooltip("The player's Animator. Used to tell which way the duck is facing. Defaults to the pivot's Animator.")]
    [SerializeField] private Animator playerAnimator;

    // Runs every time the gun is equipped (Item enables this behaviour), not just once:
    // a gun carried into the next level still references the previous scene's camera and
    // player, all destroyed by then — every lookup below re-finds what has gone null.
    private void OnEnable()
    {
        if (aimCamera == null)
        {
            aimCamera = Camera.main;
        }

        if (pivot == null)
        {
            pivot = transform.parent != null ? transform.parent : transform;
        }

        if (gunSprite == null)
        {
            gunSprite = GetComponent<SpriteRenderer>();
        }

        if (playerSprite == null && pivot != null)
        {
            playerSprite = pivot.GetComponent<SpriteRenderer>();
        }

        if (playerAnimator == null && pivot != null)
        {
            playerAnimator = pivot.GetComponent<Animator>();
        }
    }

    private void Update()
    {
        if (aimCamera == null || Mouse.current == null)
        {
            return;
        }

        // Convert the cursor's screen position into world space (2D, so z is on the gun's plane).
        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        Vector3 mouseWorld = aimCamera.ScreenToWorldPoint(mouseScreen);

        // Direction from the pivot to the cursor.
        Vector2 aimDir = (Vector2)mouseWorld - (Vector2)pivot.position;
        if (aimDir.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float angle = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);

        // Flip the gun sprite vertically when aiming left so it stays upright.
        if (gunSprite != null)
        {
            gunSprite.flipY = Mathf.Abs(angle) > 90f;
        }

        // Draw the gun behind the player while the duck is facing away (the duckback / "Up"
        // animation), otherwise keep it in front.
        if (gunSprite != null && playerSprite != null && playerAnimator != null)
        {
            // Use the live input while walking, otherwise the last-faced direction while idle.
            bool walking = playerAnimator.GetBool("isWalking");
            float faceX = walking ? playerAnimator.GetFloat("InputX") : playerAnimator.GetFloat("LastInputX");
            float faceY = walking ? playerAnimator.GetFloat("InputY") : playerAnimator.GetFloat("LastInputY");

            // Facing back = straight up only (no horizontal component, so diagonals don't count).
            bool facingBack = faceY > 0f && Mathf.Abs(faceX) < 0.01f;

            gunSprite.sortingLayerID = playerSprite.sortingLayerID;
            gunSprite.sortingOrder = playerSprite.sortingOrder + (facingBack ? -1 : 1);
        }
    }
}
