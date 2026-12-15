using System;
using UnityEngine;

public enum TargetFilter
{
    EnemiesOnly,
    AlliesOnly,
    Both
}

public enum KnockbackDirectionMode
{
    AwayFromCaster,
    AwayFromOrigin,
    AlongAttackDirection,
    PullTowardCaster
}

/// <summary>
/// Base class for modular ability effects (damage, knockback, status, heal, etc.).
/// Add any combination of effects to an AbilitySO in the Inspector.
/// </summary>
[Serializable]
public abstract class AbilityEffect
{
    public virtual bool CanAffectCaster => false;

    public abstract void ApplyToTarget(AbilityContext ctx, GameObject target);

    public virtual void ApplyToCaster(AbilityContext ctx)
    {
        if (ctx.Caster != null)
        {
            ApplyToTarget(ctx, ctx.Caster.gameObject);
        }
    }
}

[Serializable]
public class DamageEffect : AbilityEffect
{
    public float damage = 20f;

    [Header("Conditional Scaling (Optional)")]
    [Tooltip("Extra damage multiplier at 0% caster HP (e.g. 1.0 = up to +100% damage).")]
    public float missingHealthBonusMultiplier = 0f;

    [Tooltip("Extra damage multiplier per target already pierced by a projectile.")]
    public float bonusPerPierce = 0f;

    [Tooltip("Multiplier when target has no nearby allies (e.g. 1.5 = +50% to isolated targets).")]
    public float isolatedBonusMultiplier = 0f;
    public float isolatedCheckRadius = 3.5f;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (target == null || !target.TryGetComponent<Health>(out Health targetHealth)) return;

        float finalDamage = damage;

        if (missingHealthBonusMultiplier > 0f && ctx.CasterHealth != null && ctx.CasterHealth.MaxHealth > 0f)
        {
            float missingRatio = 1f - (ctx.CasterHealth.CurrentHealth / ctx.CasterHealth.MaxHealth);
            finalDamage *= 1f + (missingRatio * missingHealthBonusMultiplier);
        }

        if (bonusPerPierce > 0f && ctx.PierceCount > 0)
        {
            finalDamage *= 1f + (ctx.PierceCount * bonusPerPierce);
        }

        if (isolatedBonusMultiplier > 0f && IsTargetIsolated(target, ctx.TargetLayers))
        {
            finalDamage *= 1f + isolatedBonusMultiplier;
        }

        if (ctx.CasterStatus != null)
        {
            finalDamage = ctx.CasterStatus.ModifyOutgoingDamage(finalDamage);
        }

        targetHealth.TakeDamage(finalDamage);
    }

    private bool IsTargetIsolated(GameObject target, LayerMask layers)
    {
        Collider[] nearby = Physics.OverlapSphere(target.transform.position, isolatedCheckRadius, layers);
        for (int i = 0; i < nearby.Length; i++)
        {
            if (nearby[i].gameObject != target) return false;
        }
        return true;
    }
}

[Serializable]
public class KnockbackEffect : AbilityEffect
{
    public float force = 6f;
    public KnockbackDirectionMode directionMode = KnockbackDirectionMode.AwayFromCaster;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (target == null || force <= 0f) return;
        if (!target.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver receiver)) return;

        Vector3 pushDir;
        switch (directionMode)
        {
            case KnockbackDirectionMode.AwayFromOrigin:
                pushDir = target.transform.position - ctx.Origin;
                break;
            case KnockbackDirectionMode.AlongAttackDirection:
                pushDir = ctx.Direction;
                break;
            case KnockbackDirectionMode.PullTowardCaster:
                pushDir = ctx.Caster != null ? (ctx.Caster.position - target.transform.position) : -ctx.Direction;
                break;
            default:
                pushDir = ctx.Caster != null ? (target.transform.position - ctx.Caster.position) : ctx.Direction;
                break;
        }

        pushDir.y = 0f;
        if (pushDir.sqrMagnitude < 0.001f) pushDir = ctx.Direction;

        receiver.ApplyKnockback(pushDir.normalized, force);
    }
}

[Serializable]
public class SelfKnockbackEffect : AbilityEffect
{
    public float force = 8f;
    [Tooltip("Local direction relative to caster (e.g. (0, 0, -1) pushes backwards).")]
    public Vector3 localDirection = new Vector3(0f, 0f, -1f);

    public override bool CanAffectCaster => true;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (ctx.Caster == null || force <= 0f) return;
        if (!ctx.Caster.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver receiver)) return;

        Vector3 worldDir = ctx.Caster.TransformDirection(localDirection);
        worldDir.y = 0f;
        if (worldDir.sqrMagnitude < 0.001f) worldDir = -ctx.Caster.forward;

        receiver.ApplyKnockback(worldDir.normalized, force);
    }
}

[Serializable]
public class HealEffect : AbilityEffect
{
    public float amount = 10f;
    [Tooltip("If true, heals the caster (e.g. lifesteal on hit) instead of the hit target.")]
    public bool healCasterInstead = false;

    public override bool CanAffectCaster => true;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (amount <= 0f) return;

        Health receiver = healCasterInstead
            ? ctx.CasterHealth
            : (target != null ? target.GetComponent<Health>() : null);

        if (receiver != null)
        {
            receiver.Heal(amount);
        }
    }
}

[Serializable]
public class StatusEffectApplication : AbilityEffect
{
    public StatusEffectType statusType = StatusEffectType.Slow;
    public float duration = 2f;
    [Tooltip("Strength/ratio depending on status (e.g. 0.4 = 40% slow, 0.25 = +25% damage taken, 10 = bleed DPS).")]
    public float magnitude = 0.35f;
    public int maxStacks = 1;

    public override bool CanAffectCaster => true;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (target == null) return;
        if (!target.TryGetComponent<StatusEffectController>(out StatusEffectController status))
        {
            status = target.AddComponent<StatusEffectController>();
        }

        status.ApplyStatus(statusType, duration, magnitude, maxStacks, ctx.CasterHealth);
    }
}

[Serializable]
public class CleanseEffect : AbilityEffect
{
    public override bool CanAffectCaster => true;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (target != null && target.TryGetComponent<StatusEffectController>(out StatusEffectController status))
        {
            status.CleanseNegativeEffects();
        }
    }
}

[Serializable]
public class RiftTetherEffect : AbilityEffect
{
    public float duration = 5f;
    [Range(0f, 1f)] public float echoRatio = 0.5f;
    public float linkSearchRadius = 8f;

    public override void ApplyToTarget(AbilityContext ctx, GameObject target)
    {
        if (target == null || !target.TryGetComponent<Health>(out Health primaryHealth)) return;

        Collider[] nearby = Physics.OverlapSphere(target.transform.position, linkSearchRadius, ctx.TargetLayers);
        Health partnerHealth = null;
        float closestDistSqr = Mathf.Infinity;

        for (int i = 0; i < nearby.Length; i++)
        {
            if (nearby[i].gameObject == target) continue;
            if (!nearby[i].TryGetComponent<Health>(out Health candidate) || candidate.IsDead) continue;

            float d = (nearby[i].transform.position - target.transform.position).sqrMagnitude;
            if (d < closestDistSqr)
            {
                closestDistSqr = d;
                partnerHealth = candidate;
            }
        }

        if (partnerHealth == null) return;

        if (!target.TryGetComponent<StatusEffectController>(out StatusEffectController s1))
            s1 = target.AddComponent<StatusEffectController>();
        if (!partnerHealth.TryGetComponent<StatusEffectController>(out StatusEffectController s2))
            s2 = partnerHealth.gameObject.AddComponent<StatusEffectController>();

        s1.ApplyTether(partnerHealth, duration, echoRatio);
        s2.ApplyTether(primaryHealth, duration, echoRatio);
    }
}
