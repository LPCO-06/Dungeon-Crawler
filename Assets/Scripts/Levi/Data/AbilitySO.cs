using System.Collections.Generic;
using UnityEngine;

public enum AttackType
{
    MeleeArc,       // Hits enemies in front of the player within radius & angle
    AreaAroundSelf, // Hits all enemies in a 360-degree radius (e.g., Whirlwind/Nova)
    Projectile      // Spawns a projectile prefab moving forward
}

[CreateAssetMenu(fileName = "NewAbility", menuName = "DungeonCrawler/Ability")]
public class AbilitySO : ScriptableObject
{
    [Header("General Info")]
    public string abilityName = "Slash";
    [TextArea(2, 4)] public string description;
    public Sprite icon;

    [Header("Timing & Costs")]
    public float cooldown = 0.5f;
    [Tooltip("Optional HP cost when casting (e.g. Berserker Bloodlust Strike).")]
    public float healthCost = 0f;

    [Header("Modular Blueprint")]
    [SerializeReference] public List<AbilityDelivery> deliveries = new List<AbilityDelivery>();
    [SerializeReference] public List<AbilityEffect> onCastEffects = new List<AbilityEffect>();
    [SerializeReference] public List<AbilityEffect> onHitEffects = new List<AbilityEffect>();

    // Legacy fields preserved (hidden) so existing .asset files remain valid until migrated
    [HideInInspector] public AttackType attackType = AttackType.MeleeArc;
    [HideInInspector] public float damage = 20f;
    [HideInInspector] public float knockbackForce = 6f;
    [HideInInspector] public float range = 2.5f;
    [HideInInspector] public float hitAngle = 120f;
    [HideInInspector] public Vector3 originOffset = new Vector3(0f, 1f, 0.1f);
    [HideInInspector] public GameObject projectilePrefab;
    [HideInInspector] public float projectileSpeed = 14f;

    public bool IsModular => deliveries != null && deliveries.Count > 0;

    public void Activate(Transform caster, LayerMask enemyLayers)
    {
        if (caster == null) return;

        if (healthCost > 0f && caster.TryGetComponent<Health>(out Health casterHealth))
        {
            casterHealth.TakeDamage(healthCost, bypassModifiers: true);
        }

        if (!IsModular)
        {
            ActivateLegacy(caster, enemyLayers);
            return;
        }

        AbilityContext castCtx = new AbilityContext(caster, caster.position, caster.forward, enemyLayers);
        for (int i = 0; i < onCastEffects.Count; i++)
        {
            onCastEffects[i]?.ApplyToCaster(castCtx);
        }

        for (int i = 0; i < deliveries.Count; i++)
        {
            deliveries[i]?.Execute(caster, enemyLayers, onHitEffects);
        }
    }

    public void DrawGizmo(Transform caster, Color gizmoColor)
    {
        if (caster == null) return;

        if (!IsModular)
        {
            DrawLegacyGizmo(caster, gizmoColor);
            return;
        }

        for (int i = 0; i < deliveries.Count; i++)
        {
            deliveries[i]?.DrawGizmo(caster, gizmoColor);
        }
    }

    [ContextMenu("Migrate Legacy Fields to Modular")]
    public void MigrateLegacyToModular()
    {
        if (IsModular) return;

        deliveries = new List<AbilityDelivery>();
        onHitEffects = new List<AbilityEffect>();

        switch (attackType)
        {
            case AttackType.MeleeArc:
                deliveries.Add(new MeleeArcDelivery
                {
                    range = range,
                    hitAngle = hitAngle,
                    originOffset = originOffset
                });
                break;
            case AttackType.AreaAroundSelf:
                deliveries.Add(new AreaAoEDelivery
                {
                    radius = range,
                    originOffset = originOffset
                });
                break;
            case AttackType.Projectile:
                deliveries.Add(new ProjectileDelivery
                {
                    projectilePrefab = projectilePrefab,
                    speed = projectileSpeed,
                    originOffset = originOffset
                });
                break;
        }

        if (damage > 0f)
        {
            onHitEffects.Add(new DamageEffect { damage = damage });
        }

        if (knockbackForce > 0f)
        {
            onHitEffects.Add(new KnockbackEffect
            {
                force = knockbackForce,
                directionMode = attackType == AttackType.AreaAroundSelf
                    ? KnockbackDirectionMode.AwayFromOrigin
                    : KnockbackDirectionMode.AwayFromCaster
            });
        }
    }

    private void ActivateLegacy(Transform caster, LayerMask enemyLayers)
    {
        if (attackType == AttackType.Projectile)
        {
            if (projectilePrefab == null)
            {
                Debug.LogWarning($"Ability '{abilityName}' is set to Projectile, but no prefab is assigned!");
                return;
            }

            Vector3 spawnPos = caster.position + caster.TransformDirection(originOffset);
            GameObject projObj = Instantiate(projectilePrefab, spawnPos, caster.rotation);
            if (projObj.TryGetComponent<SimpleProjectile>(out SimpleProjectile proj))
            {
                proj.Initialize(damage, projectileSpeed, knockbackForce, enemyLayers);
            }
            return;
        }

        Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
        Collider[] hits = Physics.OverlapSphere(hitOrigin, range, enemyLayers);

        foreach (Collider hit in hits)
        {
            if (hit.transform == caster) continue;

            if (attackType == AttackType.MeleeArc)
            {
                Vector3 dirToTarget = (hit.transform.position - caster.position).normalized;
                dirToTarget.y = 0f;
                if (Vector3.Angle(caster.forward, dirToTarget) > hitAngle * 0.5f) continue;
            }

            if (hit.TryGetComponent<Health>(out Health targetHealth))
            {
                targetHealth.TakeDamage(damage);
            }

            if (knockbackForce > 0f && hit.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver receiver))
            {
                Vector3 pushOrigin = (attackType == AttackType.AreaAroundSelf) ? hitOrigin : caster.position;
                Vector3 pushDir = hit.transform.position - pushOrigin;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = caster.forward;
                receiver.ApplyKnockback(pushDir.normalized, knockbackForce);
            }
        }
    }

    private void DrawLegacyGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);

        if (attackType == AttackType.Projectile)
        {
            Gizmos.DrawWireSphere(hitOrigin, 0.25f);
            Gizmos.DrawRay(hitOrigin, caster.forward * 4f);
        }
        else if (attackType == AttackType.AreaAroundSelf)
        {
            Gizmos.DrawWireSphere(hitOrigin, range);
        }
        else if (attackType == AttackType.MeleeArc)
        {
            Gizmos.DrawWireSphere(hitOrigin, range);
            float halfAngle = hitAngle * 0.5f;
            Gizmos.DrawRay(hitOrigin, Quaternion.Euler(0f, -halfAngle, 0f) * caster.forward * range);
            Gizmos.DrawRay(hitOrigin, Quaternion.Euler(0f, halfAngle, 0f) * caster.forward * range);
        }
    }
}
