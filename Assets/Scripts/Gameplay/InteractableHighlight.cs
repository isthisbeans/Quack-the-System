using UnityEngine;

/// <summary>
/// Visual "you can interact with this" cue for any sprite: a white outline around it and
/// a small question mark gently bobbing above its head. Hidden until something calls
/// <see cref="SetShown"/> — <see cref="DialogueTrigger"/> does this automatically when
/// the player is in range.
///
/// Setup: add to the NPC/object (or anything with a SpriteRenderer on it or a child) and
/// drag a question mark sprite (e.g. retrocasino_925) into the Question Mark field.
///
/// The outline works like <see cref="WormHealer"/>'s: four solid-white copies of the
/// sprite offset up/down/left/right, drawn just behind it so only their edges peek out.
/// </summary>
public class InteractableHighlight : MonoBehaviour
{
    [Header("Outline")]
    [Tooltip("The sprite to outline. Found on this object or its children if left empty.")]
    [SerializeField] private SpriteRenderer target;

    [Tooltip("Colour of the outline.")]
    [SerializeField] private Color outlineColor = Color.white;

    [Tooltip("Outline thickness in world units.")]
    [SerializeField] private float outlineThickness = 0.06f;

    [Header("Question mark")]
    [Tooltip("Sprite shown above the head (e.g. retrocasino_925).")]
    [SerializeField] private Sprite questionMark;

    [Tooltip("Scale of the question mark. The retrocasino icons are tiny (100 pixels " +
             "per unit), so they need scaling up to match the 16 PPU world.")]
    [SerializeField] private float questionMarkScale = 5f;

    [Tooltip("Gap between the top of the sprite and the question mark, in world units.")]
    [SerializeField] private float headOffset = 0.15f;

    [Tooltip("How far the question mark bobs up and down.")]
    [SerializeField] private float bobAmount = 0.06f;

    [Tooltip("How fast the question mark bobs.")]
    [SerializeField] private float bobSpeed = 4f;

    private SpriteRenderer[] outlineRenderers;
    private SpriteRenderer markerRenderer;
    private bool outlineShown;
    private bool markerShown;

    private void Awake()
    {
        if (target == null)
        {
            target = GetComponentInChildren<SpriteRenderer>();
        }
        if (target == null)
        {
            Debug.LogWarning($"InteractableHighlight on '{name}': no SpriteRenderer found on " +
                             "this object or its children, highlight disabled.");
            return;
        }

        BuildOutline();
        BuildMarker();
    }

    /// <summary>Show or hide the outline and question mark together.</summary>
    public void SetShown(bool show)
    {
        SetShown(show, show);
    }

    /// <summary>
    /// Show or hide the outline and question mark independently, e.g. question mark as a
    /// permanent "talk to me" beacon and the outline only when close enough to interact.
    /// </summary>
    public void SetShown(bool outline, bool marker)
    {
        if (target == null || outlineRenderers == null)
        {
            return;
        }

        if (outlineShown != outline)
        {
            outlineShown = outline;
            foreach (SpriteRenderer outlineRenderer in outlineRenderers)
            {
                outlineRenderer.enabled = outline;
            }
        }

        if (markerShown != marker)
        {
            markerShown = marker;
            if (markerRenderer != null)
            {
                markerRenderer.enabled = marker;
            }
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            return;
        }

        // Keep the outline copies matched to the target's current animation frame.
        if (outlineShown)
        {
            foreach (SpriteRenderer outline in outlineRenderers)
            {
                outline.sprite = target.sprite;
                outline.flipX = target.flipX;
            }
        }

        // Bob the question mark above the top of the sprite.
        if (markerShown && markerRenderer != null && target.sprite != null)
        {
            float bob = Mathf.Sin(Time.time * bobSpeed) * bobAmount;
            float markerHalfHeight = markerRenderer.bounds.extents.y;
            float topOfHead = target.sprite.bounds.max.y * target.transform.lossyScale.y;
            markerRenderer.transform.position = target.transform.position +
                new Vector3(0f, topOfHead + headOffset + markerHalfHeight + bob, 0f);
        }
    }

    // Same trick as WormHealer: lift the target two sorting steps up and slot the white
    // copies just under it, so the outline draws above the ground but behind the sprite.
    private void BuildOutline()
    {
        Vector2[] directions =
        {
            Vector2.up, Vector2.down, Vector2.left, Vector2.right,
        };

        int baseOrder = target.sortingOrder;
        int outlineOrder = baseOrder + 1;
        target.sortingOrder = baseOrder + 2;

        Material outlineMaterial = null;
        Shader solidColor = Shader.Find("Sprites/SolidColor");
        if (solidColor != null)
        {
            outlineMaterial = new Material(solidColor);
        }
        else
        {
            Debug.LogWarning("InteractableHighlight: 'Sprites/SolidColor' shader not found; " +
                             "outline will show the sprite's own colours instead of solid white.");
        }

        outlineRenderers = new SpriteRenderer[directions.Length];
        for (int i = 0; i < directions.Length; i++)
        {
            var outlineObject = new GameObject("Outline");
            outlineObject.transform.SetParent(target.transform, false);
            outlineObject.transform.localPosition = directions[i] * outlineThickness;

            var outline = outlineObject.AddComponent<SpriteRenderer>();
            if (outlineMaterial != null)
            {
                outline.sharedMaterial = outlineMaterial;
            }
            outline.color = outlineColor;
            outline.sortingLayerID = target.sortingLayerID;
            outline.sortingOrder = outlineOrder;
            outline.enabled = false;

            outlineRenderers[i] = outline;
        }
    }

    private void BuildMarker()
    {
        if (questionMark == null)
        {
            Debug.LogWarning($"InteractableHighlight on '{name}': no Question Mark sprite " +
                             "assigned in the Inspector, so only the outline will show.");
            return;
        }

        var markerObject = new GameObject("QuestionMark");
        // Not parented to the target so the target's flipX/scale can't mirror or squash
        // it; LateUpdate keeps it positioned above the head instead.
        markerObject.transform.SetParent(transform, false);
        markerObject.transform.localScale = Vector3.one * questionMarkScale;

        markerRenderer = markerObject.AddComponent<SpriteRenderer>();
        markerRenderer.sprite = questionMark;
        markerRenderer.sortingLayerID = target.sortingLayerID;
        markerRenderer.sortingOrder = target.sortingOrder + 1;
        markerRenderer.enabled = false;
    }
}
