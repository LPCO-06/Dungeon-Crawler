using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime controller for persistent ground zones (Sanctuary, Caltrops),
/// delayed detonations (Powder Keg, Divine Judgment), and taunting decoys (Mirage Decoy).
/// Spawned on the server by GroundZoneDelivery / DelayedTargetAreaDelivery.
/// </summary>
public class GroundZone : MonoBehaviour
{
    private Transform caster;
    private LayerMask targetLayers;
    private List<AbilityEffect> tickEffects;
    private List<AbilityEffect> detonateEffects;
    private float radius;
    private float remainingDuration;
    private float tickInterval;
    private float tickTimer;
    private bool detonateOnEnd;
    private bool detonateOnHit;
    private bool initialized;

    public void Initialize(
        Transform casterTransform,
        LayerMask layers,
        float zoneRadius,
        float duration,
        float interval,
        List<AbilityEffect> onTickEffects,
        List<AbilityEffect> onDetonateEffects,
        bool explodeAtEnd,
        bool explodeWhenHit)
    {
        caster = casterTransform;
        targetLayers = layers;
        radius = zoneRadius;
        remainingDuration = duration;
        tickInterval = Mathf.Max(0.05f, interval);
        tickTimer = 0f;
        tickEffects = onTickEffects;
        detonateEffects = onDetonateEffects;
        detonateOnEnd = explodeAtEnd;
        detonateOnHit = explodeWhenHit;
        initialized = true;

        if (detonateOnHit)
        {
            SphereCollider trigger = gameObject.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = Mathf.Max(0.6f, radius * 0.35f);
        }
    }

    private void Update()
    {
        if (!initialized) return;

        if (tickEffects != null && tickEffects.Count > 0)
        {
            tickTimer -= Time.deltaTime;
            if (tickTimer <= 0f)
            {
                tickTimer = tickInterval;
                ApplyEffectsInRadius(tickEffects);
            }
        }

        remainingDuration -= Time.deltaTime;
        if (remainingDuration <= 0f)
        {
            if (detonateOnEnd && detonateEffects != null && detonateEffects.Count > 0)
            {
                ApplyEffectsInRadius(detonateEffects);
            }
            Destroy(gameObject);
        }
    }

    public void TriggerDetonation()
    {
        if (!initialized) return;
        if (detonateEffects != null && detonateEffects.Count > 0)
        {
            ApplyEffectsInRadius(detonateEffects);
        }
        Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!initialized || !detonateOnHit) return;

        if (other.TryGetComponent<SimpleProjectile>(out _))
        {
            TriggerDetonation();
        }
    }

    private void ApplyEffectsInRadius(List<AbilityEffect> effects)
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, radius, targetLayers);
        AbilityContext ctx = new AbilityContext(caster, transform.position, transform.forward, targetLayers);

        foreach (Collider hit in hits)
        {
            if (hit.transform == caster && effects.TrueForAll(e => !e.CanAffectCaster)) continue;

            for (int i = 0; i < effects.Count; i++)
            {
                effects[i]?.ApplyToTarget(ctx, hit.gameObject);
            }
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
