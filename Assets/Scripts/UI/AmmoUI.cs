using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the gun's ammo as a big "current / max" count just below the hearts. Only visible
/// while the gun is actually held (its <see cref="GunShoot"/> is active and enabled), so it
/// disappears when the gun is dropped. The Canvas and text are built at runtime, mirroring
/// <see cref="HeartsUI"/>, so no manual UI setup is needed. Drop this on the player.
/// </summary>
public class AmmoUI : MonoBehaviour
{
    [Tooltip("The gun whose ammo to display. Found automatically if left empty.")]
    [SerializeField] private GunShoot gun;

    [Tooltip("Optional font for the count. Left empty = TMP default.")]
    [SerializeField] private TMP_FontAsset countFont;

    [Tooltip("Size of the count text in pixels.")]
    [SerializeField] private float fontSize = 48f;

    [Tooltip("Distance from the top-left corner of the screen in pixels. The default y sits " +
             "just below a row of hearts.")]
    [SerializeField] private Vector2 padding = new Vector2(20f, 95f);

    private GameObject canvasObject;
    private TextMeshProUGUI countText;

    private void Start()
    {
        TryBindGun();
    }

    // Find a gun and hook up to it. Runs again from Update whenever the bound gun is
    // gone: the gun can change identity mid-level — a carried-over copy replaces the
    // scene's own (destroyed as a duplicate), or Zyn hands one over later.
    private void TryBindGun()
    {
        if (gun == null)
        {
            // Include inactive so the gun is found even while stored/dropped.
            gun = FindFirstObjectByType<GunShoot>(FindObjectsInactive.Include);
        }

        if (gun == null)
        {
            return;
        }

        if (canvasObject == null)
        {
            BuildUI();
        }

        gun.OnAmmoChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (gun != null)
        {
            gun.OnAmmoChanged -= Refresh;
        }
    }

    private void Update()
    {
        // The bound gun can be destroyed (scene-change duplicate) or only appear later
        // (Zyn's gift): keep looking until there's a live one.
        if (gun == null)
        {
            TryBindGun();
        }

        // Show the ammo only while the gun is being held — and never over the death or
        // level finished screens, which would otherwise be undone the frame after they
        // hide all UI.
        if (canvasObject != null)
        {
            bool held = gun != null && gun.isActiveAndEnabled &&
                        !DeathUI.IsDeathScreenOpen && !LevelExitDoor.IsLevelFinishedOpen;
            if (canvasObject.activeSelf != held)
            {
                canvasObject.SetActive(held);
            }
        }
    }

    private void BuildUI()
    {
        // A dedicated screen-space canvas so the ammo always draws on top of the game.
        canvasObject = new GameObject("AmmoCanvas");
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var textObject = new GameObject("AmmoCount");
        textObject.transform.SetParent(canvasObject.transform, false);

        countText = textObject.AddComponent<TextMeshProUGUI>();
        if (countFont != null)
        {
            countText.font = countFont;
        }
        countText.fontSize = fontSize;
        countText.alignment = TextAlignmentOptions.TopLeft;
        countText.raycastTarget = false;

        // Anchor to the top-left corner, sitting below the hearts.
        var rect = countText.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(300f, fontSize * 1.4f);
        rect.anchoredPosition = new Vector2(padding.x, -padding.y);
    }

    private void Refresh()
    {
        if (countText != null)
        {
            countText.text = gun.IsReloading ? "reloading..." : $"{gun.CurrentAmmo}/{gun.MagazineSize}";
        }
    }
}
