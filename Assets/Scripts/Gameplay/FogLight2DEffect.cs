using UnityEngine;

/// <summary>
/// Full-screen fog + 2D lighting post effect for the built-in render pipeline.
/// Darkens the scene to an ambient level, lets <see cref="LightSource2D"/> components
/// punch light back in, and drifts procedural fog across the world.
/// Attach to the Main Camera.
/// </summary>
[ExecuteAlways]
[ImageEffectAllowedInSceneView]
[RequireComponent(typeof(Camera))]
public class FogLight2DEffect : MonoBehaviour
{
    private const int MaxLights = 16;

    [Tooltip("The Hidden/FogLight2D shader. Found automatically if left empty.")]
    [SerializeField] private Shader shader;

    [Header("Darkness")]
    [Tooltip("Scene brightness away from lights. 1 = no darkness at all.")]
    [Range(0f, 1f)]
    [SerializeField] private float ambientIntensity = 0.45f;

    [Tooltip("Tint of the unlit parts of the scene.")]
    [SerializeField] private Color ambientColor = new Color(0.55f, 0.62f, 0.8f);

    [Header("Fog")]
    [SerializeField] private Color fogColor = new Color(0.72f, 0.76f, 0.85f);

    [Tooltip("How thick the fog gets at its densest points. 0 disables fog.")]
    [Range(0f, 1f)]
    [SerializeField] private float fogOpacity = 0.4f;

    [Tooltip("Size of the fog patches. Smaller values = bigger clouds.")]
    [SerializeField] private float fogScale = 0.12f;

    [Tooltip("Direction and speed the fog drifts in.")]
    [SerializeField] private Vector2 fogWind = new Vector2(0.35f, 0.08f);

    [Tooltip("How strongly lights burn away the fog around them.")]
    [Range(0f, 4f)]
    [SerializeField] private float fogLightCut = 1.2f;

    private static readonly int CamWorldId = Shader.PropertyToID("_CamWorld");
    private static readonly int AmbientId = Shader.PropertyToID("_Ambient");
    private static readonly int FogId = Shader.PropertyToID("_Fog");
    private static readonly int FogScaleId = Shader.PropertyToID("_FogScale");
    private static readonly int FogWindId = Shader.PropertyToID("_FogWind");
    private static readonly int FogLightCutId = Shader.PropertyToID("_FogLightCut");
    private static readonly int LightCountId = Shader.PropertyToID("_LightCount");
    private static readonly int LightDataId = Shader.PropertyToID("_LightData");
    private static readonly int LightColorsId = Shader.PropertyToID("_LightColors");

    private Camera cam;
    private Material material;
    private readonly Vector4[] lightData = new Vector4[MaxLights];
    private readonly Vector4[] lightColors = new Vector4[MaxLights];

    private void OnEnable()
    {
        cam = GetComponent<Camera>();

        if (shader == null)
        {
            shader = Shader.Find("Hidden/FogLight2D");
        }
        if (shader != null && material == null)
        {
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
    }

    private void OnDisable()
    {
        if (material != null)
        {
            DestroyImmediate(material);
            material = null;
        }
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // Half extents of the view in world units, so the shader can map pixels to
        // world positions (fog stays anchored to the world, lights sit where their
        // objects are).
        float halfHeight = cam.orthographic
            ? cam.orthographicSize
            : Mathf.Abs(transform.position.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = halfHeight * cam.aspect;

        material.SetVector(CamWorldId, new Vector4(transform.position.x, transform.position.y, halfWidth, halfHeight));
        material.SetVector(AmbientId, new Vector4(ambientColor.r, ambientColor.g, ambientColor.b, ambientIntensity));
        material.SetVector(FogId, new Vector4(fogColor.r, fogColor.g, fogColor.b, fogOpacity));
        material.SetFloat(FogScaleId, fogScale);
        material.SetVector(FogWindId, fogWind);
        material.SetFloat(FogLightCutId, fogLightCut);

        var lights = LightSource2D.Active;
        int count = Mathf.Min(lights.Count, MaxLights);
        for (int i = 0; i < count; i++)
        {
            LightSource2D light = lights[i];
            Vector3 pos = light.transform.position;
            lightData[i] = new Vector4(pos.x, pos.y, light.Radius, light.Intensity);
            lightColors[i] = light.Color;
        }
        material.SetInt(LightCountId, count);
        material.SetVectorArray(LightDataId, lightData);
        material.SetVectorArray(LightColorsId, lightColors);

        Graphics.Blit(source, destination, material);
    }
}
