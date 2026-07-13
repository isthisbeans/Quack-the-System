using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// "Key Data Training" — a drag-and-drop mini-game about training an AI responsibly.
/// The player must teach the AI where the key is by dragging data chips from the DATA
/// POOL into the TRAINING ZONE and pressing TRAIN:
///
///   - Feed it ONLY the verified records (and all of them) → the AI finds the key. WIN.
///   - Feed it any junk (rumors, guesses, corrupted files) → the model is poisoned. LOSE.
///   - Only clean data but not all of it → "not enough data", try again (no loss).
///
/// The point, like <see cref="TwoButtonsOneTruthController"/>: an AI is only as good as
/// what you feed it — garbage in, garbage out.
///
/// The UI is dressed in the same neon "cyber" theme as TwoButtonsOneTruth (chamfered
/// glowing panels, grid backdrop, CRT scanlines), generated procedurally at runtime, so
/// no image assets are needed.
///
/// Wiring: drop this on an empty GameObject in a scene and press Play (it builds the
/// Canvas and an EventSystem if missing) — standalone, the result screen offers RETRY /
/// PLAY AGAIN. Or spawn it from a level with <see cref="Launch"/>, and the result screen
/// shows CONTINUE which reports win/lose to the callback and closes the overlay; a LEAVE
/// button in the corner lets the player back out early with no result.
/// </summary>
public class KeyDataTrainingController : MonoBehaviour
{
    /// <summary>
    /// True while the mini-game is on screen. Gameplay input (like <see cref="GunShoot"/>)
    /// checks this so dragging chips doesn't also fire the gun.
    /// </summary>
    public static bool IsSessionOpen { get; private set; }

    /// <summary>
    /// Spawns the mini-game as an overlay in the current scene (the UI is built at
    /// runtime). When the player presses CONTINUE on the result screen the overlay
    /// destroys itself and <paramref name="onCompleted"/> runs with true = won.
    /// Pass <paramref name="customChips"/> to play with your own data set (e.g. the one
    /// edited on a ZynKeyTrainingDirector); null/empty = the default set.
    /// Pass <paramref name="onLeft"/> to show a LEAVE button that closes the overlay
    /// without training — no win, no loss — and runs that callback instead.
    /// </summary>
    public static KeyDataTrainingController Launch(System.Action<bool> onCompleted,
        List<ChipData> customChips = null, System.Action onLeft = null)
    {
        var go = new GameObject("KeyDataTraining");
        go.SetActive(false); // hold Awake until the fields below are set
        var controller = go.AddComponent<KeyDataTrainingController>();
        controller.onCompleted = onCompleted;
        controller.onLeft = onLeft;
        if (customChips != null && customChips.Count > 0)
        {
            controller.chips = customChips;
        }
        go.SetActive(true);
        return controller;
    }

    [System.Serializable]
    public class ChipData
    {
        [TextArea] public string text;
        public bool isCorrect;
        [Tooltip("Shown on the result screen when this chip caused a failed training.")]
        [TextArea] public string why;
    }

    [Header("Rules")]
    [Tooltip("On: winning needs every verified chip in the zone (\"only correct\" means " +
             "exactly the correct set). Off: any junk-free, non-empty set wins.")]
    [SerializeField] private bool requireAllCorrectData = true;

    [Tooltip("How long the red \"not enough data\" flash lasts.")]
    [SerializeField] private float feedbackFlashTime = 0.35f;

    [Header("Theme")]
    [Tooltip("Pixel font for all text. Left empty = BoldPixels SDF from Resources, like " +
             "DialogueManager, or the TMP default.")]
    [SerializeField] private TMP_FontAsset cyberFont;

    [Header("Data pool")]
    [Tooltip("Left empty = the default \"find the key\" data set is loaded on Awake.")]
    [SerializeField] private List<ChipData> chips = new List<ChipData>();

    // --- Cyber palette (same values as TwoButtonsOneTruthController) ---
    private static readonly Color NeonCyan = new Color(0.05f, 0.92f, 1f);
    private static readonly Color NeonMagenta = new Color(1f, 0.18f, 0.62f);
    private static readonly Color NeonIndigo = new Color(0.55f, 0.62f, 1f);
    private static readonly Color BgBase = new Color(0.03f, 0.04f, 0.08f, 1f);
    private static readonly Color PanelFill = new Color(0.05f, 0.09f, 0.17f, 0.95f);
    private static readonly Color ButtonFill = new Color(0.04f, 0.07f, 0.13f, 1f);
    private static readonly Color ChipCorrectTint = new Color(0.35f, 1f, 0.55f, 1f);
    private static readonly Color ChipWrongTint = new Color(1f, 0.3f, 0.4f, 1f);

    // --- Animated glow (same trick as TwoButtonsOneTruthController) ---
    private class Glow
    {
        public Image img;
        public Color color;
        public float baseA, amp, speed, phase, flickerT;
    }
    private readonly List<Glow> glows = new List<Glow>();

    // --- Runtime UI ---
    private Canvas canvas;
    private RectTransform dragLayer;   // chips ride here while dragged, above everything
    private TMP_Text resultLabel;
    private Button trainButton;
    private Button continueButton;
    private Button leaveButton;
    private Transform poolContent;
    private Transform zoneContent;
    private Image zonePanel;
    private Sprite chipSprite;
    private readonly List<DataChip> chipViews = new List<DataChip>();

    private bool inputLocked;
    private bool finished;
    private bool won;

    // Set via Launch(): runs when the player presses CONTINUE on the result screen.
    private System.Action<bool> onCompleted;

    // Set via Launch(): runs when the player presses LEAVE instead of training.
    private System.Action onLeft;

    private void Awake()
    {
        IsSessionOpen = true;

        if (chips == null || chips.Count == 0)
        {
            chips = BuildDefaultChips();
        }

        if (cyberFont == null)
        {
            cyberFont = Resources.Load<TMP_FontAsset>("BoldPixels SDF");
        }

        BuildUI();

        trainButton.onClick.AddListener(OnTrainPressed);
        continueButton.onClick.AddListener(OnContinuePressed);
        leaveButton.onClick.AddListener(OnLeavePressed);
    }

    private void OnDestroy()
    {
        IsSessionOpen = false;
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
            if (g.flickerT > 0f) { g.flickerT -= Time.unscaledDeltaTime; flick = Random.Range(0.6f, 0.85f); }

            var c = g.color;
            c.a = Mathf.Clamp01(pulse * flick);
            g.img.color = c;
        }
    }

    // ----------------------------------------------------------------- game logic

    private void OnTrainPressed()
    {
        if (inputLocked || finished) return;

        int inZone = 0, wrongInZone = 0, correctInZone = 0, totalCorrect = 0;
        ChipData firstWrong = null;
        foreach (var chip in chipViews)
        {
            if (chip.Data.isCorrect) totalCorrect++;
            if (chip.CurrentContainer != zoneContent) continue;

            inZone++;
            if (chip.Data.isCorrect)
            {
                correctInZone++;
            }
            else
            {
                wrongInZone++;
                if (firstWrong == null) firstWrong = chip.Data;
            }
        }

        if (wrongInZone > 0)
        {
            Finish(false, firstWrong);
        }
        else if (inZone == 0 || (requireAllCorrectData && correctInZone < totalCorrect))
        {
            StartCoroutine(FlashNotEnough());
        }
        else
        {
            Finish(true, null);
        }
    }

    private IEnumerator FlashNotEnough()
    {
        inputLocked = true;
        zonePanel.color = ChipWrongTint;
        resultLabel.text = "<b>NOT ENOUGH DATA</b>  //  the AI needs every verified record to find the key.";
        resultLabel.color = ChipWrongTint;

        yield return new WaitForSecondsRealtime(feedbackFlashTime);

        zonePanel.color = Color.white;
        inputLocked = false;
    }

    private void Finish(bool playerWon, ChipData culprit)
    {
        finished = true;
        won = playerWon;
        inputLocked = true;

        // Reveal every chip's true nature: verified glows green, junk glows red.
        foreach (var chip in chipViews)
        {
            chip.Image.color = chip.Data.isCorrect ? ChipCorrectTint : ChipWrongTint;
        }

        zonePanel.color = playerWon ? ChipCorrectTint : ChipWrongTint;
        resultLabel.color = playerWon ? ChipCorrectTint : ChipWrongTint;
        if (playerWon)
        {
            resultLabel.text = "<b>TRAINING COMPLETE</b>  //  the AI cross-checked the records and located " +
                               "the key: server room, inside the rack.\nClean data in, clean answers out.";
        }
        else
        {
            string why = culprit != null && !string.IsNullOrEmpty(culprit.why)
                ? culprit.why
                : "We can work with this.";
            resultLabel.text = $"<b>TRAINING COMPLETE</b> //  {why}\n" +
                               "The AI now tries to find the it.";
        }

        trainButton.gameObject.SetActive(false);
        leaveButton.gameObject.SetActive(false);
        SetContinueLabel();
        continueButton.gameObject.SetActive(true);
    }

    private void OnLeavePressed()
    {
        if (finished) return;

        // No training happened: close the overlay and report neither a win nor a loss.
        var callback = onLeft;
        onLeft = null;
        onCompleted = null;
        Destroy(gameObject); // takes the runtime-built canvas (a child) with it
        callback?.Invoke();
    }

    private void OnContinuePressed()
    {
        // Spawned from a level: close the overlay and report the outcome.
        if (onCompleted != null)
        {
            var callback = onCompleted;
            onCompleted = null;
            Destroy(gameObject); // takes the runtime-built canvas (a child) with it
            callback(won);
            return;
        }

        // Standalone scene: reset the board and go again.
        ResetBoard();
    }

    private void SetContinueLabel()
    {
        var label = continueButton.GetComponentInChildren<TMP_Text>();
        if (label == null) return;
        if (onCompleted != null) label.text = "CONTINUE >";
        else label.text = won ? "PLAY AGAIN >" : "RETRY >";
    }

    private void ResetBoard()
    {
        finished = false;
        inputLocked = false;

        foreach (var chip in chipViews)
        {
            chip.Image.color = Color.white;
            chip.PlaceIn(poolContent);
        }

        zonePanel.color = Color.white;
        resultLabel.text = string.Empty;
        continueButton.gameObject.SetActive(false);
        trainButton.gameObject.SetActive(true);
        leaveButton.gameObject.SetActive(onLeft != null);
    }

    // ----------------------------------------------------------------- drag & drop

    /// <summary>
    /// One draggable data chip. Dragging lifts it onto the controller's drag layer;
    /// dropping it on the pool or the training zone (see <see cref="DropContainer"/>)
    /// re-slots it there, anywhere else returns it to where it came from.
    /// </summary>
    private class DataChip : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public ChipData Data { get; private set; }
        public Image Image { get; private set; }
        public Transform CurrentContainer { get; private set; }

        private KeyDataTrainingController controller;
        private CanvasGroup canvasGroup;
        private bool dragging;
        private bool dropAccepted;

        public void Init(KeyDataTrainingController owner, ChipData data, Transform container)
        {
            controller = owner;
            Data = data;
            Image = GetComponent<Image>();
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
            PlaceIn(container);
        }

        public void PlaceIn(Transform container)
        {
            CurrentContainer = container;
            transform.SetParent(container, false);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = !controller.inputLocked && !controller.finished;
            if (!dragging) return;

            dropAccepted = false;
            // Ride the drag layer so the chip draws above both panels while held, and
            // stop blocking raycasts so the drop target underneath can see the pointer.
            transform.SetParent(controller.dragLayer, true);
            canvasGroup.blocksRaycasts = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            // Screen-space-overlay canvas: pointer position IS the world position.
            transform.position = eventData.position;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging) return;
            dragging = false;
            canvasGroup.blocksRaycasts = true;

            // Dropped outside pool/zone: snap back to wherever it came from.
            if (!dropAccepted)
            {
                PlaceIn(CurrentContainer);
            }
        }

        /// <summary>Called by the drop container that caught this chip.</summary>
        public void AcceptDrop(Transform container)
        {
            dropAccepted = true;
            PlaceIn(container);
        }
    }

    /// <summary>
    /// A surface chips can be dropped on (the data pool and the training zone). Drop
    /// events bubble up from the chip's siblings, so this sits on the whole panel and
    /// re-slots the chip into its content container.
    /// </summary>
    private class DropContainer : MonoBehaviour, IDropHandler
    {
        private KeyDataTrainingController controller;
        private Transform content;

        public void Init(KeyDataTrainingController owner, Transform contentContainer)
        {
            controller = owner;
            content = contentContainer;
        }

        public void OnDrop(PointerEventData eventData)
        {
            if (controller.inputLocked || controller.finished) return;

            var chip = eventData.pointerDrag != null
                ? eventData.pointerDrag.GetComponent<DataChip>()
                : null;
            if (chip != null)
            {
                chip.AcceptDrop(content);
            }
        }
    }

    // ----------------------------------------------------------------- runtime UI

    private void BuildUI()
    {
        EnsureEventSystem();

        // Bake the neon sprite set once.
        Sprite panelSprite = MakeNeonPanelSprite(96, 22, 3, PanelFill, NeonCyan);
        Sprite zoneSprite = MakeNeonPanelSprite(96, 22, 3, PanelFill, NeonMagenta);
        Sprite gridSprite = MakeGridSprite(48, new Color(NeonCyan.r, NeonCyan.g, NeonCyan.b, 0.07f), BgBase);
        Sprite scanSprite = MakeScanlineSprite(6, new Color(0f, 0f, 0f, 0.16f));
        Sprite buttonSprite = MakeNeonPanelSprite(64, 12, 3, ButtonFill, NeonIndigo);
        chipSprite = MakeNeonPanelSprite(48, 8, 2, ButtonFill, NeonCyan);

        // Canvas
        var canvasGO = new GameObject("KeyDataTraining Canvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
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
        var panel = CreateImage("Panel", canvasGO.transform, Color.white);
        panel.sprite = panelSprite;
        panel.type = Image.Type.Sliced;
        var prt = panel.rectTransform;
        prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
        prt.pivot = new Vector2(0.5f, 0.5f);
        prt.sizeDelta = new Vector2(1700, 940);
        CreateGlow("PanelGlow", canvasGO.transform, panelSprite, NeonCyan, prt, 28f, 0.22f, 0.10f);

        // Title + instruction
        var title = CreateText("Title", panel.transform, "> TRAIN THE AI : FIND THE KEY", 44, FontStyles.Bold);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -56), new Vector2(1400, 66));
        title.color = NeonCyan;
        title.characterSpacing = 6f;

        var instruction = CreateText("Instruction", panel.transform,
            "Drag ONLY the verified records into the training zone, then press TRAIN.\n" +
            "Rumors, guesses and corrupted files poison the model.", 24, FontStyles.Normal);
        Anchor(instruction.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -134), new Vector2(1400, 84));
        instruction.color = new Color(0.75f, 0.85f, 0.95f);

        // Left: DATA POOL. Right: TRAINING ZONE. Both are drop targets.
        poolContent = BuildChipColumn(panel.transform, "DataPool", "DATA POOL", panelSprite,
            NeonCyan, new Vector2(-425, -55)).transform;
        var zone = BuildChipColumn(panel.transform, "TrainingZone", "TRAINING ZONE  //  DROP DATA HERE", zoneSprite,
            NeonMagenta, new Vector2(425, -55));
        zoneContent = zone.transform;
        zonePanel = zone.transform.parent.GetComponent<Image>();

        // Result line (win/lose/not-enough feedback)
        resultLabel = CreateText("Result", panel.transform, "", 24, FontStyles.Normal);
        Anchor(resultLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 118), new Vector2(1500, 96));
        resultLabel.color = new Color(0.75f, 0.85f, 0.95f);

        // TRAIN + CONTINUE buttons
        trainButton = CreateButton("TrainButton", panel.transform, buttonSprite, NeonIndigo, "TRAIN >");
        Anchor((RectTransform)trainButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(340, 72));
        CreateGlow("TrainGlow", panel.transform, buttonSprite, NeonIndigo, (RectTransform)trainButton.transform, 18f, 0.34f, 0.16f);

        continueButton = CreateButton("ContinueButton", panel.transform, buttonSprite, NeonIndigo, "CONTINUE >");
        Anchor((RectTransform)continueButton.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 46), new Vector2(340, 72));
        continueButton.gameObject.SetActive(false);

        // LEAVE (top-right corner): backs out of the training without a win or a loss.
        // Only offered when launched from a level — standalone has nowhere to go back to.
        Sprite leaveSprite = MakeNeonPanelSprite(64, 12, 3, ButtonFill, NeonMagenta);
        leaveButton = CreateButton("LeaveButton", panel.transform, leaveSprite, NeonMagenta, "< LEAVE");
        var leaveLabel = leaveButton.GetComponentInChildren<TMP_Text>();
        if (leaveLabel != null) leaveLabel.fontSize = 26;
        Anchor((RectTransform)leaveButton.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-138, -56), new Vector2(220, 58));
        leaveButton.gameObject.SetActive(onLeft != null);

        // The chips themselves, shuffled so correct/junk aren't grouped.
        var order = new List<ChipData>(chips);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        foreach (var data in order)
        {
            CreateChip(data);
        }

        // Chips being dragged render here, above both panels.
        var dragGO = new GameObject("DragLayer", typeof(RectTransform));
        dragGO.transform.SetParent(canvasGO.transform, false);
        dragLayer = (RectTransform)dragGO.transform;
        Stretch(dragLayer);

        // CRT scanline overlay on top (never blocks clicks).
        var scan = CreateImage("Scanlines", canvasGO.transform, Color.white);
        Stretch(scan.rectTransform);
        scan.sprite = scanSprite;
        scan.type = Image.Type.Tiled;
        scan.raycastTarget = false;
        scan.transform.SetAsLastSibling();
    }

    /// <summary>
    /// One side panel (pool or zone): a neon frame with a header, a chip container with
    /// an auto-layout, and a <see cref="DropContainer"/> so chips can be dropped on it.
    /// Returns the content container chips get parented to.
    /// </summary>
    private GameObject BuildChipColumn(Transform parent, string name, string header,
        Sprite sprite, Color accent, Vector2 position)
    {
        var frame = CreateImage(name, parent, Color.white);
        frame.sprite = sprite;
        frame.type = Image.Type.Sliced;
        Anchor(frame.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, new Vector2(790, 620));

        var label = CreateText("Header", frame.transform, header, 26, FontStyles.Bold);
        Anchor(label.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -36), new Vector2(740, 44));
        label.color = accent;
        label.characterSpacing = 4f;

        var content = new GameObject("Content", typeof(RectTransform));
        content.transform.SetParent(frame.transform, false);
        var crt = (RectTransform)content.transform;
        Anchor(crt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -320), new Vector2(740, 530));

        var grid = content.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(720, 58);
        grid.spacing = new Vector2(0, 8);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 1;
        grid.childAlignment = TextAnchor.UpperCenter;

        frame.gameObject.AddComponent<DropContainer>().Init(this, content.transform);
        return content;
    }

    private void CreateChip(ChipData data)
    {
        var img = CreateImage("Chip", poolContent, Color.white);
        img.sprite = chipSprite;
        img.type = Image.Type.Sliced;

        var label = CreateText("Label", img.transform, data.text, 19, FontStyles.Normal);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(16, 4);
        label.rectTransform.offsetMax = new Vector2(-16, -4);
        label.alignment = TextAlignmentOptions.Left;
        label.color = new Color(0.9f, 0.95f, 1f);

        var chip = img.gameObject.AddComponent<DataChip>();
        chip.Init(this, data, poolContent);
        chipViews.Add(chip);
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

    private Button CreateButton(string name, Transform parent, Sprite sprite, Color labelColor, string text)
    {
        var img = CreateImage(name, parent, Color.white);
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        var button = img.gameObject.AddComponent<Button>();
        button.targetGraphic = img;

        // Neon-friendly press/hover feedback.
        var colors = button.colors;
        colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
        button.colors = colors;

        var label = CreateText("Label", img.transform, text, 36, FontStyles.Bold);
        Stretch(label.rectTransform);
        label.color = labelColor;
        return button;
    }

    /// <summary>Creates a soft glow halo behind <paramref name="target"/> and registers it for animation.</summary>
    private void CreateGlow(string name, Transform parent, Sprite sprite, Color color,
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

        glows.Add(new Glow
        {
            img = img,
            color = color,
            baseA = baseA,
            amp = amp,
            speed = Random.Range(2.4f, 3.6f),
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
    // Same generators as TwoButtonsOneTruthController, so both mini-games share one look.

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
        float dEdge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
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

    /// <summary>The default "find the key" data set; public so scene scripts (e.g.
    /// ZynKeyTrainingDirector) can prefill an editable copy in their Inspector.</summary>
    public static List<ChipData> BuildDefaultChips()
    {
        return new List<ChipData>
        {
            new ChipData { isCorrect = true,
                text = "CAMERA LOG 04:12 // a guard carried the key into the server room.",
                why = "Timestamped footage is solid training data." },
            new ChipData { isCorrect = true,
                text = "DOOR RECORD // the server room lock last opened during the night shift.",
                why = "Access records are verified data." },
            new ChipData { isCorrect = true,
                text = "BLUEPRINT SCAN // a maintenance vent connects the workshop to the server room.",
                why = "Official blueprints are verified data." },
            new ChipData { isCorrect = true,
                text = "SENSOR PING // the key's tracker last replied from inside the server rack.",
                why = "Sensor telemetry is verified data." },
            new ChipData { isCorrect = false,
                text = "FORUM POST // \"my cousin swears the key is fake and never existed lol\"",
                why = "Unverified gossip poisons the model." },
            new ChipData { isCorrect = false,
                text = "CHATBOT GUESS // \"keys are usually in drawers, so... probably a drawer?\"",
                why = "A confident guess is still just a guess — not data." },
            new ChipData { isCorrect = false,
                text = "CORRUPTED FILE // \"k3y ▓▓ under ▓▓ every rug ▓▓ trust me\"",
                why = "Corrupted records teach the AI nonsense." },
            new ChipData { isCorrect = false,
                text = "OLD RUMOR // \"they melted the key down years ago, stop looking.\"",
                why = "Rumors contradict the verified records." },
        };
    }
}
