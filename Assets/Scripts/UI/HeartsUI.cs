using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Draws the player's health as a row of hearts in the top-left of the screen using the
/// HeartSlot sprite (Full / Half / Empty frames). The Canvas and heart images are built
/// at runtime, so no manual UI setup is needed — just assign the three heart sprites and
/// drop this on the player (or any object).
/// </summary>
public class HeartsUI : MonoBehaviour
{
    [Tooltip("The health source to display. Found automatically if left empty.")]
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Heart sprites (from HeartSlot.png)")]
    [SerializeField] private Sprite fullHeart;
    [SerializeField] private Sprite halfHeart;
    [SerializeField] private Sprite emptyHeart;

    [Header("Layout")]
    [Tooltip("Size of each heart in pixels.")]
    [SerializeField] private float heartSize = 48f;

    [Tooltip("Gap between hearts in pixels.")]
    [SerializeField] private float spacing = 6f;

    [Tooltip("Distance from the top-left corner of the screen in pixels.")]
    [SerializeField] private Vector2 padding = new Vector2(20f, 20f);

    private readonly List<Image> hearts = new List<Image>();

    private void Start()
    {
        if (playerHealth == null)
        {
            playerHealth = FindAnyObjectByType<PlayerHealth>();
        }

        if (playerHealth == null)
        {
            Debug.LogWarning("HeartsUI: no PlayerHealth found, hearts won't update.");
            return;
        }

        BuildHearts();
        playerHealth.OnHealthChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= Refresh;
        }
    }

    private void BuildHearts()
    {
        // A dedicated screen-space canvas so the hearts always draw on top of the game.
        var canvasObject = new GameObject("HeartsCanvas");
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        int count = Mathf.CeilToInt(playerHealth.MaxHealth);
        for (int i = 0; i < count; i++)
        {
            var heartObject = new GameObject($"Heart_{i}");
            heartObject.transform.SetParent(canvasObject.transform, false);

            var image = heartObject.AddComponent<Image>();
            image.sprite = fullHeart;
            image.raycastTarget = false;
            // Crisp pixel-art scaling instead of mush.
            image.preserveAspect = true;

            var rect = image.rectTransform;
            // Anchor to the top-left corner and lay hearts out to the right.
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(heartSize, heartSize);
            rect.anchoredPosition = new Vector2(
                padding.x + i * (heartSize + spacing),
                -padding.y);

            hearts.Add(image);
        }
    }

    private void Refresh()
    {
        float hp = playerHealth.CurrentHealth;
        for (int i = 0; i < hearts.Count; i++)
        {
            // How much of this particular heart is filled.
            float heartValue = hp - i;
            hearts[i].sprite = heartValue >= 1f ? fullHeart
                             : heartValue >= 0.5f ? halfHeart
                             : emptyHeart;
        }
    }
}
