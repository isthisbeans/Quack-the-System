using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A simple dialogue system. Shows a box at the bottom of the screen with a speaker name
/// and a typewriter-style line of text. The interact key (F by default) / Space / Enter
/// shows the whole line at once if it is still typing, otherwise moves to the next line.
/// While dialogue is on screen the player is frozen (optional, on by default).
///
/// No setup needed: the first script that calls <see cref="Instance"/> gets a manager
/// created automatically, and the UI is built at runtime like <see cref="HeartsUI"/> and
/// <see cref="AmmoUI"/>. To customise the font or colours, add a DialogueManager to the
/// scene yourself and set the fields in the Inspector.
///
/// Usage from any script:
/// <code>
///   DialogueManager.Instance.StartDialogue("Zyn", new[] { "Hello!", "Follow me." },
///       () => Debug.Log("dialogue finished"));
/// </code>
/// </summary>
public class DialogueManager : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Key that advances the dialogue (Space and Enter always work too).")]
    [SerializeField] private Key advanceKey = Key.F;

    [Header("Text")]
    [Tooltip("Font for all dialogue text. Left empty = BoldPixels SDF (from Resources), " +
             "or the TMP default if that can't be found.")]
    [SerializeField] private TMP_FontAsset font;

    [Tooltip("Typewriter speed, in characters per second.")]
    [SerializeField] private float charactersPerSecond = 40f;

    [Header("Box")]
    [Tooltip("Sprite for the dialogue box. Left empty = the UiElegant panel (from " +
             "Resources), or a plain dark box if that can't be found.")]
    [SerializeField] private Sprite boxSprite;

    [Tooltip("Tint applied over the box sprite. White = the sprite's own colours.")]
    [SerializeField] private Color boxTint = Color.white;

    [Tooltip("Colour of the speaker's name.")]
    [SerializeField] private Color speakerColor = new Color(1f, 0.85f, 0.3f);

    [Header("Player")]
    [Tooltip("Freeze the player while dialogue is on screen.")]
    [SerializeField] private bool lockPlayerDuringDialogue = true;

    [Header("Game")]
    [Tooltip("Pause the whole game (Time.timeScale = 0) while dialogue is on screen, so " +
             "enemies, bullets and timers all freeze. The dialogue itself keeps running " +
             "on unscaled time.")]
    [SerializeField] private bool pauseGameDuringDialogue = true;

    private static DialogueManager instance;

    /// <summary>The dialogue manager in the scene, created automatically if missing.</summary>
    public static DialogueManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<DialogueManager>();
            }
            if (instance == null)
            {
                instance = new GameObject("DialogueManager").AddComponent<DialogueManager>();
            }
            return instance;
        }
    }

    /// <summary>True while a dialogue is on screen.</summary>
    public bool IsDialogueActive { get; private set; }

    /// <summary>
    /// Static version of <see cref="IsDialogueActive"/> that doesn't create a manager
    /// just to answer "no". For guards like "don't shoot while a dialogue is open".
    /// </summary>
    public static bool IsAnyDialogueActive => instance != null && instance.IsDialogueActive;

    /// <summary>The interact key, so triggers can listen for the same key the box uses.</summary>
    public Key AdvanceKey => advanceKey;

    private GameObject panel;
    private TextMeshProUGUI speakerText;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI continueHint;

    // True while THIS manager holds the game paused, so it never stomps on a pause it
    // doesn't own (death screen, level-complete overlay) and always undoes its own.
    private bool pausedGame;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    /// <summary>
    /// Show a conversation, one line at a time. Calls <paramref name="onFinished"/> when
    /// the last line has been dismissed. Ignored if a dialogue is already running.
    /// </summary>
    public void StartDialogue(string speaker, string[] lines, Action onFinished = null)
    {
        if (IsDialogueActive)
        {
            Debug.LogWarning("DialogueManager: dialogue already running, ignoring StartDialogue.");
            return;
        }
        if (lines == null || lines.Length == 0)
        {
            onFinished?.Invoke();
            return;
        }

        StartCoroutine(RunDialogue(speaker, lines, onFinished));
    }

    private IEnumerator RunDialogue(string speaker, string[] lines, Action onFinished)
    {
        IsDialogueActive = true;

        // Freeze the world: enemies, bullets and anything driven by scaled time stop
        // while the box is open. The dialogue itself runs on unscaled time below.
        if (pauseGameDuringDialogue)
        {
            Time.timeScale = 0f;
            pausedGame = true;
        }

        // Skip a frame so the key press that STARTED the dialogue (e.g. interacting with
        // a DialogueTrigger) isn't also read as "skip the first line".
        yield return null;

        if (panel == null)
        {
            BuildUI();
        }

        PlayerMovement player = null;
        if (lockPlayerDuringDialogue)
        {
            player = FindAnyObjectByType<PlayerMovement>();
            if (player != null)
            {
                player.SetMovementLocked(true);
            }
        }

        panel.SetActive(true);
        speakerText.text = speaker;

        foreach (string line in lines)
        {
            // Type the line out one character at a time. Pressing the advance key while
            // it is still typing reveals the whole line instead.
            bodyText.text = line;
            bodyText.maxVisibleCharacters = 0;
            continueHint.enabled = false;

            float visible = 0f;
            while (bodyText.maxVisibleCharacters < line.Length)
            {
                if (AdvancePressed())
                {
                    bodyText.maxVisibleCharacters = line.Length;
                    break;
                }

                // Unscaled so the typewriter keeps ticking while the game is paused.
                visible += charactersPerSecond * Time.unscaledDeltaTime;
                bodyText.maxVisibleCharacters = Mathf.Min(line.Length, Mathf.FloorToInt(visible));
                yield return null;
            }

            // Wait a frame so the press that finished the typing doesn't also skip the line.
            continueHint.enabled = true;
            yield return null;

            while (!AdvancePressed())
            {
                yield return null;
            }
            yield return null;
        }

        panel.SetActive(false);
        IsDialogueActive = false;

        if (pausedGame)
        {
            Time.timeScale = 1f;
            pausedGame = false;
        }

        if (player != null)
        {
            player.SetMovementLocked(false);
        }

        onFinished?.Invoke();
    }

    private void OnDestroy()
    {
        // Never leave the game frozen if the manager is destroyed mid-dialogue
        // (scene change, quitting to menu).
        if (pausedGame)
        {
            Time.timeScale = 1f;
            pausedGame = false;
        }
    }

    // The interact key, Space or Enter. Deliberately no mouse button: left click fires the gun.
    private bool AdvancePressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               (keyboard[advanceKey].wasPressedThisFrame ||
                keyboard[Key.Space].wasPressedThisFrame ||
                keyboard[Key.Enter].wasPressedThisFrame);
    }

    // Build the whole dialogue box in code: a screen-space canvas with a panel at the
    // bottom holding the speaker name, the line of text, and a small "continue" hint.
    private void BuildUI()
    {
        // Default look, unless overridden in the Inspector: the project's pixel font and
        // the UiElegant panel. Both live in Assets/Resources so they load without setup.
        if (font == null)
        {
            font = Resources.Load<TMP_FontAsset>("BoldPixels SDF");
        }
        if (boxSprite == null)
        {
            foreach (Sprite sprite in Resources.LoadAll<Sprite>("UiElegant"))
            {
                if (sprite.name == "UiElegant_133")
                {
                    boxSprite = sprite;
                    break;
                }
            }
        }

        var canvasObject = new GameObject("DialogueCanvas");
        canvasObject.transform.SetParent(transform, false);

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // above hearts/ammo (100)

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // The box, anchored to the bottom middle of the screen.
        panel = new GameObject("DialogueBox");
        panel.transform.SetParent(canvasObject.transform, false);

        var background = panel.AddComponent<Image>();
        if (boxSprite != null)
        {
            // 9-sliced so the border stays crisp however the box is sized.
            background.sprite = boxSprite;
            background.type = Image.Type.Sliced;
            background.color = boxTint;
        }
        else
        {
            background.color = new Color(0f, 0f, 0f, 0.85f);
        }
        background.raycastTarget = false;

        var panelRect = background.rectTransform;
        panelRect.anchorMin = new Vector2(0.5f, 0f);
        panelRect.anchorMax = new Vector2(0.5f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.sizeDelta = new Vector2(1200f, 190f);
        panelRect.anchoredPosition = new Vector2(0f, 40f);

        // Insets keep the text inside the box sprite's 30px-thick drawn frame.
        speakerText = MakeText("Speaker", 40f, FontStyles.Bold);
        speakerText.color = speakerColor;
        SetRect(speakerText.rectTransform, new Vector2(45f, -30f), new Vector2(-45f, -70f));

        bodyText = MakeText("Body", 34f, FontStyles.Normal);
        SetRect(bodyText.rectTransform, new Vector2(45f, -72f), new Vector2(-45f, -150f));

        continueHint = MakeText("ContinueHint", 26f, FontStyles.Italic);
        continueHint.text = advanceKey + " ...";
        continueHint.alignment = TextAlignmentOptions.BottomRight;
        continueHint.color = new Color(1f, 1f, 1f, 0.5f);
        SetRect(continueHint.rectTransform, new Vector2(45f, -122f), new Vector2(-45f, -152f));

        panel.SetActive(false);
    }

    private TextMeshProUGUI MakeText(string name, float size, FontStyles style)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(panel.transform, false);

        var text = textObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.raycastTarget = false;
        return text;
    }

    // Stretch a text rect across the panel, inset by offsets from the panel's top edge.
    private static void SetRect(RectTransform rect, Vector2 topLeft, Vector2 bottomRight)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(topLeft.x, bottomRight.y);
        rect.offsetMax = new Vector2(bottomRight.x, topLeft.y);
    }
}
