using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// An interactable exit door that ends the current stage. While the player stands in
/// front of it the door gets the usual white outline + question mark (via
/// <see cref="InteractableHighlight"/>). Pressing the interact key (F) marks the stage
/// complete on <see cref="ProgressManager"/> — unlocking the next node on the
/// level-select path — and pops up the LevelFinished screen, whose two buttons are
/// wired automatically (mirroring <see cref="DeathUI"/>):
///
///   - Next: loads the next level's scene.
///   - Exit: returns to the level selection scene.
///
/// Setup: put this on the door (alongside an <see cref="InteractableHighlight"/>), set
/// Level Index to this stage's 0-based index (Level 1 = 0) and assign the LevelFinished
/// canvas (found by name if left empty). Fill in Next Scene Name once the next level's
/// scene exists; until then the Next button falls back to the level select.
///
/// Optionally, the first time the player walks up to the door, Zyn can walk in and
/// deliver one-time tip lines (see Tip Lines) before the door can be used — used in
/// Level 1 to explain the healing worm and the dash.
///
/// Detection is position-based (the player has no Collider2D), matching
/// <see cref="DialogueTrigger"/> and <see cref="WormHealer"/>.
/// </summary>
public class LevelExitDoor : MonoBehaviour
{
    [Header("Progress")]
    [Tooltip("0-based index of the stage this door finishes. Level 1 = 0, Level 2 = 1, ...")]
    [SerializeField] private int levelIndex = 0;

    [Header("Level finished screen")]
    [Tooltip("The LevelFinished canvas from the Hierarchy. Found by name (LevelFinished) " +
             "if left empty.")]
    [SerializeField] private GameObject levelFinishedCanvas;

    [Tooltip("Loads the next level. Found by name (Next) under the canvas if left empty.")]
    [SerializeField] private Button nextButton;

    [Tooltip("Returns to level selection. Found by name (Exit) under the canvas if left empty.")]
    [SerializeField] private Button exitButton;

    [Tooltip("Scene the Next button loads. Must be in Build Settings. Leave empty while " +
             "the next level doesn't exist yet — Next then falls back to the exit scene.")]
    [SerializeField] private string nextSceneName = "";

    [Tooltip("Scene the Exit button loads. Must be in Build Settings.")]
    [SerializeField] private string exitSceneName = "LevelSelect";

    [Tooltip("Freeze the game (time scale 0) while the level finished screen is up.")]
    [SerializeField] private bool pauseGameWhileOpen = true;

    [Tooltip("Hide every other UI canvas (hearts, ammo, menu...) while the level " +
             "finished screen is up, so it has the screen to itself.")]
    [SerializeField] private bool hideOtherUI = true;

    [Header("Interaction")]
    [Tooltip("Size of the interaction area in world units, centred on this object.")]
    [SerializeField] private Vector2 tileSize = new Vector2(1.5f, 1.5f);

    [Tooltip("Optional. Found on this GameObject (or a child) if left empty. Shows the " +
             "outline + question mark while the player is close enough to use the door.")]
    [SerializeField] private InteractableHighlight highlight;

    [Tooltip("Interact key used if there is no DialogueManager in the scene to borrow " +
             "the key from.")]
    [SerializeField] private Key fallbackInteractKey = Key.F;

    [Header("Authorization gate")]
    [Tooltip("Optional. Found in the scene automatically if left empty. While its quiz " +
             "hasn't been completed the door refuses to open and the gate lines play " +
             "instead. Levels without a Broken Robot are unaffected.")]
    [SerializeField] private BrokenRobotVerification verification;

    [Tooltip("Optional. Found in the scene automatically if left empty. Used to make " +
             "Zyn walk in and deliver the gate lines; without one the lines show as a " +
             "plain dialogue box.")]
    [SerializeField] private ZynIntroTrigger zynTrigger;

    [Tooltip("Name shown in the dialogue box when the door refuses to open without a " +
             "Zyn trigger to summon (with one, its own speaker name is used).")]
    [SerializeField] private string gateSpeakerName = "Zyn";

    [Tooltip("What is said when the player tries the door before completing the quiz, " +
             "one entry per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] gateLines =
    {
        "Stop.",
        "Your authorization is incomplete.",
        "Someone nearby has information you require. Find them first.",
    };

    [Header("One-time Zyn tip")]
    [Tooltip("Optional. Zyn walks in and says these lines the FIRST time the player " +
             "comes up to the door, before it can be used — a last-minute tutorial " +
             "(healing worm, dash key...). Leave empty for no tip.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] tipLines = { };

    [Tooltip("Name shown in the dialogue box for the tip when there is no Zyn trigger " +
             "to summon (with one, its own speaker name is used).")]
    [SerializeField] private string tipSpeakerName = "Zyn";

    [Header("Key lock")]
    [Tooltip("Optional. When set, the door only opens while this item sits in the " +
             "player's inventory (walk over it to pick it up). Leave empty for doors " +
             "that don't need a key.")]
    [SerializeField] private Item requiredKey;

    [Tooltip("Consume the key when the door opens: it's removed from the inventory " +
             "for good, so it doesn't carry over into the next level. Used in " +
             "Level 2, where the Battery is handed to the greedy robot.")]
    [SerializeField] private bool consumeKeyOnExit = false;

    [Tooltip("Name shown in the dialogue box when the door refuses to open without " +
             "the key.")]
    [SerializeField] private string lockedSpeakerName = "Locked Door";

    [Tooltip("What is said when the player tries the door without the key, one entry " +
             "per box.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] lockedLines =
    {
        "Sealed tight. The lock is shaped like a golden key.",
    };

    /// <summary>
    /// True while the level finished screen is showing. Self-managing UI (like
    /// <see cref="AmmoUI"/>) and gameplay input (like <see cref="GunShoot"/>) check this
    /// so they stay out of the way — mirrors <see cref="DeathUI.IsDeathScreenOpen"/>.
    /// </summary>
    public static bool IsLevelFinishedOpen { get; private set; }

    private Transform player;
    private bool used;
    private bool gateBusy; // Zyn's "not qualified" cutscene is playing
    private bool tipShown; // the one-time tip has played (or started playing)

    private void Start()
    {
        PlayerMovement playerMovement = FindAnyObjectByType<PlayerMovement>();
        if (playerMovement != null)
        {
            player = playerMovement.transform;
        }
        else
        {
            Debug.LogWarning("LevelExitDoor: no PlayerMovement found, door disabled.");
        }

        if (highlight == null)
        {
            highlight = GetComponentInChildren<InteractableHighlight>();
        }

        if (verification == null)
        {
            verification = FindAnyObjectByType<BrokenRobotVerification>();
        }

        if (zynTrigger == null)
        {
            zynTrigger = FindAnyObjectByType<ZynIntroTrigger>();
        }

        if (levelFinishedCanvas == null)
        {
            levelFinishedCanvas = FindInSceneRoots("LevelFinished");
        }

        if (levelFinishedCanvas == null)
        {
            Debug.LogWarning("LevelExitDoor: no LevelFinished canvas assigned or found, " +
                             "the finished screen won't show.");
            return;
        }

        if (nextButton == null)
        {
            nextButton = FindButton("Next");
        }
        if (exitButton == null)
        {
            exitButton = FindButton("Exit");
        }

        if (nextButton != null)
        {
            nextButton.onClick.AddListener(GoToNextLevel);
        }
        else
        {
            Debug.LogWarning("LevelExitDoor: no Next button found or assigned.");
        }

        if (exitButton != null)
        {
            exitButton.onClick.AddListener(GoToLevelSelect);
        }
        else
        {
            Debug.LogWarning("LevelExitDoor: no Exit button found or assigned.");
        }

        // Hidden until the player uses the door.
        levelFinishedCanvas.SetActive(false);
    }

    private void OnDestroy()
    {
        // Reset when leaving the scene so a stale "open" state can't leak elsewhere.
        IsLevelFinishedOpen = false;
    }

    private void Update()
    {
        if (player == null || used || gateBusy)
        {
            return;
        }

        // Don't compete with an open dialogue box for the F key.
        bool dialogueOpen = DialogueManager.Instance != null &&
                            DialogueManager.Instance.IsDialogueActive;

        Vector2 delta = player.position - transform.position;
        bool inside = Mathf.Abs(delta.x) <= tileSize.x * 0.5f &&
                      Mathf.Abs(delta.y) <= tileSize.y * 0.5f;

        // First time at the door: Zyn walks in with the one-time tip before the door
        // can be used. The door stays usable right after (same pattern as the gate).
        if (inside && !dialogueOpen && !tipShown && tipLines != null && tipLines.Length > 0)
        {
            tipShown = true;
            if (highlight != null)
            {
                highlight.SetShown(false);
            }

            if (zynTrigger != null)
            {
                gateBusy = true;
                zynTrigger.Summon(tipLines, () => gateBusy = false);
            }
            else
            {
                DialogueManager.Instance.StartDialogue(tipSpeakerName, tipLines);
            }
            return;
        }

        bool canInteract = inside && !dialogueOpen;
        if (highlight != null)
        {
            highlight.SetShown(canInteract);
        }

        if (canInteract && InteractPressed())
        {
            if (highlight != null)
            {
                highlight.SetShown(false);
            }

            // Not qualified yet: Zyn walks in and blocks the way. The door stays
            // usable for later.
            if (verification != null && !verification.IsVerified)
            {
                if (zynTrigger != null)
                {
                    gateBusy = true;
                    zynTrigger.Summon(gateLines, () => gateBusy = false);
                }
                else
                {
                    DialogueManager.Instance.StartDialogue(gateSpeakerName, gateLines);
                }
                return;
            }

            // Locked: the required key isn't in the player's inventory (yet, or it
            // was dropped again). The door stays usable for later.
            if (requiredKey != null && !requiredKey.InInventory)
            {
                DialogueManager.Instance.StartDialogue(lockedSpeakerName, lockedLines);
                return;
            }

            used = true;
            FinishLevel();
        }
    }

    /// <summary>Unlock the next level and pop up the LevelFinished screen.</summary>
    private void FinishLevel()
    {
        // The key stays behind with the door, so InventoryCarryOver won't drag it
        // into the next level.
        if (consumeKeyOnExit && requiredKey != null && requiredKey.InInventory)
        {
            InventoryManager inventory =
                FindFirstObjectByType<InventoryManager>(FindObjectsInactive.Include);
            if (inventory != null)
            {
                inventory.RemoveItem(requiredKey);
            }
        }

        if (ProgressManager.Instance != null)
        {
            ProgressManager.Instance.MarkLevelComplete(levelIndex);
        }
        else
        {
            Debug.LogWarning("LevelExitDoor: no ProgressManager in the scene, progress " +
                             "not saved. Start from the Main Menu to get one.");
        }

        if (levelFinishedCanvas == null)
        {
            // No screen to show — at least don't strand the player in the level.
            SceneManager.LoadScene(exitSceneName);
            return;
        }

        IsLevelFinishedOpen = true;

        if (hideOtherUI)
        {
            HideOtherUI();
        }

        levelFinishedCanvas.SetActive(true);

        if (pauseGameWhileOpen)
        {
            Time.timeScale = 0f;
        }
    }

    private void GoToNextLevel()
    {
        // Always un-freeze before loading, or the next scene starts paused.
        Time.timeScale = 1f;

        // Keep the inventory alive across the scene change.
        InventoryCarryOver.Capture();

        if (string.IsNullOrEmpty(nextSceneName))
        {
            Debug.LogWarning("LevelExitDoor: Next Scene Name is empty (next level not " +
                             "built yet?), going to the level select instead.");
            SceneManager.LoadScene(exitSceneName);
            return;
        }

        SceneManager.LoadScene(nextSceneName);
    }

    private void GoToLevelSelect()
    {
        Time.timeScale = 1f;

        // Keep the inventory alive across the scene change; it's restored by the
        // next level's InventoryManager (the level select has none, so items just
        // wait there until a level is entered).
        InventoryCarryOver.Capture();
        SceneManager.LoadScene(exitSceneName);
    }

    // Borrow the dialogue box's interact key (F by default) so every interaction in the
    // game uses the same button; fall back to our own key if there's no DialogueManager.
    private bool InteractPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return false;
        }

        Key key = DialogueManager.Instance != null
            ? DialogueManager.Instance.AdvanceKey
            : fallbackInteractKey;
        return keyboard[key].wasPressedThisFrame;
    }

    /// <summary>
    /// Looks for a root GameObject by name, including inactive ones —
    /// GameObject.Find can't see those, and the canvas may be saved disabled.
    /// </summary>
    private static GameObject FindInSceneRoots(string objectName)
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == objectName)
            {
                return root;
            }
        }
        return null;
    }

    /// <summary>Looks for a Button of the given name anywhere under the canvas.</summary>
    private Button FindButton(string buttonName)
    {
        foreach (var button in levelFinishedCanvas.GetComponentsInChildren<Button>(true))
        {
            if (button.name == buttonName)
            {
                return button;
            }
        }
        return null;
    }

    /// <summary>
    /// Turns off every other UI canvas in the scene so only the finished screen shows.
    /// No need to restore them: both buttons load a fresh scene. (Same trick as
    /// <see cref="DeathUI"/>.)
    /// </summary>
    private void HideOtherUI()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas)
            {
                continue;
            }

            if (canvas.gameObject == levelFinishedCanvas ||
                canvas.transform.IsChildOf(levelFinishedCanvas.transform))
            {
                continue;
            }

            canvas.gameObject.SetActive(false);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(transform.position, tileSize);
    }
}
