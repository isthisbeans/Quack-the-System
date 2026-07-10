using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Drives the DeathUI canvas from the Hierarchy: hidden during play, it appears when the
/// player dies (listening to <see cref="PlayerHealth.OnDied"/>). Its two buttons are
/// wired up automatically:
///
///   - Retry: restarts the current scene.
///   - Exit: returns to the level selection scene.
///
/// Attach this to the player, next to its PlayerHealth, and assign the canvas and buttons
/// in the Inspector (they're found by name — "DeathUI", "Retry", "Exit" — if left empty).
/// While the death screen is up the game is paused (time stops) so enemies don't keep
/// attacking the corpse.
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class DeathUI : MonoBehaviour
{
    [Tooltip("The death screen canvas from the Hierarchy. Found by name (DeathUI) if left empty.")]
    [SerializeField] private GameObject deathCanvas;

    [Tooltip("Restarts the current scene. Found by name (Retry) under the canvas if left empty.")]
    [SerializeField] private Button retryButton;

    [Tooltip("Returns to level selection. Found by name (Exit) under the canvas if left empty.")]
    [SerializeField] private Button exitButton;

    [Tooltip("Scene the Exit button loads. Must be in the build settings.")]
    [SerializeField] private string exitSceneName = "LevelSelect";

    [Tooltip("Freeze the game (time scale 0) while the death screen is up.")]
    [SerializeField] private bool pauseGameWhileDead = true;

    [Tooltip("Hide every other UI canvas (hearts, ammo, boss bar, menu...) while the " +
             "death screen is up, so it has the screen to itself.")]
    [SerializeField] private bool hideOtherUI = true;

    /// <summary>
    /// True while the death screen is showing. Other UI and gameplay input (like
    /// <see cref="AmmoUI"/> and <see cref="GunShoot"/>) check this so they stay out of
    /// the way — mirrors <see cref="MenuController.IsMenuOpen"/>.
    /// </summary>
    public static bool IsDeathScreenOpen { get; private set; }

    private PlayerHealth playerHealth;

    private void Start()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerHealth.OnDied += Show;

        if (deathCanvas == null)
        {
            deathCanvas = GameObject.Find("DeathUI");
        }

        if (deathCanvas == null)
        {
            Debug.LogWarning("DeathUI: no death canvas assigned or found, death screen won't show.");
            return;
        }

        if (retryButton == null)
        {
            retryButton = FindButton("Retry");
        }
        if (exitButton == null)
        {
            exitButton = FindButton("Exit");
        }

        if (retryButton != null)
        {
            retryButton.onClick.AddListener(Retry);
        }
        else
        {
            Debug.LogWarning("DeathUI: no Retry button found or assigned.");
        }

        if (exitButton != null)
        {
            exitButton.onClick.AddListener(Exit);
        }
        else
        {
            Debug.LogWarning("DeathUI: no Exit button found or assigned.");
        }

        // Hidden until the player dies.
        deathCanvas.SetActive(false);
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDied -= Show;
        }

        // Reset when leaving the scene so a stale "open" state can't leak elsewhere.
        IsDeathScreenOpen = false;
    }

    /// <summary>Looks for a Button of the given name anywhere under the death canvas.</summary>
    private Button FindButton(string buttonName)
    {
        foreach (var button in deathCanvas.GetComponentsInChildren<Button>(true))
        {
            if (button.name == buttonName)
            {
                return button;
            }
        }
        return null;
    }

    private void Show()
    {
        if (deathCanvas == null)
        {
            return;
        }

        IsDeathScreenOpen = true;

        if (hideOtherUI)
        {
            HideOtherUI();
        }

        deathCanvas.SetActive(true);

        if (pauseGameWhileDead)
        {
            Time.timeScale = 0f;
        }
    }

    /// <summary>
    /// Turns off every other UI canvas in the scene (hearts, ammo, boss bar, the in-game
    /// menu, runtime-built ones included) so only the death screen is visible. No need to
    /// restore them: both buttons load a fresh scene.
    /// </summary>
    private void HideOtherUI()
    {
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            // Root canvases only — nested canvases go away with their root.
            if (!canvas.isRootCanvas)
            {
                continue;
            }

            // Don't hide the death screen itself.
            if (canvas.gameObject == deathCanvas || canvas.transform.IsChildOf(deathCanvas.transform))
            {
                continue;
            }

            canvas.gameObject.SetActive(false);
        }
    }

    private void Retry()
    {
        // Always un-freeze before loading, or the next scene starts paused.
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void Exit()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(exitSceneName);
    }
}
