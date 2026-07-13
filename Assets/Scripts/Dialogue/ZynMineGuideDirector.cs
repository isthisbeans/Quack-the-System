using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Level 2's minefield "guide". Waits for a <see cref="ZynIntroTrigger"/> (the
/// ZynTriggerMineField) to finish its walk-in and conversation, then keeps Zyn in the
/// scene: talking to him again (F, with the usual outline + question mark) makes him
/// confidently mark where the mines are... by picking COMPLETELY RANDOM objects under
/// the Mine Field parent. He genuinely can't tell a Mine from a DirtPile — Glow Count
/// objects get a coloured outline glow, which stays for the rest of the level. He only
/// guides once: after that conversation all of his dialogue is done, so the question
/// mark and outline are removed for good.
///
/// The glow is the same trick as <see cref="InteractableHighlight"/>: four solid-colour
/// copies of the sprite offset up/down/left/right, drawn just behind it so only their
/// edges peek out as a clear outline.
///
/// Wiring: put this on the same GameObject as the ZynIntroTrigger (it finds it by
/// itself) and drag the Mine Field parent (the object holding all the Mine and DirtPile
/// children) into the Mine Field slot.
///
/// Detection is position-based (the player has no Collider2D), matching
/// <see cref="ZynIntroTrigger"/> and <see cref="ZynKeyTrainingDirector"/>.
/// </summary>
public class ZynMineGuideDirector : MonoBehaviour
{
    [Header("Scene objects")]
    [Tooltip("The ZynIntroTrigger whose conversation unlocks guiding (ZynTriggerMineField). " +
             "Found on this GameObject if left empty. Its Stay After Dialogue is forced on " +
             "so Zyn remains after talking.")]
    [SerializeField] private ZynIntroTrigger trigger;

    [Tooltip("The parent object holding all the Mine and DirtPile children. Zyn picks his " +
             "random 'guidance' from these.")]
    [SerializeField] private Transform mineField;

    [Header("Zyn")]
    [Tooltip("How close the player must be to Zyn to talk (world units, centre to centre).")]
    [SerializeField] private float interactRange = 1.5f;

    [Tooltip("Name shown in the dialogue box.")]
    [SerializeField] private string speakerName = "Zyn";

    [Tooltip("Said when Zyn is asked for guidance, right before he marks his " +
             "random picks.")]
    [TextArea(2, 4)]
    [SerializeField] private string[] guideLines =
    {
        "Beep! Mine-detection subroutine online. Scanning...",
        "THOSE ones! My sensors are 51% sure. Follow the glow!",
    };

    [Header("Glow")]
    [Tooltip("How many Mine Field objects glow when Zyn guides.")]
    [SerializeField] private int glowCount = 3;

    [Tooltip("Colour of the outline glow.")]
    [SerializeField] private Color outlineColor = new Color(1f, 0.85f, 0.2f);

    [Tooltip("Outline thickness in world units.")]
    [SerializeField] private float outlineThickness = 0.06f;

    // One glowing object: the sprite being outlined, its pre-glow sorting order (it gets
    // lifted so the outline can slot in behind it), and the four outline copies.
    private struct Mark
    {
        public SpriteRenderer target;
        public int baseSortingOrder;
        public SpriteRenderer[] outlines;
    }

    private PlayerMovement player;
    private Transform zyn;
    private InteractableHighlight zynHighlight;

    private readonly List<Mark> marks = new List<Mark>();
    private Material outlineMaterial;

    private void Start()
    {
        player = FindAnyObjectByType<PlayerMovement>();
        if (player == null)
        {
            Debug.LogWarning("ZynMineGuideDirector: no PlayerMovement found, disabled.");
            return;
        }

        if (trigger == null)
        {
            trigger = GetComponent<ZynIntroTrigger>();
        }
        if (trigger == null)
        {
            Debug.LogWarning("ZynMineGuideDirector: no ZynIntroTrigger found, disabled.");
            return;
        }

        if (mineField == null)
        {
            Debug.LogWarning("ZynMineGuideDirector: no Mine Field parent assigned, disabled.");
            return;
        }

        // Zyn must survive his conversation for the guiding phase to happen.
        trigger.StayAfterDialogue = true;
        trigger.OnConversationFinished += BeginGuidePhase;
    }

    private void OnDestroy()
    {
        if (trigger != null)
        {
            trigger.OnConversationFinished -= BeginGuidePhase;
        }
    }

    private void BeginGuidePhase()
    {
        trigger.OnConversationFinished -= BeginGuidePhase;

        zyn = trigger.ZynTransform;
        if (zyn == null)
        {
            Debug.LogWarning("ZynMineGuideDirector: the trigger has no Zyn, disabled.");
            return;
        }
        zynHighlight = zyn.GetComponentInChildren<InteractableHighlight>();

        StartCoroutine(GuideLoop());
    }

    // Wait near Zyn → he talks big → Glow Count random Mine Field objects light up.
    // One guidance only: that conversation is the last of Zyn's dialogue, so once it has
    // played the question mark and outline are removed for good.
    private IEnumerator GuideLoop()
    {
        // The F press that closed the intro's last dialogue box must not count as the
        // first "guide me" press, so skip the frame it happened on.
        yield return null;

        // --- wait for the player to come talk to Zyn ---
        bool guideRequested = false;
        while (!guideRequested)
        {
            bool dialogueActive = DialogueManager.Instance.IsDialogueActive;
            bool inRange = Vector2.Distance(player.transform.position, zyn.position) <= interactRange;
            bool canInteract = inRange && !dialogueActive && zyn.gameObject.activeInHierarchy;

            if (zynHighlight != null)
            {
                zynHighlight.SetShown(canInteract, !dialogueActive);
            }

            if (canInteract && InteractPressed())
            {
                guideRequested = true;
            }

            yield return null;
        }

        // All dialogue is completed after this conversation: hide the question mark and
        // outline permanently.
        if (zynHighlight != null)
        {
            zynHighlight.SetShown(false, false);
        }

        // --- Zyn "guides": big talk, then completely random picks ---
        yield return Say(guideLines);
        MarkRandomObjects();
    }

    // Picks Glow Count random visible children of the Mine Field parent — Mines or
    // DirtPiles, no idea which — and outlines them.
    private void MarkRandomObjects()
    {
        ClearMarks();

        List<SpriteRenderer> candidates = new List<SpriteRenderer>();
        foreach (Transform child in mineField)
        {
            // Skip blown-up mines / disabled objects.
            if (!child.gameObject.activeInHierarchy)
            {
                continue;
            }
            SpriteRenderer sprite = child.GetComponentInChildren<SpriteRenderer>();
            if (sprite != null)
            {
                candidates.Add(sprite);
            }
        }

        int picks = Mathf.Min(glowCount, candidates.Count);
        for (int i = 0; i < picks; i++)
        {
            int index = Random.Range(0, candidates.Count);
            AddGlow(candidates[index]);
            candidates.RemoveAt(index);
        }
    }

    // Same trick as InteractableHighlight: lift the target two sorting steps up and slot
    // four solid-colour copies just under it, offset outward, so only a clean outline
    // peeks out around the sprite.
    private void AddGlow(SpriteRenderer target)
    {
        if (outlineMaterial == null)
        {
            Shader solidColor = Shader.Find("Sprites/SolidColor");
            if (solidColor != null)
            {
                outlineMaterial = new Material(solidColor);
            }
            else
            {
                Debug.LogWarning("ZynMineGuideDirector: 'Sprites/SolidColor' shader not " +
                                 "found; the glow will show the sprite's own colours " +
                                 "instead of a solid outline.");
            }
        }

        Vector2[] directions =
        {
            Vector2.up, Vector2.down, Vector2.left, Vector2.right,
        };

        Mark mark = new Mark
        {
            target = target,
            baseSortingOrder = target.sortingOrder,
            outlines = new SpriteRenderer[directions.Length],
        };
        int outlineOrder = mark.baseSortingOrder + 1;
        target.sortingOrder = mark.baseSortingOrder + 2;

        for (int i = 0; i < directions.Length; i++)
        {
            var outlineObject = new GameObject("ZynGuideGlow");
            outlineObject.transform.SetParent(target.transform, false);
            outlineObject.transform.localPosition = directions[i] * outlineThickness;

            var outline = outlineObject.AddComponent<SpriteRenderer>();
            if (outlineMaterial != null)
            {
                outline.sharedMaterial = outlineMaterial;
            }
            outline.sprite = target.sprite;
            outline.flipX = target.flipX;
            outline.color = outlineColor;
            outline.sortingLayerID = target.sortingLayerID;
            outline.sortingOrder = outlineOrder;

            mark.outlines[i] = outline;
        }

        marks.Add(mark);
    }

    // Keep each outline copy matched to its target's current sprite, so a glowing mine
    // that explodes shows the explosion frames in its outline instead of a stale mine
    // sprite (same as InteractableHighlight does for animated NPCs).
    private void LateUpdate()
    {
        foreach (Mark mark in marks)
        {
            if (mark.target == null)
            {
                continue;
            }

            foreach (SpriteRenderer outline in mark.outlines)
            {
                if (outline != null)
                {
                    outline.sprite = mark.target.sprite;
                    outline.flipX = mark.target.flipX;
                }
            }
        }
    }

    private void ClearMarks()
    {
        foreach (Mark mark in marks)
        {
            // A glowing mine may have exploded since; its outline children died with it.
            if (mark.target == null)
            {
                continue;
            }

            mark.target.sortingOrder = mark.baseSortingOrder;
            foreach (SpriteRenderer outline in mark.outlines)
            {
                if (outline != null)
                {
                    Destroy(outline.gameObject);
                }
            }
        }
        marks.Clear();
    }

    /// <summary>One dialogue box sequence; the player is frozen by DialogueManager itself.</summary>
    private IEnumerator Say(string[] lines)
    {
        if (lines == null || lines.Length == 0)
        {
            yield break;
        }

        bool done = false;
        DialogueManager.Instance.StartDialogue(speakerName, lines, () => done = true);
        while (!done)
        {
            yield return null;
        }
    }

    // Same key the dialogue box itself uses to advance (F by default).
    private static bool InteractPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return keyboard != null &&
               keyboard[DialogueManager.Instance.AdvanceKey].wasPressedThisFrame;
    }
}
