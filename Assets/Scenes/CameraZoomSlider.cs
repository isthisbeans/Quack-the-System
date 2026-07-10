using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lets a UI Slider control the camera zoom: slide right to zoom in, left to zoom out.
/// Zoom on an orthographic (2D) camera means changing its orthographic size — smaller
/// size = closer view.
///
/// The player camera is driven by Cinemachine, so the zoom is applied to the
/// <see cref="CinemachineCamera"/>'s lens (setting it on the Unity camera directly would
/// be overwritten by the CinemachineBrain every frame). If a scene has no Cinemachine
/// camera, it falls back to the main camera. The chosen zoom is saved in PlayerPrefs so
/// it survives scene changes and restarts. Attach to the Slider in the settings menu.
/// </summary>
[RequireComponent(typeof(Slider))]
public class CameraZoomSlider : MonoBehaviour
{
    [Tooltip("Slider to read. Defaults to the one on this GameObject.")]
    [SerializeField] private Slider slider;

    [Tooltip("Cinemachine camera to zoom. Found automatically if left empty.")]
    [SerializeField] private CinemachineCamera cinemachineCamera;

    [Tooltip("Fallback camera for scenes without Cinemachine. Defaults to the main camera.")]
    [SerializeField] private Camera fallbackCamera;

    [Tooltip("Orthographic size when the slider is all the way RIGHT (fully zoomed in). " +
             "Smaller = closer.")]
    [SerializeField] private float zoomedInSize = 2.5f;

    [Tooltip("Orthographic size when the slider is all the way LEFT (fully zoomed out).")]
    [SerializeField] private float zoomedOutSize = 8f;

    [Tooltip("PlayerPrefs key the zoom is saved under.")]
    [SerializeField] private string prefsKey = "CameraZoom";

    private void Start()
    {
        if (slider == null)
        {
            slider = GetComponent<Slider>();
        }

        if (cinemachineCamera == null)
        {
            cinemachineCamera = FindAnyObjectByType<CinemachineCamera>();
        }

        if (cinemachineCamera == null && fallbackCamera == null)
        {
            fallbackCamera = Camera.main;
        }

        if (cinemachineCamera == null && fallbackCamera == null)
        {
            Debug.LogWarning("CameraZoomSlider: no camera found, slider won't do anything.");
            return;
        }

        // Restore the saved zoom; the first time, read the camera's current zoom instead
        // so the slider starts where the game actually is.
        float currentSize = cinemachineCamera != null
            ? cinemachineCamera.Lens.OrthographicSize
            : fallbackCamera.orthographicSize;
        float value = PlayerPrefs.HasKey(prefsKey)
            ? PlayerPrefs.GetFloat(prefsKey)
            : Mathf.InverseLerp(zoomedOutSize, zoomedInSize, currentSize);

        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        Apply(value);

        slider.onValueChanged.AddListener(Apply);
    }

    private void Apply(float value)
    {
        // 0 = fully zoomed out, 1 = fully zoomed in.
        float size = Mathf.Lerp(zoomedOutSize, zoomedInSize, value);

        if (cinemachineCamera != null)
        {
            cinemachineCamera.Lens.OrthographicSize = size;
        }
        else if (fallbackCamera != null)
        {
            fallbackCamera.orthographicSize = size;
        }

        PlayerPrefs.SetFloat(prefsKey, value);
    }
}
