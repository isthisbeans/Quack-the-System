using UnityEngine;

/// <summary>
/// Persistent singleton that tracks how far the player has progressed and saves it
/// across sessions using PlayerPrefs. Levels are identified by a zero-based index
/// (Stage 1 = 0, Stage 2 = 1, Stage 3 = 2, Boss = 3).
///
/// "HighestUnlockedLevel" is the index of the furthest node the player may enter.
/// It starts at 0, so only Stage 1 is playable on a fresh save. Beating a level with
/// <see cref="MarkLevelComplete"/> unlocks the next one.
/// </summary>
public class ProgressManager : MonoBehaviour
{
    public static ProgressManager Instance { get; private set; }

    /// <summary>Raised whenever progress changes (e.g. a level was completed / progress was reset).</summary>
    public event System.Action OnProgressChanged;

    private const string HighestUnlockedKey = "HighestUnlockedLevel";

    [Tooltip("Total number of levels/nodes. Used to clamp saved progress.")]
    [SerializeField] private int levelCount = 4;

    private void Awake()
    {
        // Standard singleton guard: keep the first instance alive between scenes,
        // destroy any duplicate that rides along in a newly loaded scene.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>Index of the furthest node the player is allowed to enter (0-based).</summary>
    public int HighestUnlockedLevel
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(HighestUnlockedKey, 0), 0, Mathf.Max(0, levelCount - 1));
    }

    /// <summary>True if the given level index is unlocked and can be entered.</summary>
    public bool IsLevelUnlocked(int levelIndex)
    {
        return levelIndex >= 0 && levelIndex <= HighestUnlockedLevel;
    }

    /// <summary>
    /// Call this when a stage is beaten to unlock the next node. Safe to call more than
    /// once — progress only ever moves forward and is persisted immediately.
    /// </summary>
    public void MarkLevelComplete(int levelIndex)
    {
        int nextLevel = Mathf.Clamp(levelIndex + 1, 0, Mathf.Max(0, levelCount - 1));
        if (nextLevel > HighestUnlockedLevel)
        {
            PlayerPrefs.SetInt(HighestUnlockedKey, nextLevel);
            PlayerPrefs.Save();
            OnProgressChanged?.Invoke();
        }
    }

    /// <summary>Wipe saved progress back to "only Stage 1 unlocked". Handy for testing / an Options menu.</summary>
    public void ResetProgress()
    {
        PlayerPrefs.DeleteKey(HighestUnlockedKey);
        PlayerPrefs.Save();
        InventoryCarryOver.Clear();
        OnProgressChanged?.Invoke();
    }

    /// <summary>
    /// Static variant of <see cref="ResetProgress"/> that also works when no
    /// ProgressManager instance exists (e.g. resetting from the main menu before
    /// any gameplay scene has been loaded).
    /// </summary>
    public static void ResetSavedProgress()
    {
        if (Instance != null)
        {
            Instance.ResetProgress();
            return;
        }

        PlayerPrefs.DeleteKey(HighestUnlockedKey);
        PlayerPrefs.Save();
        InventoryCarryOver.Clear();
    }
}
