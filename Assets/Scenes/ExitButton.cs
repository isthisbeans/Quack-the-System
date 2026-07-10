using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Makes a UI button exit to the level selection scene — same behavior as the Exit
/// button on the death screen (<see cref="DeathUI"/>). Attach to any UI object (a Button
/// component is added automatically) and it wires itself up; no Inspector event setup
/// needed. Used by the in-game menu's Exit tab.
/// </summary>
[RequireComponent(typeof(Button))]
public class ExitButton : MonoBehaviour
{
    [Tooltip("Scene this button loads. Must be in the build settings.")]
    [SerializeField] private string sceneName = "LevelSelect";

    private void Start()
    {
        GetComponent<Button>().onClick.AddListener(Exit);
    }

    private void Exit()
    {
        // Always un-freeze first, in case the game was paused when this was clicked.
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
