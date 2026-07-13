using UnityEngine;
using UnityEngine.InputSystem;

public class MenuController : MonoBehaviour
{
    public GameObject menuCanvas;

    /// <summary>
    /// True while the menu is open. Gameplay input (e.g. shooting) should check this
    /// and stay inactive so clicks on the menu don't leak into the game.
    /// </summary>
    public static bool IsMenuOpen { get; private set; }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        menuCanvas.SetActive(false);
        IsMenuOpen = false;
    }

    // Update is called once per frame
    void Update()
    {
        if (Keyboard.current.tabKey.wasPressedThisFrame)
        {
            menuCanvas.SetActive(!menuCanvas.activeSelf);
            IsMenuOpen = menuCanvas.activeSelf;
        }
    }

    void OnDisable()
    {
        // Reset when leaving the scene so a stale "open" state can't block shooting elsewhere.
        IsMenuOpen = false;
    }
}
