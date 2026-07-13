using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A boss health bar shown across the screen, with the boss's name above it. The Canvas
/// and bar images are built at runtime (same approach as <see cref="HeartsUI"/>), so no
/// manual UI setup is needed — attach this to the boss, next to its <see cref="Target"/>
/// component, and style everything from the Inspector:
///
///   - Placement: top or bottom of the screen, padding, and bar size.
///   - Style: optional sprites for the frame and fill (drawn ones look best; sprites with
///     a 9-slice border are sliced automatically), or plain colors when left empty.
///   - Drain: the fill can glide down smoothly or snap instantly.
///   - Label: toggle the name, pick a font, size and color.
///
/// The bar stays hidden until the player gets within <see cref="showRange"/> of the boss
/// (the fight starting), then tracks the boss's health and disappears when it dies.
/// </summary>
[RequireComponent(typeof(Target))]
public class BossHealthBar : MonoBehaviour
{
    public enum ScreenEdge
    {
        Top,
        Bottom,
    }

    [Header("Boss")]
    [Tooltip("The health source to display. Defaults to the Target on this GameObject.")]
    [SerializeField] private Target bossTarget;

    [Tooltip("Name shown above the bar.")]
    [SerializeField] private string bossName = "Ironjaw";

    [Tooltip("The bar appears once the player gets this close to the boss.")]
    [SerializeField] private float showRange = 8f;

    [Header("Placement")]
    [Tooltip("Which edge of the screen the bar sits on.")]
    [SerializeField] private ScreenEdge screenEdge = ScreenEdge.Top;

    [Tooltip("Distance from that screen edge, in pixels (at 1920x1080 reference resolution).")]
    [SerializeField] private float edgePadding = 40f;

    [Tooltip("Bar size in pixels (at 1920x1080 reference resolution).")]
    [SerializeField] private Vector2 barSize = new Vector2(800f, 26f);

    [Header("Bar style")]
    [Tooltip("Optional sprite for the bar's frame/background. Leave empty for a plain color. " +
             "Sprites with a 9-slice border are sliced so they stretch cleanly.")]
    [SerializeField] private Sprite backgroundSprite;

    [Tooltip("Background color, or tint when a background sprite is set.")]
    [SerializeField] private Color backgroundColor = new Color(0f, 0f, 0f, 0.8f);

    [Tooltip("Optional sprite for the fill. Leave empty for a plain color. The sprite is " +
             "clipped from the right as health drops, so it keeps its shape.")]
    [SerializeField] private Sprite fillSprite;

    [Tooltip("Fill color, or tint when a fill sprite is set.")]
    [SerializeField] private Color fillColor = new Color(0.85f, 0.15f, 0.2f);

    [Tooltip("Gap in pixels between the background's edge and the fill, so the background " +
             "shows as a border around it.")]
    [SerializeField] private float borderThickness = 3f;

    [Tooltip("How fast the bar drains toward the real health, as a fraction of the whole " +
             "bar per second. 0 = snap instantly.")]
    [SerializeField] private float drainSpeed = 2f;

    [Header("Name label")]
    [Tooltip("Show the boss's name above the bar.")]
    [SerializeField] private bool showBossName = true;

    [Tooltip("Optional font for the name. Leave empty for the default TextMeshPro font.")]
    [SerializeField] private TMP_FontAsset nameFont;

    [SerializeField] private float nameFontSize = 30f;

    [SerializeField] private Color nameColor = Color.white;

    private Transform player;
    private IronjawAttack intro;
    private GameObject canvasObject;
    private RectTransform fillRect;
    private Image fillImage;
    private bool visible;

    // Where the bar should be (real health) vs. where it's drawn while draining smoothly.
    private float targetFraction = 1f;
    private float displayedFraction = 1f;

    private void Start()
    {
        if (bossTarget == null)
        {
            bossTarget = GetComponent<Target>();
        }

        // If this boss holds an intro dialogue, the bar waits for it (null for bosses
        // without one).
        intro = GetComponent<IronjawAttack>();

        // Only the player has a PlayerMovement, so this reliably finds them.
        PlayerMovement playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            player = playerMovement.transform;
        }

        BuildBar();
        bossTarget.OnHealthChanged += Refresh;
        bossTarget.OnDied += Hide;
        Refresh();
        displayedFraction = targetFraction;
        ApplyFill(displayedFraction);
    }

    private void OnDestroy()
    {
        if (bossTarget != null)
        {
            bossTarget.OnHealthChanged -= Refresh;
            bossTarget.OnDied -= Hide;
        }

        // The canvas is a separate root object, so clean it up when the boss goes away.
        if (canvasObject != null)
        {
            Destroy(canvasObject);
        }
    }

    private void Update()
    {
        // The fight is on once the player gets close; after that the bar stays up.
        // While the boss is still delivering its intro dialogue (or any other dialogue
        // box is open) the bar holds off, so the speech gets the screen to itself.
        if (!visible && player != null
            && (intro == null || intro.IntroDone)
            && !DialogueManager.IsAnyDialogueActive
            && Vector2.Distance(transform.position, player.position) <= showRange)
        {
            visible = true;
            canvasObject.SetActive(true);
        }

        // Glide the drawn fill toward the real health.
        if (displayedFraction != targetFraction)
        {
            displayedFraction = drainSpeed > 0f
                ? Mathf.MoveTowards(displayedFraction, targetFraction, drainSpeed * Time.deltaTime)
                : targetFraction;
            ApplyFill(displayedFraction);
        }
    }

    private void BuildBar()
    {
        // A dedicated screen-space canvas, sorted under the hearts (100) but above the game.
        canvasObject = new GameObject("BossHealthBarCanvas");
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Background/frame, anchored to the chosen screen edge, centered horizontally.
        var background = new GameObject("Background").AddComponent<Image>();
        background.transform.SetParent(canvasObject.transform, false);
        background.color = backgroundColor;
        background.raycastTarget = false;
        if (backgroundSprite != null)
        {
            background.sprite = backgroundSprite;
            background.type = backgroundSprite.border != Vector4.zero
                ? Image.Type.Sliced
                : Image.Type.Simple;
        }

        bool onTop = screenEdge == ScreenEdge.Top;
        var backgroundRect = background.rectTransform;
        backgroundRect.anchorMin = new Vector2(0.5f, onTop ? 1f : 0f);
        backgroundRect.anchorMax = backgroundRect.anchorMin;
        backgroundRect.pivot = new Vector2(0.5f, onTop ? 1f : 0f);
        backgroundRect.sizeDelta = barSize;
        backgroundRect.anchoredPosition = new Vector2(0f, onTop ? -edgePadding : edgePadding);

        // Fill, inset by the border thickness.
        fillImage = new GameObject("Fill").AddComponent<Image>();
        fillImage.transform.SetParent(background.transform, false);
        fillImage.color = fillColor;
        fillImage.raycastTarget = false;

        fillRect = fillImage.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(borderThickness, borderThickness);
        fillRect.offsetMax = new Vector2(-borderThickness, -borderThickness);

        if (fillSprite != null)
        {
            // A filled image clips the sprite from the right as health drops, so the
            // artwork keeps its shape instead of squishing.
            fillImage.sprite = fillSprite;
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 1f;
        }

        if (showBossName)
        {
            // Boss name, centered above the bar.
            var label = new GameObject("BossName").AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(background.transform, false);
            label.text = bossName;
            label.fontSize = nameFontSize;
            label.color = nameColor;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            if (nameFont != null)
            {
                label.font = nameFont;
            }

            var labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0.5f, 1f);
            labelRect.anchorMax = new Vector2(0.5f, 1f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(barSize.x, nameFontSize + 8f);
            labelRect.anchoredPosition = new Vector2(0f, 4f);
        }

        // Hidden until the player starts the fight.
        canvasObject.SetActive(false);
    }

    private void Refresh()
    {
        targetFraction = bossTarget != null && bossTarget.MaxHealth > 0f
            ? Mathf.Clamp01(bossTarget.CurrentHealth / bossTarget.MaxHealth)
            : 0f;

        if (drainSpeed <= 0f)
        {
            displayedFraction = targetFraction;
            ApplyFill(displayedFraction);
        }
    }

    private void ApplyFill(float fraction)
    {
        if (fillImage == null)
        {
            return;
        }

        if (fillImage.type == Image.Type.Filled)
        {
            fillImage.fillAmount = fraction;
        }
        else
        {
            // Plain color fill: move the right anchor to shrink the bar.
            fillRect.anchorMax = new Vector2(fraction, 1f);
        }
    }

    private void Hide()
    {
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }
    }

    // Draws the range that triggers the bar, for easy tuning.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, showRange);
    }
}
