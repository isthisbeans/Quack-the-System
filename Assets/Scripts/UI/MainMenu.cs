using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Controls the main menu (Play / Options / Quit).
///
/// The three Button references can be assigned in the Inspector, but if you leave them
/// empty they are resolved automatically by name on Awake ("PlayButton", "OptionsButton",
/// "QuitButton"). Click handlers are added in code, so the menu works out of the box.
/// The public On*Pressed methods are also safe to hook up manually via a Button's OnClick.
/// </summary>
public class MainMenu : MonoBehaviour
{
    [Header("Scene to load on Play")]
    [Tooltip("Name of the Level Selection scene. Must be added to Build Settings.")]
    [SerializeField] private string levelSelectSceneName = "LevelSelect";

    [Header("Buttons (optional — auto-found by name if left empty)")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;

    [Tooltip("GameObject names used to auto-find the buttons when the slots above are empty.")]
    [SerializeField] private string playButtonName = "PlayButton";
    [SerializeField] private string optionsButtonName = "OptionsButton";
    [SerializeField] private string quitButtonName = "QuitButton";

    [Header("Options (optional)")]
    [Tooltip("Panel toggled by the Options button. Leave empty if you don't have one yet.")]
    [SerializeField] private GameObject optionsPanel;

    [Tooltip("Button inside the options panel that wipes saved player progress.")]
    [SerializeField] private Button resetProgressButton;
    [Tooltip("Button inside the options panel that closes it.")]
    [SerializeField] private Button returnButton;

    [SerializeField] private string resetProgressButtonName = "Reset";
    [SerializeField] private string returnButtonName = "Return";

    private void Awake()
    {
        if (playButton == null) playButton = FindButton(playButtonName);
        if (optionsButton == null) optionsButton = FindButton(optionsButtonName);
        if (quitButton == null) quitButton = FindButton(quitButtonName);
        if (resetProgressButton == null) resetProgressButton = FindButtonInOptionsPanel(resetProgressButtonName);
        if (returnButton == null) returnButton = FindButtonInOptionsPanel(returnButtonName);

        if (playButton != null) playButton.onClick.AddListener(OnPlayPressed);
        if (optionsButton != null) optionsButton.onClick.AddListener(OnOptionsPressed);
        if (quitButton != null) quitButton.onClick.AddListener(OnQuitPressed);
        if (resetProgressButton != null) resetProgressButton.onClick.AddListener(OnResetProgressPressed);
        if (returnButton != null) returnButton.onClick.AddListener(OnReturnPressed);
    }

    private static Button FindButton(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return null;
        var go = GameObject.Find(objectName);
        return go != null ? go.GetComponent<Button>() : null;
    }

    // Searches the options panel's children instead of the whole scene, so the
    // buttons are still found when the panel starts inactive (GameObject.Find
    // only sees active objects).
    private Button FindButtonInOptionsPanel(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return null;
        if (optionsPanel != null)
        {
            var child = optionsPanel.transform.Find(objectName);
            if (child != null) return child.GetComponent<Button>();
        }
        return FindButton(objectName);
    }

    /// <summary>Load the Level Selection scene.</summary>
    public void OnPlayPressed()
    {
        if (string.IsNullOrEmpty(levelSelectSceneName))
        {
            Debug.LogWarning("MainMenu: levelSelectSceneName is not set.");
            return;
        }

        SceneManager.LoadScene(levelSelectSceneName);
    }

    /// <summary>Toggle the options panel if one is assigned.</summary>
    public void OnOptionsPressed()
    {
        if (optionsPanel != null)
        {
            optionsPanel.SetActive(!optionsPanel.activeSelf);
        }
        else
        {
            Debug.Log("MainMenu: Options pressed (no options panel assigned yet).");
        }
    }

    /// <summary>Wipe saved player progress back to "only Stage 1 unlocked".</summary>
    public void OnResetProgressPressed()
    {
        ProgressManager.ResetSavedProgress();
        Debug.Log("MainMenu: player progress has been reset.");
    }

    /// <summary>Close the options panel.</summary>
    public void OnReturnPressed()
    {
        if (optionsPanel != null)
        {
            optionsPanel.SetActive(false);
        }
    }

    /// <summary>Quit the application (stops Play Mode in the editor).</summary>
    public void OnQuitPressed()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
