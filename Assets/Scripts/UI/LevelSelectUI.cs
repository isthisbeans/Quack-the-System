using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Drives the Level Selection screen. It reads how far the player has progressed from
/// <see cref="ProgressManager"/> and, for every <see cref="LevelNodeButton"/> on the path,
/// enables/disables the button and tints it (bright = unlocked, dim = locked). Clicking an
/// unlocked node loads its scene.
///
/// Wiring: just drop this on any object in the Level Select scene. The nodes list is filled
/// automatically from all LevelNodeButton components in the scene (ordered by their
/// levelIndex). You can also assign the list by hand in the Inspector to control the order.
/// </summary>
public class LevelSelectUI : MonoBehaviour
{
    [Tooltip("Left empty = auto-collected from every LevelNodeButton in the scene, sorted by levelIndex.")]
    [SerializeField] private LevelNodeButton[] nodes;

    [Tooltip("Found automatically from ProgressManager.Instance if left empty.")]
    [SerializeField] private ProgressManager progressManager;

    private void Start()
    {
        if (nodes == null || nodes.Length == 0)
        {
            nodes = FindObjectsByType<LevelNodeButton>(FindObjectsSortMode.None);
            Array.Sort(nodes, (a, b) => a.levelIndex.CompareTo(b.levelIndex));
        }

        if (progressManager == null)
        {
            progressManager = ProgressManager.Instance;
        }

        if (progressManager != null)
        {
            progressManager.OnProgressChanged += Refresh;
        }

        Refresh();
    }

    private void OnDestroy()
    {
        if (progressManager != null)
        {
            progressManager.OnProgressChanged -= Refresh;
        }
    }

    /// <summary>Re-read progress and update every node's state. Safe to call any time.</summary>
    public void Refresh()
    {
        if (nodes == null) return;

        foreach (var node in nodes)
        {
            if (node == null) continue;

            node.ResolveRefs();

            // If there's no ProgressManager (e.g. you opened this scene directly), fall back
            // to "only the first node is unlocked" so the screen is still usable.
            bool unlocked = progressManager != null
                ? progressManager.IsLevelUnlocked(node.levelIndex)
                : node.levelIndex == 0;

            ConfigureNode(node, unlocked);
        }
    }

    private void ConfigureNode(LevelNodeButton node, bool unlocked)
    {
        if (node.Button != null)
        {
            node.Button.interactable = unlocked;

            // Let our lockedColor fully control the dimmed look instead of the Button's
            // default half-transparent disabled tint.
            var colors = node.Button.colors;
            colors.disabledColor = Color.white;
            node.Button.colors = colors;

            // Rebuild the click handler so Refresh never stacks duplicate listeners.
            // RemoveAllListeners only clears runtime listeners, so Inspector-wired OnClick
            // entries you add yourself are left untouched.
            node.Button.onClick.RemoveAllListeners();
            if (unlocked)
            {
                string scene = node.sceneName;

                // Nodes with a LevelNodeCutscene play their dialogue first, then load.
                var cutscene = node.GetComponent<LevelNodeCutscene>();
                if (cutscene != null)
                {
                    node.Button.onClick.AddListener(() => cutscene.Play(() => LoadLevel(scene)));
                }
                else
                {
                    node.Button.onClick.AddListener(() => LoadLevel(scene));
                }
            }
        }

        if (node.NodeImage != null)
        {
            node.NodeImage.color = unlocked ? node.unlockedColor : node.lockedColor;
        }

        if (node.Label != null)
        {
            node.Label.color = unlocked ? node.unlockedLabelColor : node.lockedLabelColor;
        }
    }

    private void LoadLevel(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogWarning("LevelSelectUI: this node has no sceneName assigned yet.");
            return;
        }

        SceneManager.LoadScene(sceneName);
    }

    /// <summary>
    /// Testing helper: mark a level complete and immediately refresh so you can watch the
    /// next node light up. In real gameplay call
    /// ProgressManager.Instance.MarkLevelComplete(index) when a stage is beaten instead.
    /// </summary>
    public void DebugCompleteLevel(int levelIndex)
    {
        if (ProgressManager.Instance != null)
        {
            ProgressManager.Instance.MarkLevelComplete(levelIndex);
        }
        Refresh();
    }
}
