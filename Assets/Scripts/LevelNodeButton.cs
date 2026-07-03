using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Marks a GameObject as one node on the level-select path (Stage 1, Stage 2, Boss, ...).
/// Put this on the node's Button object. It carries the data that changes per node
/// (order, target scene, locked/unlocked colours) and auto-resolves the Button / circle
/// Image / label Text from its own hierarchy, so no manual reference wiring is needed.
///
/// <see cref="LevelSelectUI"/> collects every LevelNodeButton in the scene and drives
/// their locked/unlocked state from <see cref="ProgressManager"/>.
/// </summary>
[RequireComponent(typeof(Button))]
[RequireComponent(typeof(Image))]
public class LevelNodeButton : MonoBehaviour
{
    [Tooltip("0-based position on the path. Stage 1 = 0, Stage 2 = 1, Stage 3 = 2, Boss = 3.")]
    public int levelIndex;

    [Tooltip("Scene loaded when this node is unlocked and clicked. Must be in Build Settings. " +
             "Leave empty for a level you haven't built yet.")]
    public string sceneName;

    [Header("Colours")]
    [Tooltip("Circle colour when the node is unlocked / playable.")]
    public Color unlockedColor = Color.white;

    [Tooltip("Circle colour when the node is locked (dimmed).")]
    public Color lockedColor = new Color(0.35f, 0.35f, 0.35f, 1f);

    public Color unlockedLabelColor = Color.white;
    public Color lockedLabelColor = new Color(0.5f, 0.5f, 0.5f, 1f);

    /// <summary>The clickable button (this object's Button).</summary>
    public Button Button { get; private set; }

    /// <summary>The circle graphic to tint (this object's Image).</summary>
    public Image NodeImage { get; private set; }

    /// <summary>Optional text label found in this node's children (e.g. "STAGE 1").</summary>
    public Text Label { get; private set; }

    private void Awake()
    {
        ResolveRefs();
    }

    /// <summary>Cache the Button / Image / label from this object's hierarchy.</summary>
    public void ResolveRefs()
    {
        if (Button == null) Button = GetComponent<Button>();
        if (NodeImage == null) NodeImage = GetComponent<Image>();
        if (Label == null) Label = GetComponentInChildren<Text>(true);
    }
}
