using UnityEngine;

/// <summary>
/// Floating status text above an enemy ("Analyzing...", "Adapted!" etc.), used by
/// <see cref="RobotFireBrain"/> and <see cref="RobotRedBrain"/>. Built entirely at
/// runtime — the brains add this component themselves, so no prefab or scene setup
/// is needed. Renders with the BoldPixels font (loaded from Resources), falling back
/// to the built-in font if it's missing.
/// </summary>
public class EnemyStatusText : MonoBehaviour
{
    private TextMesh textMesh;
    private float hideTime;

    private void Awake()
    {
        var textObject = new GameObject("StatusText");
        textObject.transform.SetParent(transform, false);
        textObject.transform.localPosition = new Vector3(0f, 1f, 0f);

        // Cancel out the enemy's own scale (robotRed is scaled to 0.7, for example) so
        // the text renders at the same world size above every enemy.
        Vector3 parentScale = transform.lossyScale;
        textObject.transform.localScale = new Vector3(
            parentScale.x != 0f ? 1f / parentScale.x : 1f,
            parentScale.y != 0f ? 1f / parentScale.y : 1f,
            parentScale.z != 0f ? 1f / parentScale.z : 1f);

        textMesh = textObject.AddComponent<TextMesh>();
        textMesh.text = "";
        textMesh.fontSize = 48;
        textMesh.characterSize = 0.09f;
        textMesh.anchor = TextAnchor.LowerCenter;
        textMesh.alignment = TextAlignment.Center;
        textMesh.color = new Color(0.4f, 1f, 1f);

        var textRenderer = textObject.GetComponent<MeshRenderer>();

        // A TextMesh needs both the font and the font's material to render with it.
        Font pixelFont = Resources.Load<Font>("BoldPixels");
        if (pixelFont != null)
        {
            textMesh.font = pixelFont;
            textRenderer.material = pixelFont.material;
        }

        // Draw above the enemy's sprite so the text is never hidden behind it.
        var ownRenderer = GetComponent<SpriteRenderer>();
        if (ownRenderer != null)
        {
            textRenderer.sortingLayerID = ownRenderer.sortingLayerID;
            textRenderer.sortingOrder = ownRenderer.sortingOrder + 10;
        }
    }

    /// <summary>Show <paramref name="text"/> for <paramref name="duration"/> seconds.</summary>
    public void Show(string text, float duration)
    {
        textMesh.text = text;
        hideTime = Time.time + duration;
    }

    /// <summary>Hide the text immediately.</summary>
    public void Hide()
    {
        textMesh.text = "";
    }

    private void Update()
    {
        if (textMesh.text.Length > 0 && Time.time >= hideTime)
        {
            textMesh.text = "";
        }
    }
}
