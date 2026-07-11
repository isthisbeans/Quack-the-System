using TMPro;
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

    [Tooltip("The death-screen message line. Replaced with a random AI fact on each death. " +
             "Found automatically (the old \"Nice try tho\" text) under the canvas if left empty.")]
    [SerializeField] private TMP_Text messageText;

    [Tooltip("Font size for the AI-fact message. The facts are longer than the old text, so " +
             "this is kept small. Set to 0 to leave the size from the scene untouched.")]
    [SerializeField] private float messageFontSize = 62f;

    [Tooltip("Message box size. Width is narrow enough that long facts wrap onto a second " +
             "line; height fits two lines. Set to zero to leave the scene's size untouched.")]
    [SerializeField] private Vector2 messageBoxSize = new Vector2(1600f, 220f);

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

    /// <summary>
    /// The message shown on the death screen used to be a flat "Nice try tho". Instead we
    /// show a random AI fact each time you die — some just fun, some a nudge to think about
    /// how much we lean on AI. A dead duck is a good moment to read one.
    /// </summary>
    private static readonly string[] AiFacts =
    {
        "The word \"robot\" comes from the Czech \"robota\", meaning forced labour.",
        "AI has no idea it's an AI. It doesn't \"know\" anything — it predicts the next likely word.",
        "The 1956 Dartmouth workshop coined the term \"artificial intelligence\". They thought it'd take a summer.",
        "An AI that beats world champions at Go can't tell you why any single move was good.",
        "Training one large AI model can emit as much CO2 as several cars do over their entire lifetimes.",
        "AI \"hallucinates\" — it can state made-up facts with total confidence. Always double-check.",
        "Fun fact: the more you outsource thinking to AI, the rustier your own problem-solving gets. Use it, don't lean on it.",
        "Every AI answer is a remix of human-made data. The creativity started with people.",
        "Studies suggest heavy reliance on AI tools can quietly erode memory and critical-thinking skills.",
        "AI can't feel the frustration of dying on this level. Only you get that gift.",
        "Alan Turing proposed his famous \"imitation game\" test in 1950 — before real computers could even chat.",
        "Recommendation algorithms are AI too — and they're designed to keep you scrolling. Notice when it's happening.",
        "AI runs on data centres that guzzle water and electricity. \"The cloud\" is a very physical thing.",
        "A chatbot sounding confident and being correct are completely unrelated. Stay skeptical.",
        "Deepfakes make seeing no longer believing. Verify before you share.",
        "Real friends beat digital ones: talk to a human today. This duck can wait.",
        "Take breaks from screens — your brain does its best problem-solving while you're away from them.",
        "The first \"chatbot\", ELIZA (1966), fooled people by just rephrasing their words as questions.",
        "AI copies patterns; it can't want, care, or dream. That part is still uniquely yours.",
        "Curiosity, boredom, and mistakes — like this death — are how humans actually learn. AI skips all three.",
    };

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

        if (messageText == null)
        {
            messageText = FindMessageText();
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

    /// <summary>
    /// Finds the death-screen message line under the canvas. Anchors on the old default
    /// text ("Nice try tho") so it grabs the right label and not a button's caption; falls
    /// back to the first non-button TMP_Text if that default was already changed in the editor.
    /// </summary>
    private TMP_Text FindMessageText()
    {
        TMP_Text fallback = null;

        foreach (var text in deathCanvas.GetComponentsInChildren<TMP_Text>(true))
        {
            // Skip captions that belong to a button (Retry / Exit).
            if (text.GetComponentInParent<Button>() != null)
            {
                continue;
            }

            if (text.text.Trim() == "Nice try tho")
            {
                return text;
            }

            fallback ??= text;
        }

        return fallback;
    }

    /// <summary>Puts a random AI fact on the death-screen message line.</summary>
    private void ShowRandomFact()
    {
        if (messageText == null || AiFacts.Length == 0)
        {
            return;
        }

        if (messageFontSize > 0f)
        {
            messageText.enableAutoSizing = false;
            messageText.fontSize = messageFontSize;
        }

        // Let long facts break onto a second line instead of running off one long line.
        messageText.enableWordWrapping = true;
        messageText.alignment = TextAlignmentOptions.Center;

        if (messageBoxSize.x > 0f && messageBoxSize.y > 0f)
        {
            messageText.rectTransform.sizeDelta = messageBoxSize;
        }

        messageText.text = AiFacts[Random.Range(0, AiFacts.Length)];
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

        ShowRandomFact();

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
