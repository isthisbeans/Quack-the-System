using UnityEngine;

/// <summary>
/// A simple projectile. Spawned by <see cref="GunShoot"/> with a velocity already applied,
/// it just cleans itself up after a lifetime (or on hitting something).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Bullet : MonoBehaviour
{
    [Tooltip("Seconds before the bullet despawns on its own.")]
    [SerializeField] private float lifetime = 3f;

    [Tooltip("Destroy the bullet when it collides with something.")]
    [SerializeField] private bool destroyOnHit = true;

    [Tooltip("Damage dealt to a Target when this bullet hits it.")]
    [SerializeField] private float damage = 1f;

    [Header("Glow")]
    [Tooltip("Whether the bullet casts light while it flies (see FogLight2DEffect).")]
    [SerializeField] private bool glow = true;

    [Tooltip("Reach of the bullet's light, in world units.")]
    [SerializeField] private float glowRadius = 2.5f;

    [Tooltip("Brightness of the bullet's light.")]
    [SerializeField] private float glowIntensity = 0.7f;

    [Tooltip("Color of the bullet's light.")]
    [SerializeField] private Color glowColor = new Color(1f, 0.9f, 0.6f);

    public float Damage => damage;

    private void Start()
    {
        if (glow && GetComponent<LightSource2D>() == null)
        {
            gameObject.AddComponent<LightSource2D>().Configure(glowRadius, glowIntensity, glowColor);
        }

        Destroy(gameObject, lifetime);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (destroyOnHit)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Triggers are mostly item pickup zones (like a dropped gun) that the
        // bullet should fly straight through; only shootable targets stop it.
        if (destroyOnHit && other.TryGetComponent<Target>(out _))
        {
            Destroy(gameObject);
        }
    }
}
