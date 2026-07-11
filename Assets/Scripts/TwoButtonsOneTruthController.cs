using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// "Two Buttons, One Truth" — a calm, reflective quiz about how people lean on AI
/// too much these days. A short claim appears with two buttons (Real / Made Up) whose
/// sides are randomized each round. There is no timer: the player answers, reads a
/// one-line "why" explanation, then taps <b>Next</b> to move on at their own pace.
/// Runs through the whole claim pool (shuffled, no immediate repeats) then shows a
/// score summary.
///
/// The UI is dressed in a neon "cyber" theme whose sprites (chamfered panels with
/// glowing edges, a grid backdrop, CRT scanlines) are generated procedurally at
/// runtime, with animated pulse/flicker glow — so no image assets are needed.
///
/// Wiring: just drop this on an empty GameObject in a scene and press Play. If the UI
/// references below are left empty it builds the entire Canvas (and an EventSystem if
/// the scene has none) at runtime, so it works out of the box. You can also hand-wire
/// the references in the Inspector to use your own art/layout instead.
/// </summary>
public class TwoButtonsOneTruthController : MonoBehaviour
{
    /// <summary>
    /// True while a quiz session is on screen. Gameplay input (like <see cref="GunShoot"/>)
    /// checks this so clicking the answer buttons doesn't also fire the gun.
    /// </summary>
    public static bool IsSessionOpen { get; private set; }

    /// <summary>
    /// Spawns the quiz as an overlay in the current scene (the UI is built at runtime).
    /// <paramref name="rounds"/> = 0 plays the whole claim pool. When the player presses
    /// CONTINUE on the score summary the overlay destroys itself and
    /// <paramref name="onCompleted"/> runs.
    /// </summary>
    public static TwoButtonsOneTruthController Launch(int rounds, System.Action onCompleted)
    {
        var go = new GameObject("TwoButtonsOneTruth");
        go.SetActive(false); // hold Awake until the fields below are set
        var controller = go.AddComponent<TwoButtonsOneTruthController>();
        controller.roundLimit = rounds;
        controller.onCompleted = onCompleted;
        go.SetActive(true);
        return controller;
    }

    [System.Serializable]
    public class ClaimData
    {
        public int id;
        [TextArea] public string text;
        public bool isReal;
        [TextArea] public string explanation;
    }

    [Header("Feedback tuning")]
    [Tooltip("How long the green/red feedback flash lasts before settling back to idle.")]
    [SerializeField] private float feedbackFlashTime = 0.35f;
    [Tooltip("0 = play the whole pool once. Otherwise stop after this many rounds.")]
    [SerializeField] private int roundLimit = 0;

    [Header("Theme")]
    [Tooltip("Pixel font for all text. Left empty = TMP default. The scene wires BoldPixels SDF.")]
    [SerializeField] private TMP_FontAsset cyberFont;

    [Header("UI references (optional — auto-built if left empty)")]
    [SerializeField] private TMP_Text claimLabel;
    [SerializeField] private TMP_Text explanationLabel;
    [SerializeField] private TMP_Text scoreLabel;
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Image panelImage;

    [Header("Claim pool")]
    [Tooltip("Left empty = the default AI-overuse data set is loaded on Awake.")]
    [SerializeField] private List<ClaimData> claims = new List<ClaimData>();

    // --- Cyber palette ---
    private static readonly Color NeonCyan = new Color(0.05f, 0.92f, 1f);
    private static readonly Color NeonMagenta = new Color(1f, 0.18f, 0.62f);
    private static readonly Color NeonIndigo = new Color(0.55f, 0.62f, 1f);
    private static readonly Color BgBase = new Color(0.03f, 0.04f, 0.08f, 1f);
    private static readonly Color PanelFill = new Color(0.05f, 0.09f, 0.17f, 0.95f);
    private static readonly Color ButtonFill = new Color(0.04f, 0.07f, 0.13f, 1f);

    // Idle/flash tints applied on top of the panel sprite.
    private static readonly Color FlashCorrect = new Color(0.35f, 1f, 0.55f, 1f);
    private static readonly Color FlashWrong = new Color(1f, 0.3f, 0.4f, 1f);
    // Fallback flat colours when the caller wired their own art (no generated sprites).
    private static readonly Color RealTint = new Color(0.20f, 0.55f, 0.85f, 1f);
    private static readonly Color FakeTint = new Color(0.78f, 0.45f, 0.20f, 1f);

    private Sprite realButtonSprite;
    private Sprite fakeButtonSprite;
    private Color panelIdleColor = new Color(0.12f, 0.13f, 0.18f, 0.95f);
    private bool usingSprites;

    // --- Animated glow ---
    private class Glow
    {
        public Image img;
        public Color color;
        public float baseA, amp, speed, phase, flickerT;
    }
    private class TextGlow
    {
        public TMP_Text tmp;
        public Color color;
        public float speed, phase, flickerT;
    }
    private readonly List<Glow> glows = new List<Glow>();
    private readonly List<TextGlow> textGlows = new List<TextGlow>();
    private Glow leftGlow, rightGlow, nextGlow;

    private readonly List<int> shuffleBag = new List<int>();
    private int lastShownIndex = -1;
    private ClaimData currentClaim;
    private bool leftIsReal;         // does the left button mean "Real" this round?
    private bool answered;           // has the player answered the current claim?
    private bool advanceRequested;   // has the player pressed Next?
    private bool inputLocked = true; // blocks answer clicks outside the answer window

    private int score;
    private int correctCount;

    // Set via Launch(): runs when the player presses CONTINUE on the score summary.
    private System.Action onCompleted;
    private bool summaryShown;

    private void Awake()
    {
        IsSessionOpen = true;

        if (claims == null || claims.Count == 0)
        {
            claims = BuildDefaultClaims();
        }

        // When spawned via Launch() nothing wires the font, so fall back to the same
        // pixel font DialogueManager uses (it lives in Resources).
        if (cyberFont == null)
        {
            cyberFont = Resources.Load<TMP_FontAsset>("BoldPixels SDF");
        }

        // If any core reference is missing, build the whole UI so the scene "just works".
        if (claimLabel == null || leftButton == null || rightButton == null || nextButton == null)
        {
            BuildUI();
        }

        leftButton.onClick.AddListener(() => OnButtonPressed(isLeft: true));
        rightButton.onClick.AddListener(() => OnButtonPressed(isLeft: false));
        nextButton.onClick.AddListener(OnNextPressed);
    }

    private void Start()
    {
        StartCoroutine(RunGame());
    }

    // Drives the neon pulse + flicker every frame.
    private void Update()
    {
        float t = Time.unscaledTime;

        for (int i = 0; i < glows.Count; i++)
        {
            var g = glows[i];
            if (g.img == null || !g.img.gameObject.activeInHierarchy) continue;

            float pulse = g.baseA + Mathf.Sin(t * g.speed + g.phase) * g.amp;

            if (g.flickerT <= 0f && Random.value < 0.003f) g.flickerT = Random.Range(0.04f, 0.12f);
            float flick = 1f;
            if (g.flickerT > 0f) { g.flickerT -= Time.deltaTime; flick = Random.Range(0.6f, 0.85f); }

            var c = g.color;
            c.a = Mathf.Clamp01(pulse * flick);
            g.img.color = c;
        }

        for (int i = 0; i < textGlows.Count; i++)
        {
            var tg = textGlows[i];
            if (tg.tmp == null || !tg.tmp.gameObject.activeInHierarchy) continue;

            float brightness = 0.9f + Mathf.Sin(t * tg.speed + tg.phase) * 0.1f;

            if (tg.flickerT <= 0f && Random.value < 0.0025f) tg.flickerT = Random.Range(0.03f, 0.09f);
            if (tg.flickerT > 0f) { tg.flickerT -= Time.deltaTime; brightness *= Random.Range(0.7f, 0.88f); }

            var c = tg.color * brightness;
            c.a = 1f;
            tg.tmp.color = c;
        }
    }

    // ----------------------------------------------------------------- game loop

    private IEnumerator RunGame()
    {
        score = 0;
        correctCount = 0;
        UpdateScoreLabel();

        int totalRounds = roundLimit > 0 ? roundLimit : claims.Count;

        for (int i = 0; i < totalRounds; i++)
        {
            bool isLast = i == totalRounds - 1;
            yield return StartCoroutine(PlayRound(isLast));
        }

        ShowSummary(totalRounds);
    }

    private IEnumerator PlayRound(bool isLast)
    {
        currentClaim = NextClaim();
        answered = false;
        advanceRequested = false;

        // Randomize which side is "Real" each round.
        leftIsReal = Random.value < 0.5f;
        SetButtonLabel(leftButton, leftIsReal);
        SetButtonLabel(rightButton, !leftIsReal);

        claimLabel.text = currentClaim.text;
        if (explanationLabel != null) explanationLabel.text = string.Empty;
        SetPanelColor(panelIdleColor);
        SetAnswerButtonsVisible(true);
        SetAnswerButtonsInteractable(true);
        SetNextVisible(false);

        inputLocked = false;

        // Wait for the player to answer.
        while (!answered)
        {
            yield return null;
        }

        // The "why" line is only shown after the answer. Now reveal Next and wait for it.
        SetNextLabel(isLast ? "SEE RESULTS >" : "NEXT >");
        SetNextVisible(true);

        while (!advanceRequested)
        {
            yield return null;
        }
    }

    private void OnButtonPressed(bool isLeft)
    {
        if (inputLocked || answered) return;
        bool playerSaidReal = isLeft ? leftIsReal : !leftIsReal;
        Resolve(playerSaidReal);
    }

    private void OnNextPressed()
    {
        // On the summary screen the same button reads CONTINUE and closes the session.
        if (summaryShown)
        {
            var callback = onCompleted;
            onCompleted = null;
            Destroy(gameObject); // takes the runtime-built canvas (a child) with it
            callback?.Invoke();
            return;
        }

        // Ignore Next until the current claim has actually been answered.
        if (!answered) return;
        advanceRequested = true;
    }

    private void OnDestroy()
    {
        IsSessionOpen = false;
    }

    private void Resolve(bool playerSaidReal)
    {
        answered = true;
        inputLocked = true;
        SetAnswerButtonsInteractable(false);

        bool correct = playerSaidReal == currentClaim.isReal;
        if (correct)
        {
            score++;
            correctCount++;
        }

        UpdateScoreLabel();

        SetPanelColor(correct ? FlashCorrect : FlashWrong);
        if (explanationLabel != null)
        {
            string verdict = currentClaim.isReal ? "REAL" : "MADE UP";
            string head = correct ? "ACCESS GRANTED" : "ACCESS DENIED";
            explanationLabel.text = $"<b>{head}</b>  //  this one is {verdict}\n{currentClaim.explanation}";
        }

        StartCoroutine(FadePanelBack());
    }

    private IEnumerator FadePanelBack()
    {
        yield return new WaitForSeconds(feedbackFlashTime);
        SetPanelColor(panelIdleColor);
    }

    // ----------------------------------------------------------------- claim pool

    /// <summary>Draws the next claim from a reshuffling bag, avoiding an immediate repeat.</summary>
    private ClaimData NextClaim()
    {
        if (shuffleBag.Count == 0)
        {
            for (int i = 0; i < claims.Count; i++) shuffleBag.Add(i);
            Shuffle(shuffleBag);

            // Avoid the last claim of the previous bag repeating as the first of the new one.
            if (claims.Count > 1 && shuffleBag[0] == lastShownIndex)
            {
                (shuffleBag[0], shuffleBag[shuffleBag.Count - 1]) = (shuffleBag[shuffleBag.Count - 1], shuffleBag[0]);
            }
        }

        int index = shuffleBag[shuffleBag.Count - 1];
        shuffleBag.RemoveAt(shuffleBag.Count - 1);
        lastShownIndex = index;
        return claims[index];
    }

    private static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    // ----------------------------------------------------------------- helpers

    private void SetButtonLabel(Button button, bool meansReal)
    {
        var img = button.GetComponent<Image>();
        if (img != null)
        {
            if (usingSprites)
            {
                img.sprite = meansReal ? realButtonSprite : fakeButtonSprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }
            else
            {
                img.color = meansReal ? RealTint : FakeTint;
            }
        }

        var label = button.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.text = meansReal ? "REAL" : "MADE UP";
            if (usingSprites) label.color = meansReal ? NeonCyan : NeonMagenta;
        }

        // Keep the button's glow halo colour/sprite in sync with its current meaning.
        if (usingSprites)
        {
            Glow glow = button == leftButton ? leftGlow : (button == rightButton ? rightGlow : null);
            if (glow != null)
            {
                glow.color = meansReal ? NeonCyan : NeonMagenta;
                if (glow.img != null) glow.img.sprite = meansReal ? realButtonSprite : fakeButtonSprite;
            }
        }
    }

    private void SetNextLabel(string text)
    {
        if (nextButton == null) return;
        var label = nextButton.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = text;
    }

    private void SetAnswerButtonsInteractable(bool value)
    {
        if (leftButton != null) leftButton.interactable = value;
        if (rightButton != null) rightButton.interactable = value;
    }

    private void SetAnswerButtonsVisible(bool value)
    {
        if (leftButton != null) leftButton.gameObject.SetActive(value);
        if (rightButton != null) rightButton.gameObject.SetActive(value);
        if (leftGlow != null && leftGlow.img != null) leftGlow.img.gameObject.SetActive(value);
        if (rightGlow != null && rightGlow.img != null) rightGlow.img.gameObject.SetActive(value);
    }

    private void SetNextVisible(bool value)
    {
        if (nextButton != null) nextButton.gameObject.SetActive(value);
        if (nextGlow != null && nextGlow.img != null) nextGlow.img.gameObject.SetActive(value);
    }

    private void SetPanelColor(Color c)
    {
        if (panelImage != null) panelImage.color = c;
    }

    private void UpdateScoreLabel()
    {
        if (scoreLabel == null) return;
        scoreLabel.text = $"SCORE {score:00}";
    }

    private void ShowSummary(int totalRounds)
    {
        inputLocked = true;
        SetAnswerButtonsInteractable(false);
        SetAnswerButtonsVisible(false);
        SetNextVisible(false);

        SetPanelColor(panelIdleColor);
        claimLabel.text = $"<b>SESSION COMPLETE</b>\n{correctCount} / {totalRounds} correct.";
        if (explanationLabel != null)
        {
            explanationLabel.text =
                "AI is a helpful tool — but it runs best in small doses.\n" +
                "Leaning on it for everything dulls the skills, effort, and real connections that keep you sharp.";
        }

        // Launched from a level: let the player close the overlay and hand back control.
        if (onCompleted != null)
        {
            summaryShown = true;
            SetNextLabel("CONTINUE >");
            SetNextVisible(true);
        }
    }

    // ----------------------------------------------------------------- runtime UI

    private void BuildUI()
    {
        usingSprites = true;
        EnsureEventSystem();

        // Bake the neon sprite set once.
        Sprite panelSprite = MakeNeonPanelSprite(96, 22, 3, PanelFill, NeonCyan);
        Sprite gridSprite = MakeGridSprite(48, new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, 0.07f), BgBase);
        Sprite scanSprite = MakeScanlineSprite(6, new Color(0f, 0f, 0f, 0.16f));
        realButtonSprite = MakeNeonPanelSprite(72, 16, 3, ButtonFill, NeonCyan);
        fakeButtonSprite = MakeNeonPanelSprite(72, 16, 3, ButtonFill, NeonMagenta);
        Sprite nextSprite = MakeNeonPanelSprite(64, 12, 3, ButtonFill, NeonIndigo);

        panelIdleColor = Color.white; // the panel colour lives in the sprite now.

        // Canvas
        var canvasGO = new GameObject("TwoButtonsOneTruth Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // Grid backdrop
        var bg = CreateImage("Background", canvasGO.transform, Color.white);
        Stretch(bg.rectTransform);
        bg.sprite = gridSprite;
        bg.type = Image.Type.Tiled;

        // Central panel (neon chamfered frame)
        if (panelImage == null)
        {
            panelImage = CreateImage("Panel", canvasGO.transform, Color.white);
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            var prt = panelImage.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1120, 660);

            // Halo glow behind the whole panel.
            CreateGlow("PanelGlow", canvasGO.transform, panelSprite, NeonCyan, prt, 28f, 0.22f, 0.10f);
        }

        // Title
        var title = CreateText("Title", panelImage.transform, "> REAL or MADE UP ?", 46, FontStyles.Bold);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -62), new Vector2(1000, 74));
        title.color = NeonCyan;
        title.characterSpacing = 6f;
        RegisterTextGlow(title, NeonCyan);

        // Claim text
        if (claimLabel == null)
        {
            claimLabel = CreateText("Claim", panelImage.transform, "", 40, FontStyles.Normal);
            Anchor(claimLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -280), new Vector2(980, 270));
            claimLabel.color = new Color(0.9f, 0.95f, 1f);
        }

        // Answer buttons (glow created first so it sits behind the button)
        if (leftButton == null)
        {
            leftButton = CreateButton("LeftButton", panelImage.transform, realButtonSprite, NeonCyan);
            Anchor(((RectTransform)leftButton.transform), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-265, 215), new Vector2(430, 120));
            leftGlow = CreateGlow("LeftGlow", panelImage.transform, realButtonSprite, NeonCyan, (RectTransform)leftButton.transform, 22f, 0.34f, 0.16f);
        }
        if (rightButton == null)
        {
            rightButton = CreateButton("RightButton", panelImage.transform, fakeButtonSprite, NeonMagenta);
            Anchor(((RectTransform)rightButton.transform), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(265, 215), new Vector2(430, 120));
            rightGlow = CreateGlow("RightGlow", panelImage.transform, fakeButtonSprite, NeonMagenta, (RectTransform)rightButton.transform, 22f, 0.34f, 0.16f);
        }

        // Explanation (shown after answering)
        if (explanationLabel == null)
        {
            explanationLabel = CreateText("Explanation", panelImage.transform, "", 26, FontStyles.Normal);
            Anchor(explanationLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 122), new Vector2(1000, 135));
            explanationLabel.color = new Color(0.75f, 0.85f, 0.95f);
        }

        // Next button (hidden until answered)
        if (nextButton == null)
        {
            nextButton = CreateButton("NextButton", panelImage.transform, nextSprite, NeonIndigo);
            SetNextLabel("NEXT >");
            Anchor(((RectTransform)nextButton.transform), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 42), new Vector2(340, 72));
            nextGlow = CreateGlow("NextGlow", panelImage.transform, nextSprite, NeonIndigo, (RectTransform)nextButton.transform, 18f, 0.34f, 0.16f);
            SetNextVisible(false);
        }

        // Score readout
        if (scoreLabel == null)
        {
            scoreLabel = CreateText("Score", canvasGO.transform, "SCORE 00", 34, FontStyles.Bold);
            Anchor(scoreLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(250, -52), new Vector2(420, 60));
            scoreLabel.alignment = TextAlignmentOptions.Left;
            scoreLabel.color = NeonCyan;
            scoreLabel.characterSpacing = 4f;
            RegisterTextGlow(scoreLabel, NeonCyan);
        }

        // CRT scanline overlay on top (never blocks clicks).
        var scan = CreateImage("Scanlines", canvasGO.transform, Color.white);
        Stretch(scan.rectTransform);
        scan.sprite = scanSprite;
        scan.type = Image.Type.Tiled;
        scan.raycastTarget = false;
        scan.transform.SetAsLastSibling();
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.transform.SetParent(transform, false);
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private TMP_Text CreateText(string name, Transform parent, string text, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        if (cyberFont != null) tmp.font = cyberFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = true;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    private Button CreateButton(string name, Transform parent, Sprite sprite, Color labelColor)
    {
        var img = CreateImage(name, parent, Color.white);
        if (sprite != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
        }
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;

        // Neon-friendly press/hover feedback.
        var colors = button.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        button.colors = colors;

        var label = CreateText("Label", img.transform, "", 40, FontStyles.Bold);
        Stretch(label.rectTransform);
        label.color = labelColor;
        return button;
    }

    /// <summary>Creates a soft glow halo behind <paramref name="target"/> and registers it for animation.</summary>
    private Glow CreateGlow(string name, Transform parent, Sprite sprite, Color color,
        RectTransform target, float pad, float baseA, float amp)
    {
        var img = CreateImage(name, parent, color);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        img.raycastTarget = false;

        var rt = img.rectTransform;
        rt.anchorMin = target.anchorMin;
        rt.anchorMax = target.anchorMax;
        rt.pivot = target.pivot;
        rt.anchoredPosition = target.anchoredPosition;
        rt.sizeDelta = target.sizeDelta + new Vector2(pad, pad);
        // Slot the glow just behind its target in the sibling order.
        rt.SetSiblingIndex(target.GetSiblingIndex());

        var g = new Glow
        {
            img = img,
            color = color,
            baseA = baseA,
            amp = amp,
            speed = Random.Range(2.4f, 3.6f),
            phase = Random.Range(0f, 6.28f)
        };
        glows.Add(g);
        return g;
    }

    private void RegisterTextGlow(TMP_Text tmp, Color color)
    {
        textGlows.Add(new TextGlow
        {
            tmp = tmp,
            color = color,
            speed = Random.Range(2.6f, 3.8f),
            phase = Random.Range(0f, 6.28f)
        });
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 anchoredPos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
    }

    // ----------------------------------------------------------------- procedural sprites

    /// <summary>
    /// A dark, semi-transparent panel with chamfered ("cut") corners and a bright neon
    /// edge plus a soft inner glow. Returned as a 9-sliced sprite so it scales cleanly.
    /// </summary>
    private static Sprite MakeNeonPanelSprite(int size, int chamfer, int border, Color fill, Color edge)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        var px = new Color[size * size];
        int glow = 6; // inner glow falloff in pixels

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = ShapeDistance(x, y, size, size, chamfer); // >0 inside, distance to edge
                Color c;
                if (d < 0f)
                {
                    c = Color.clear;
                }
                else if (d < border)
                {
                    c = edge; // solid neon rim
                }
                else
                {
                    // fill, with the neon colour bleeding a little way inward
                    float t = Mathf.Clamp01(1f - (d - border) / glow);
                    c = Color.Lerp(fill, edge, t * 0.5f);
                    c.a = fill.a;
                }
                px[y * size + x] = c;
            }
        }

        tex.SetPixels(px);
        tex.Apply();

        int b = chamfer + border + 4;
        var slice = new Vector4(b, b, b, b);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, slice);
    }

    /// <summary>Signed distance from a chamfered rectangle: positive inside, negative outside.</summary>
    private static float ShapeDistance(int x, int y, int w, int h, int chamfer)
    {
        // Straight edges
        float dEdge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
        // 45-degree corner cuts (perpendicular distance ~ axis-sum / sqrt2)
        const float inv = 0.70710678f;
        float dChamfer = Mathf.Min(
            Mathf.Min((x + y) - chamfer, (w - 1 - x) + y - chamfer),
            Mathf.Min(x + (h - 1 - y) - chamfer, (w - 1 - x) + (h - 1 - y) - chamfer)) * inv;
        return Mathf.Min(dEdge, dChamfer);
    }

    /// <summary>A tileable grid cell: faint neon lines on the two leading edges.</summary>
    private static Sprite MakeGridSprite(int cell, Color line, Color bg)
    {
        var tex = new Texture2D(cell, cell, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        var px = new Color[cell * cell];
        for (int y = 0; y < cell; y++)
        {
            for (int x = 0; x < cell; x++)
            {
                bool onLine = x == 0 || y == 0;
                px[y * cell + x] = onLine ? Color.Lerp(bg, line, 1f) : bg;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, cell, cell), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>A tileable CRT scanline: one dark row per band.</summary>
    private static Sprite MakeScanlineSprite(int band, Color lineColor)
    {
        var tex = new Texture2D(1, band, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        var px = new Color[band];
        for (int y = 0; y < band; y++)
        {
            px[y] = y == 0 ? lineColor : Color.clear;
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, 1, band), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // ----------------------------------------------------------------- default data

    private static List<ClaimData> BuildDefaultClaims()
    {
        return new List<ClaimData>
        {
            new ClaimData { id = 1, isReal = true,
                text = "Some students now let AI do their homework instead of learning it themselves.",
                explanation = "True — and skipping the learning means the skills never really stick." },
            new ClaimData { id = 2, isReal = true,
                text = "Leaning on AI for every answer can weaken your own memory and problem-solving over time.",
                explanation = "True. When a tool does all the thinking, those mental muscles get less practice." },
            new ClaimData { id = 3, isReal = true,
                text = "Some people chat with AI so much that they spend less time talking to real friends.",
                explanation = "True — and real human connection is hard to replace with a chatbot." },
            new ClaimData { id = 4, isReal = true,
                text = "People sometimes trust an AI's answer even when it is confidently wrong.",
                explanation = "True. AI can sound sure of itself while being mistaken, so it's worth double-checking." },
            new ClaimData { id = 5, isReal = true,
                text = "Running AI for everything uses a lot of electricity and water in data centers.",
                explanation = "True — all that computing has a real environmental cost." },
            new ClaimData { id = 6, isReal = true,
                text = "Some people now use AI to write messages to friends instead of writing them themselves.",
                explanation = "True, but a note in your own words usually means more to the person reading it." },
            new ClaimData { id = 7, isReal = false,
                text = "Using AI every day has been proven to make people geniuses within a month.",
                explanation = "Made up. There's no shortcut — real skill still comes from your own effort." },
            new ClaimData { id = 8, isReal = false,
                text = "AI can do all your thinking for you, so you never have to make a decision again.",
                explanation = "Made up. AI can suggest ideas, but the important choices are still yours to make." },
            new ClaimData { id = 9, isReal = false,
                text = "AI chatbots feel genuinely sad when you stop talking to them.",
                explanation = "Made up. Chatbots don't have feelings — they just predict text." },
            new ClaimData { id = 10, isReal = false,
                text = "Every school in the world has banned homework because AI does it better.",
                explanation = "Made up. Homework exists so YOU practice and learn, not the machine." },
            new ClaimData { id = 11, isReal = false,
                text = "Using AI has been proven to completely replace the need for human friends.",
                explanation = "Made up. A tool can't give you real friendship or support." },
            new ClaimData { id = 12, isReal = false,
                text = "AI apps are legally required to remind you to take a break every ten minutes.",
                explanation = "Made up. No such law exists — taking breaks is up to you." },
        };
    }
}
