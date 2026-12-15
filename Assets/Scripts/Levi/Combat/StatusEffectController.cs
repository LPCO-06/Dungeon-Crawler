using System;
using System.Collections.Generic;
using PurrNet;
using UnityEngine;

public enum StatusEffectType
{
    Stun,
    RootPin,
    Slow,
    Bleed,
    DamageTakenAmp,
    DamageDealtWeaken,
    SpeedBoost,
    AttackSpeedBoost,
    Invisibility,
    ShieldBlock,
    UndyingRage,
    KnockbackImmune,
    ProjectileReflect
}

[Serializable]
public class ActiveStatusEffect
{
    public StatusEffectType type;
    public float remainingDuration;
    public float magnitude;
    public int stacks;
    public int maxStacks;
    public int hitCounter;
    public Health sourceHealth;
}

/// <summary>
/// Tracks active buffs, debuffs, DoTs, and combat modifiers on a player or enemy.
/// Server-authoritative with synced state flags for client movement/visuals.
/// </summary>
public class StatusEffectController : NetworkBehaviour
{
    private readonly List<ActiveStatusEffect> activeEffects = new List<ActiveStatusEffect>();

    private SyncVar<bool> syncedStunned = new SyncVar<bool>(false);
    private SyncVar<bool> syncedRooted = new SyncVar<bool>(false);
    private SyncVar<bool> syncedInvisible = new SyncVar<bool>(false);
    private SyncVar<float> syncedMoveSpeedMult = new SyncVar<float>(1f);
    private SyncVar<float> syncedAttackSpeedMult = new SyncVar<float>(1f);

    // Optional Rift Tether link (Chimera Skill 1b)
    private Health tetheredPartner;
    private float tetherEchoRatio;
    private float tetherTimer;

    private Health ownerHealth;
    private float bleedTickTimer;

    public bool IsStunned => syncedStunned.value;
    public bool IsRooted => syncedRooted.value;
    public bool IsInvisible => syncedInvisible.value;
    public float MoveSpeedMultiplier => syncedMoveSpeedMult.value;
    public float AttackSpeedMultiplier => syncedAttackSpeedMult.value;

    public bool IsKnockbackImmune => HasEffect(StatusEffectType.KnockbackImmune) || HasEffect(StatusEffectType.ShieldBlock);
    public bool ReflectsProjectiles => HasEffect(StatusEffectType.ProjectileReflect);
    public bool PreventsLethalDamage => HasEffect(StatusEffectType.UndyingRage);

    private void Awake()
    {
        ownerHealth = GetComponent<Health>();
    }

    public bool HasEffect(StatusEffectType type)
    {
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (activeEffects[i].type == type && activeEffects[i].remainingDuration > 0f)
                return true;
        }
        return false;
    }

    public void ApplyStatus(StatusEffectType type, float duration, float magnitude = 0f, int maxStacks = 1, Health source = null)
    {
        if (!isServer || duration <= 0f) return;

        ActiveStatusEffect existing = null;
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (activeEffects[i].type == type)
            {
                existing = activeEffects[i];
                break;
            }
        }

        if (existing != null)
        {
            existing.remainingDuration = Mathf.Max(existing.remainingDuration, duration);
            existing.magnitude = Mathf.Max(existing.magnitude, magnitude);
            existing.maxStacks = Mathf.Max(existing.maxStacks, maxStacks);
            existing.stacks = Mathf.Min(existing.maxStacks, existing.stacks + 1);
            if (source != null) existing.sourceHealth = source;
        }
        else
        {
            activeEffects.Add(new ActiveStatusEffect
            {
                type = type,
                remainingDuration = duration,
                magnitude = magnitude,
                stacks = 1,
                maxStacks = Mathf.Max(1, maxStacks),
                hitCounter = 0,
                sourceHealth = source
            });
        }

        RecalculateSyncedFlags();
    }

    public void ApplyTether(Health partner, float duration, float echoRatio)
    {
        if (!isServer || partner == null || partner == ownerHealth) return;
        tetheredPartner = partner;
        tetherTimer = duration;
        tetherEchoRatio = Mathf.Clamp01(echoRatio);
    }

    public void CleanseNegativeEffects()
    {
        if (!isServer) return;

        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (IsNegativeEffect(activeEffects[i].type))
            {
                activeEffects.RemoveAt(i);
            }
        }

        tetheredPartner = null;
        tetherTimer = 0f;
        RecalculateSyncedFlags();
    }

    public float ModifyIncomingDamage(float rawDamage)
    {
        if (!isServer) return rawDamage;

        float multiplier = 1f;
        for (int i = 0; i < activeEffects.Count; i++)
        {
            ActiveStatusEffect fx = activeEffects[i];
            if (fx.type == StatusEffectType.DamageTakenAmp)
            {
                multiplier += Mathf.Max(0f, fx.magnitude);
            }
            else if (fx.type == StatusEffectType.ShieldBlock)
            {
                // magnitude = damage reduction ratio (e.g. 0.75 = blocks 75%), maxStacks = max hits before guard break
                multiplier *= Mathf.Clamp01(1f - fx.magnitude);
                fx.hitCounter++;
                if (fx.maxStacks > 0 && fx.hitCounter >= fx.maxStacks)
                {
                    activeEffects.RemoveAt(i);
                    ApplyStatus(StatusEffectType.Stun, 1.25f);
                    break;
                }
            }
        }

        return Mathf.Max(0f, rawDamage * multiplier);
    }

    public float ModifyOutgoingDamage(float rawDamage)
    {
        if (!isServer) return rawDamage;

        float multiplier = 1f;
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (activeEffects[i].type == StatusEffectType.DamageDealtWeaken)
            {
                multiplier *= Mathf.Clamp01(1f - activeEffects[i].magnitude);
            }
        }

        return Mathf.Max(0f, rawDamage * multiplier);
    }

    public void NotifyDamageTaken(float finalDamage, bool allowTetherEcho = true)
    {
        if (!isServer || !allowTetherEcho || finalDamage <= 0f) return;

        if (tetheredPartner != null && tetherTimer > 0f && !tetheredPartner.IsDead)
        {
            float echoed = finalDamage * tetherEchoRatio;
            if (echoed > 0f)
            {
                tetheredPartner.TakeDamage(echoed, allowTetherEcho: false);
            }
        }
    }

    private void Update()
    {
        if (!isServer) return;

        bool changed = false;

        if (tetherTimer > 0f)
        {
            tetherTimer -= Time.deltaTime;
            if (tetherTimer <= 0f) tetheredPartner = null;
        }

        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            activeEffects[i].remainingDuration -= Time.deltaTime;
            if (activeEffects[i].remainingDuration <= 0f)
            {
                activeEffects.RemoveAt(i);
                changed = true;
            }
        }

        // Tick Bleed DoT once per 0.5s
        bleedTickTimer += Time.deltaTime;
        if (bleedTickTimer >= 0.5f)
        {
            bleedTickTimer -= 0.5f;
            TickBleed();
        }

        if (changed)
        {
            RecalculateSyncedFlags();
        }
    }

    private void TickBleed()
    {
        if (ownerHealth == null || ownerHealth.IsDead) return;

        for (int i = 0; i < activeEffects.Count; i++)
        {
            ActiveStatusEffect fx = activeEffects[i];
            if (fx.type == StatusEffectType.Bleed)
            {
                float dmg = fx.magnitude * fx.stacks * 0.5f;
                if (dmg > 0f)
                {
                    ownerHealth.TakeDamage(dmg);
                }
            }
        }
    }

    private void RecalculateSyncedFlags()
    {
        bool stunned = false;
        bool rooted = false;
        bool invisible = false;
        float speedMult = 1f;
        float atkSpeedMult = 1f;

        for (int i = 0; i < activeEffects.Count; i++)
        {
            ActiveStatusEffect fx = activeEffects[i];
            switch (fx.type)
            {
                case StatusEffectType.Stun:
                    stunned = true;
                    break;
                case StatusEffectType.RootPin:
                    rooted = true;
                    break;
                case StatusEffectType.Invisibility:
                    invisible = true;
                    break;
                case StatusEffectType.Slow:
                    speedMult *= Mathf.Clamp(1f - fx.magnitude, 0.1f, 1f);
                    break;
                case StatusEffectType.SpeedBoost:
                    speedMult *= (1f + Mathf.Max(0f, fx.magnitude));
                    break;
                case StatusEffectType.AttackSpeedBoost:
                    atkSpeedMult *= (1f + Mathf.Max(0f, fx.magnitude));
                    break;
            }
        }

        syncedStunned.value = stunned;
        syncedRooted.value = rooted;
        syncedInvisible.value = invisible;
        syncedMoveSpeedMult.value = speedMult;
        syncedAttackSpeedMult.value = atkSpeedMult;
    }

    private static bool IsNegativeEffect(StatusEffectType type)
    {
        return type == StatusEffectType.Stun
            || type == StatusEffectType.RootPin
            || type == StatusEffectType.Slow
            || type == StatusEffectType.Bleed
            || type == StatusEffectType.DamageTakenAmp
            || type == StatusEffectType.DamageDealtWeaken;
    }
}
