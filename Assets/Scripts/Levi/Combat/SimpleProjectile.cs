using System.Collections.Generic;
using PurrNet;
using UnityEngine;

public class SimpleProjectile : NetworkBehaviour
{
    [SerializeField] private float lifetime = 3f;

    private Transform caster;
    private float damage;
    private float speed;
    private float knockbackForce;
    private LayerMask targetLayers;
    private float lifeTimer;
    private bool initialized;

    // Modular fields
    private bool isModular;
    private int remainingPierce;
    private int piercedTargetsCount;
    private float homingStrength;
    private bool isGrapplingHook;
    private List<AbilityEffect> onHitEffects;
    private readonly HashSet<GameObject> hitObjects = new HashSet<GameObject>();

    public void Initialize(float dmg, float spd, float knockback, LayerMask layers)
    {
        isModular = false;
        damage = dmg;
        speed = spd;
        knockbackForce = knockback;
        targetLayers = layers;
        lifeTimer = lifetime;
        initialized = true;
    }

    public void InitializeModular(
        Transform casterTransform,
        float spd,
        float customLifetime,
        LayerMask layers,
        int pierceCount,
        float homing,
        bool grapplingHook,
        List<AbilityEffect> effects)
    {
        isModular = true;
        caster = casterTransform;
        speed = spd;
        targetLayers = layers;
        lifeTimer = customLifetime > 0f ? customLifetime : lifetime;
        remainingPierce = pierceCount;
        piercedTargetsCount = 0;
        homingStrength = homing;
        isGrapplingHook = grapplingHook;
        onHitEffects = effects;
        hitObjects.Clear();
        initialized = true;
    }

    private void Update()
    {
        if (!isServer || !initialized) return;

        if (isModular && homingStrength > 0f)
        {
            ApplyHoming();
        }

        transform.position += transform.forward * (speed * Time.deltaTime);

        lifeTimer -= Time.deltaTime;
        if (lifeTimer <= 0f)
        {
            Despawn();
        }
    }

    private void ApplyHoming()
    {
        Collider[] candidates = Physics.OverlapSphere(transform.position, 10f, targetLayers);
        Transform closest = null;
        float closestDistSqr = Mathf.Infinity;

        for (int i = 0; i < candidates.Length; i++)
        {
            if (candidates[i].transform == caster || hitObjects.Contains(candidates[i].gameObject)) continue;
            if (candidates[i].TryGetComponent<Health>(out Health h) && h.IsDead) continue;

            float d = (candidates[i].transform.position - transform.position).sqrMagnitude;
            if (d < closestDistSqr)
            {
                closestDistSqr = d;
                closest = candidates[i].transform;
            }
        }

        if (closest != null)
        {
            Vector3 toTarget = closest.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(toTarget.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, homingStrength * Time.deltaTime);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isServer || !initialized) return;
        if (caster != null && other.transform == caster) return;

        // Check if target reflects projectiles (e.g. Percussion Unstoppable Force)
        if (other.TryGetComponent<StatusEffectController>(out StatusEffectController status) && status.ReflectsProjectiles)
        {
            transform.forward = -transform.forward;
            caster = other.transform;
            hitObjects.Clear();
            return;
        }

        if (((1 << other.gameObject.layer) & targetLayers) != 0)
        {
            if (isModular)
            {
                HandleModularHit(other.gameObject);
            }
            else
            {
                HandleLegacyHit(other);
            }
        }
        else if (!other.isTrigger && !other.CompareTag("Player"))
        {
            if (isModular && isGrapplingHook && caster != null)
            {
                PullCasterToPoint(other.ClosestPoint(transform.position));
            }
            Despawn();
        }
    }

    private void HandleModularHit(GameObject target)
    {
        if (!hitObjects.Add(target)) return;

        if (isGrapplingHook && caster != null)
        {
            HandleGrappleHit(target);
        }

        if (onHitEffects != null)
        {
            AbilityContext ctx = new AbilityContext(caster, transform.position, transform.forward, targetLayers, piercedTargetsCount);
            for (int i = 0; i < onHitEffects.Count; i++)
            {
                onHitEffects[i]?.ApplyToTarget(ctx, target);
            }
        }

        if (remainingPierce == 0)
        {
            Despawn();
        }
        else
        {
            piercedTargetsCount++;
            if (remainingPierce > 0) remainingPierce--;
        }
    }

    private void HandleGrappleHit(GameObject target)
    {
        bool isHeavy = target.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver kb) && kb.IsKnockbackImmune;
        if (isHeavy)
        {
            PullCasterToPoint(target.transform.position);
        }
        else if (kb != null)
        {
            Vector3 pullDir = (caster.position - target.transform.position).normalized;
            kb.ApplyKnockback(pullDir, 12f);
        }
    }

    private void PullCasterToPoint(Vector3 point)
    {
        if (caster.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver casterKb))
        {
            Vector3 pullDir = (point - caster.position).normalized;
            casterKb.ApplyKnockback(pullDir, 14f);
        }
    }

    private void HandleLegacyHit(Collider other)
    {
        if (other.TryGetComponent<Health>(out Health health))
        {
            health.TakeDamage(damage);
        }

        if (knockbackForce > 0f && other.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver receiver))
        {
            receiver.ApplyKnockback(transform.forward, knockbackForce);
        }

        Despawn();
    }
}
