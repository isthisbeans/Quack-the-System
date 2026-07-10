using UnityEngine;

/// <summary>
/// Turns the Ironjaw croc to face the player by swapping its sprite between the eight
/// CrocRotation directions. Every frame it measures the angle to the player and picks
/// the closest of the eight compass directions (each covering a 45° slice).
///
/// Assign one sprite per direction in the Inspector — if a direction shows the wrong
/// frame, just swap the sprites around. The player is found automatically by its
/// <see cref="PlayerMovement"/> component, or assign <see cref="target"/> by hand.
/// Attach to the same GameObject as the SpriteRenderer.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class IronjawFacing : MonoBehaviour
{
    [Header("Direction sprites")]
    [SerializeField] private Sprite up;
    [SerializeField] private Sprite upRight;
    [SerializeField] private Sprite right;
    [SerializeField] private Sprite downRight;
    [SerializeField] private Sprite down;
    [SerializeField] private Sprite downLeft;
    [SerializeField] private Sprite left;
    [SerializeField] private Sprite upLeft;

    [Tooltip("Who to face. Leave empty to find the player automatically.")]
    [SerializeField] private Transform target;

    [Tooltip("Don't turn while the player is closer than this, so the croc doesn't " +
             "flicker between directions when they stand on top of it.")]
    [SerializeField] private float minTurnDistance = 0.1f;

    private SpriteRenderer spriteRenderer;
    private Sprite[] directionSprites;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();

        // Ordered counter-clockwise from east, matching how the angle is computed:
        // index = round(angle / 45°), with 0° = right and 90° = up.
        directionSprites = new[] { right, upRight, up, upLeft, left, downLeft, down, downRight };
    }

    private void Start()
    {
        if (target == null)
        {
            // Only the player has a PlayerMovement, so this reliably finds them.
            PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
            if (player != null)
            {
                target = player.transform;
            }
        }
    }

    private void Update()
    {
        if (target == null)
        {
            return;
        }

        Vector2 toTarget = (Vector2)target.position - (Vector2)transform.position;
        if (toTarget.magnitude < minTurnDistance)
        {
            return;
        }

        // Angle of the player from the croc: 0° = east, counter-clockwise. Rounding
        // to the nearest 45° slice picks one of the eight compass directions.
        float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
        int index = Mathf.RoundToInt(angle / 45f);
        index = (index % 8 + 8) % 8; // wrap negatives so -45° becomes slice 7

        Sprite sprite = directionSprites[index];
        if (sprite != null)
        {
            spriteRenderer.sprite = sprite;
        }
    }
}
