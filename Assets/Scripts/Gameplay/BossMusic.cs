using System.Collections;
using UnityEngine;

/// <summary>
/// Battle music for the Ironjaw fight. Plays <see cref="phase1Music"/> on loop from the
/// moment the scene starts. When the croc's first health bar is depleted and it enters
/// phase 2 (read from <see cref="IronjawAttack.InPhase2"/>), the track crossfades into
/// <see cref="phase2Music"/> — the old track fades out over <see cref="fadeDuration"/>
/// seconds, then the new one fades in, which lines up nicely with the mid-fight dialogue.
/// When the croc dies for real (the <see cref="Target.OnDied"/> event), the music fades
/// to silence.
///
/// The boss is found automatically via <see cref="IronjawAttack"/>, so nothing needs to
/// be wired up beyond the two clips. Attach to a GameObject with an AudioSource; the
/// source's clip, loop and volume are driven entirely by this script.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class BossMusic : MonoBehaviour
{
    [Tooltip("Looped from scene start until the boss enters phase 2.")]
    [SerializeField] private AudioClip phase1Music;

    [Tooltip("Looped from the moment the boss enters phase 2.")]
    [SerializeField] private AudioClip phase2Music;

    [Range(0f, 1f)]
    [Tooltip("Playback volume both tracks settle at.")]
    [SerializeField] private float volume = 0.5f;

    [Tooltip("Seconds each fade (out and in) of the phase crossfade takes.")]
    [SerializeField] private float fadeDuration = 1.2f;

    private AudioSource source;
    private IronjawAttack boss;
    private bool phase2MusicStarted;
    private Coroutine activeFade;

    private void Start()
    {
        source = GetComponent<AudioSource>();
        source.loop = true;
        source.spatialBlend = 0f; // BGM: same volume everywhere in the level.

        boss = FindAnyObjectByType<IronjawAttack>();
        if (boss == null)
        {
            Debug.LogWarning($"{name}: no IronjawAttack in the scene, the music can't " +
                             "react to phase 2 or the boss dying.");
        }
        else if (boss.TryGetComponent(out Target bossHealth))
        {
            bossHealth.OnDied += () =>
            {
                // Takes over from a phase crossfade mid-flight if the timing collides.
                if (activeFade != null)
                {
                    StopCoroutine(activeFade);
                }
                activeFade = StartCoroutine(FadeOutAndStop());
            };
        }

        if (phase1Music != null)
        {
            source.clip = phase1Music;
            source.volume = volume;
            source.Play();
        }
    }

    private void Update()
    {
        // The croc survived its first health bar: swap to the phase 2 track. Checked
        // before the boss can be destroyed, so the null-check is just editor safety.
        if (!phase2MusicStarted && boss != null && boss.InPhase2)
        {
            phase2MusicStarted = true;
            activeFade = StartCoroutine(CrossfadeTo(phase2Music));
        }
    }

    // Fade the current track out, then the new one in. Sequential (not overlapped)
    // because a single AudioSource can only play one clip — and the brief hush sits
    // well under the phase 2 dialogue anyway.
    private IEnumerator CrossfadeTo(AudioClip clip)
    {
        yield return Fade(source.volume, 0f);

        if (clip == null)
        {
            source.Stop();
            yield break;
        }

        source.clip = clip;
        source.Play();
        yield return Fade(0f, volume);
    }

    private IEnumerator FadeOutAndStop()
    {
        yield return Fade(source.volume, 0f);
        source.Stop();
    }

    private IEnumerator Fade(float from, float to)
    {
        float duration = Mathf.Max(0.01f, fadeDuration);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        source.volume = to;
    }
}
