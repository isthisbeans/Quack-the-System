using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A point light for the <see cref="FogLight2DEffect"/>. Put this on anything that
/// should glow through the darkness/fog (player, lamps, projectiles...).
/// Only the first 16 active lights are rendered.
/// </summary>
[ExecuteAlways]
public class LightSource2D : MonoBehaviour
{
    /// <summary>All lights currently enabled in the scene.</summary>
    public static readonly List<LightSource2D> Active = new List<LightSource2D>();

    [Tooltip("How far the light reaches, in world units.")]
    [Min(0f)]
    [SerializeField] private float radius = 4f;

    [Tooltip("Brightness at the center. 1 restores full scene brightness.")]
    [Min(0f)]
    [SerializeField] private float intensity = 1f;

    [Tooltip("Color of the light.")]
    [SerializeField] private Color color = Color.white;

    public float Radius => radius;
    public float Intensity => intensity;
    public Color Color => color;

    /// <summary>Set all light parameters at once; used when adding lights from code.</summary>
    public void Configure(float radius, float intensity, Color color)
    {
        this.radius = radius;
        this.intensity = intensity;
        this.color = color;
    }

    private void OnEnable()
    {
        if (!Active.Contains(this))
        {
            Active.Add(this);
        }
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
