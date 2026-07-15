using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Undertale-intro-style cutscene for a level-select node: the whole screen goes black and
/// each line of text types out on it, one line per "slide". Press F (or Space/Enter) to
/// reveal the rest of a line while it is typing, press again to move to the next line.
/// After the last line the screen stays black and <c>onFinished</c> runs (loads the level),
/// so the level fades in from the cutscene instead of flashing the map first.
///
/// Put it on the same object as a <see cref="LevelNodeButton"/> and edit the lines in the
/// Inspector. <see cref="LevelSelectUI"/> finds it when wiring the node's click.
/// </summary>
public class LevelNodeCutscene : MonoBehaviour
{
    [Header("Text")]
    [Tooltip("The cutscene, one entry per black screen of text. Press F (or Space/Enter) " +
             "in game to continue to the next one.")]
    [TextArea(2, 6)]
    [SerializeField] private string[] lines =
    {
        "Long ago, this facility hummed with life...",
        "Then, one day, the machines stopped listening.",
        "Only a duck remains."
    };

    [Tooltip("Typewriter speed, in characters per second.")]
    [SerializeField] private float charactersPerSecond = 30f;

    [Tooltip("Font for the cutscene text. Left empty = BoldPixels SDF (from Resources), " +
             "or the TMP default if that can't be found.")]
    [SerializeField] private TMP_FontAsset font;

    [SerializeField] private float fontSize = 44f;

    [Tooltip("Colour of the cutscene text.")]
    [SerializeField] private Color textColor = Color.white;

    [Header("Input")]
    [Tooltip("Key that advances the cutscene (Space and Enter always work too).")]
    [SerializeField] private Key advanceKey = Key.F;

    [Header("Behaviour")]
    [Tooltip("Seconds for the black screen to fade in before the first line starts typing.")]
    [SerializeField] private float fadeInSeconds = 0.5f;

    [Tooltip("Play the cutscene only the first time this node is entered. Remembered in " +
             "PlayerPrefs (key 'CutsceneSeen_<node name>'), so it survives restarts.")]
    [SerializeField] private bool playOnlyOnce = false;

    private string PrefsKey => "CutsceneSeen_" + gameObject.name;

    private CanvasGroup screenGroup;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI continueHint;

    /// <summary>False when "play only once" is on and the cutscene was already watched.</summary>
    public bool ShouldPlay
    {
        get
        {
            if (lines == null || lines.Length == 0) return false;
            return !playOnlyOnce || PlayerPrefs.GetInt(PrefsKey, 0) == 0;
        }
    }

    /// <summary>Show the cutscene, then call <paramref name="onFinished"/> (e.g. load the level).</summary>
    public void Play(Action onFinished)
    {
        if (!ShouldPlay)
        {
            onFinished?.Invoke();
            return;
        }

        if (playOnlyOnce)
        {
            PlayerPrefs.SetInt(PrefsKey, 1);
            PlayerPrefs.Save();
        }

        StartCoroutine(RunCutscene(onFinished));
    }

    private IEnumerator RunCutscene(Action onFinished)
    {
        if (screenGroup == null)
        {
            BuildUI();
        }
        screenGroup.gameObject.SetActive(true);

        // Fade the black screen in over the level-select map.
        for (float time = 0f; time < fadeInSeconds; time += Time.unscaledDeltaTime)
        {
            screenGroup.alpha = time / fadeInSeconds;
            yield return null;
        }
        screenGroup.alpha = 1f;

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

        // Deliberately leave the black screen up: the scene load replaces it, so the level
        // appears straight out of the cutscene instead of flashing the map for a frame.
        bodyText.text = "";
        continueHint.enabled = false;
        onFinished?.Invoke();
    }

    // The advance key, Space or Enter. No mouse button, matching DialogueManager.
    private bool AdvancePressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               (keyboard[advanceKey].wasPressedThisFrame ||
                keyboard[Key.Space].wasPressedThisFrame ||
                keyboard[Key.Enter].wasPressedThisFrame);
    }

    // Build the cutscene screen in code: a fullscreen black canvas with the text centred
    // on it and a small "continue" hint at the bottom, like Undertale's intro.
    private void BuildUI()
    {
        if (font == null)
        {
            font = Resources.Load<TMP_FontAsset>("BoldPixels SDF");
        }

        // Created at the scene root, NOT under this node: this component lives inside the
        // level-select Canvas, and a Canvas nested in another Canvas is not screen-space —
        // it would just fill the node's rect instead of the whole screen.
        var canvasObject = new GameObject("CutsceneCanvas");

        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300; // above the dialogue box (200) and HUD (100)

        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        screenGroup = canvasObject.AddComponent<CanvasGroup>();
        screenGroup.alpha = 0f;

        // Fullscreen black cover. raycastTarget on, so nothing under it can be clicked.
        var cover = new GameObject("BlackScreen").AddComponent<Image>();
        cover.transform.SetParent(canvasObject.transform, false);
        cover.color = Color.black;
        cover.raycastTarget = true;
        Stretch(cover.rectTransform, Vector2.zero, Vector2.one);

        // The text, centred on screen with wide margins like Undertale's intro slides.
        bodyText = MakeText("Body", fontSize, textColor);
        bodyText.alignment = TextAlignmentOptions.Center;
        Stretch(bodyText.rectTransform, new Vector2(0.15f, 0.2f), new Vector2(0.85f, 0.8f));

        continueHint = MakeText("ContinueHint", 26f, new Color(1f, 1f, 1f, 0.4f));
        continueHint.fontStyle = FontStyles.Italic;
        continueHint.text = advanceKey + " ...";
        continueHint.alignment = TextAlignmentOptions.Bottom;
        Stretch(continueHint.rectTransform, new Vector2(0.15f, 0.05f), new Vector2(0.85f, 0.12f));

        canvasObject.SetActive(false);
    }

    private TextMeshProUGUI MakeText(string name, float size, Color color)
    {
        var textObject = new GameObject(name);
        textObject.transform.SetParent(screenGroup.transform, false);

        var text = textObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    // Anchor a rect to a normalised region of the screen.
    private static void Stretch(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
