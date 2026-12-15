using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base class for modular ability deliveries (Melee Arc, AoE, Projectile, Line, Dash, Ground Zone, etc.).
/// </summary>
[Serializable]
public abstract class AbilityDelivery
{
    public TargetFilter targetFilter = TargetFilter.EnemiesOnly;

    public abstract void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects);

    public virtual void DrawGizmo(Transform caster, Color gizmoColor) { }

    protected static LayerMask ResolveTargetMask(Transform caster, LayerMask enemyLayers, TargetFilter filter)
    {
        if (filter == TargetFilter.EnemiesOnly) return enemyLayers;

        int playerLayer = caster != null ? (1 << caster.gameObject.layer) : 0;
        if (filter == TargetFilter.AlliesOnly) return playerLayer;

        return enemyLayers | playerLayer;
    }

    protected static void ApplyEffects(AbilityContext ctx, GameObject target, List<AbilityEffect> effects)
    {
        if (target == null || effects == null) return;
        for (int i = 0; i < effects.Count; i++)
        {
            effects[i]?.ApplyToTarget(ctx, target);
        }
    }

    protected static void OverlapAndApply(
        Transform caster,
        Vector3 origin,
        Vector3 forward,
        float radius,
        float maxAngle,
        LayerMask enemyLayers,
        TargetFilter filter,
        List<AbilityEffect> effects)
    {
        LayerMask mask = ResolveTargetMask(caster, enemyLayers, filter);
        Collider[] hits = Physics.OverlapSphere(origin, radius, mask);
        AbilityContext ctx = new AbilityContext(caster, origin, forward, enemyLayers);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit.transform == caster && filter == TargetFilter.EnemiesOnly) continue;

            if (maxAngle < 360f)
            {
                Vector3 dirToTarget = hit.transform.position - caster.position;
                dirToTarget.y = 0f;
                if (dirToTarget.sqrMagnitude > 0.0001f)
                {
                    float angle = Vector3.Angle(forward, dirToTarget.normalized);
                    if (angle > maxAngle * 0.5f) continue;
                }
            }

            ApplyEffects(ctx, hit.gameObject, effects);
        }
    }
}

[Serializable]
public class MeleeArcDelivery : AbilityDelivery
{
    public float range = 2.5f;
    [Range(0f, 360f)] public float hitAngle = 120f;
    public Vector3 originOffset = new Vector3(0f, 1f, 0.1f);

    [Header("Combo / Multi-Hit")]
    [Min(1)] public int repeatCount = 1;
    public float repeatInterval = 0.15f;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        if (repeatCount <= 1)
        {
            Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
            OverlapAndApply(caster, hitOrigin, caster.forward, range, hitAngle, enemyLayers, targetFilter, onHitEffects);
            return;
        }

        AbilityRunner.GetOrAdd(caster)?.RunRoutine(RepeatRoutine(caster, enemyLayers, onHitEffects));
    }

    private IEnumerator RepeatRoutine(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        for (int i = 0; i < repeatCount; i++)
        {
            if (caster == null) yield break;
            Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
            OverlapAndApply(caster, hitOrigin, caster.forward, range, hitAngle, enemyLayers, targetFilter, onHitEffects);

            if (i < repeatCount - 1)
            {
                yield return new WaitForSeconds(repeatInterval);
            }
        }
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
        Gizmos.DrawWireSphere(hitOrigin, range);

        float halfAngle = hitAngle * 0.5f;
        Vector3 leftRay = Quaternion.Euler(0f, -halfAngle, 0f) * caster.forward;
        Vector3 rightRay = Quaternion.Euler(0f, halfAngle, 0f) * caster.forward;

        Gizmos.DrawRay(hitOrigin, leftRay * range);
        Gizmos.DrawRay(hitOrigin, rightRay * range);
    }
}

[Serializable]
public class AreaAoEDelivery : AbilityDelivery
{
    public float radius = 3.5f;
    public Vector3 originOffset = Vector3.zero;

    [Header("Timing / Multi-Tick")]
    public float delay = 0f;
    [Min(1)] public int repeatCount = 1;
    public float repeatInterval = 0.25f;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        if (delay <= 0f && repeatCount <= 1)
        {
            Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
            OverlapAndApply(caster, hitOrigin, caster.forward, radius, 360f, enemyLayers, targetFilter, onHitEffects);
            return;
        }

        AbilityRunner.GetOrAdd(caster)?.RunRoutine(AoERoutine(caster, enemyLayers, onHitEffects));
    }

    private IEnumerator AoERoutine(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        for (int i = 0; i < repeatCount; i++)
        {
            if (caster == null) yield break;
            Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
            OverlapAndApply(caster, hitOrigin, caster.forward, radius, 360f, enemyLayers, targetFilter, onHitEffects);

            if (i < repeatCount - 1)
            {
                yield return new WaitForSeconds(repeatInterval);
            }
        }
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 hitOrigin = caster.position + caster.TransformDirection(originOffset);
        Gizmos.DrawWireSphere(hitOrigin, radius);
    }
}

[Serializable]
public class DelayedTargetAreaDelivery : AbilityDelivery
{
    public float forwardDistance = 4f;
    public float radius = 2.5f;
    public float delay = 0.75f;
    public GameObject telegraphPrefab;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        Vector3 targetPos = caster.position + caster.forward * forwardDistance;
        AbilityRunner.GetOrAdd(caster)?.RunRoutine(DelayedRoutine(caster, targetPos, caster.forward, enemyLayers, onHitEffects));
    }

    private IEnumerator DelayedRoutine(Transform caster, Vector3 targetPos, Vector3 dir, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        GameObject telegraph = null;
        if (telegraphPrefab != null)
        {
            telegraph = UnityEngine.Object.Instantiate(telegraphPrefab, targetPos, Quaternion.identity);
        }

        yield return new WaitForSeconds(delay);

        if (telegraph != null) UnityEngine.Object.Destroy(telegraph);
        if (caster == null) yield break;

        OverlapAndApply(caster, targetPos, dir, radius, 360f, enemyLayers, targetFilter, onHitEffects);
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 targetPos = caster.position + caster.forward * forwardDistance;
        Gizmos.DrawLine(caster.position, targetPos);
        Gizmos.DrawWireSphere(targetPos, radius);
    }
}

[Serializable]
public class LineDelivery : AbilityDelivery
{
    public float length = 7f;
    public float width = 1.2f;
    public Vector3 originOffset = new Vector3(0f, 1f, 0.2f);

    [Header("Multi-Line / Cone Fissures")]
    [Min(1)] public int lineCount = 1;
    public float spreadAngle = 35f;

    [Header("Channeled / Multi-Tick")]
    [Min(1)] public int repeatCount = 1;
    public float repeatInterval = 0.25f;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        if (repeatCount <= 1)
        {
            CastLines(caster, enemyLayers, onHitEffects);
            return;
        }

        AbilityRunner.GetOrAdd(caster)?.RunRoutine(RepeatLinesRoutine(caster, enemyLayers, onHitEffects));
    }

    private IEnumerator RepeatLinesRoutine(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        for (int i = 0; i < repeatCount; i++)
        {
            if (caster == null) yield break;
            CastLines(caster, enemyLayers, onHitEffects);
            if (i < repeatCount - 1) yield return new WaitForSeconds(repeatInterval);
        }
    }

    private void CastLines(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        Vector3 origin = caster.position + caster.TransformDirection(originOffset);
        LayerMask mask = ResolveTargetMask(caster, enemyLayers, targetFilter);
        HashSet<GameObject> alreadyHit = new HashSet<GameObject>();

        for (int l = 0; l < lineCount; l++)
        {
            float yaw = GetSpreadYaw(l, lineCount, spreadAngle);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * caster.forward;
            RaycastHit[] hits = Physics.SphereCastAll(origin, width * 0.5f, dir, length, mask);
            AbilityContext ctx = new AbilityContext(caster, origin, dir, enemyLayers);

            for (int h = 0; h < hits.Length; h++)
            {
                GameObject go = hits[h].collider.gameObject;
                if (go.transform == caster && targetFilter == TargetFilter.EnemiesOnly) continue;
                if (!alreadyHit.Add(go)) continue;

                ApplyEffects(ctx, go, onHitEffects);
            }
        }
    }

    private static float GetSpreadYaw(int index, int total, float totalSpread)
    {
        if (total <= 1) return 0f;
        float t = index / (float)(total - 1);
        return Mathf.Lerp(-totalSpread * 0.5f, totalSpread * 0.5f, t);
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 origin = caster.position + caster.TransformDirection(originOffset);
        for (int l = 0; l < lineCount; l++)
        {
            float yaw = GetSpreadYaw(l, lineCount, spreadAngle);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * caster.forward;
            Gizmos.DrawRay(origin, dir * length);
        }
    }
}

[Serializable]
public class ProjectileDelivery : AbilityDelivery
{
    public GameObject projectilePrefab;
    public float speed = 14f;
    public float lifetime = 3f;
    public Vector3 originOffset = new Vector3(0f, 1f, 0.5f);

    [Header("Multi-Shot & Spread")]
    [Min(1)] public int projectileCount = 1;
    public float spreadAngle = 30f;

    [Header("Advanced Projectile Behavior")]
    [Tooltip("0 = hits 1 target and despawns, >0 = pierces N extra targets, -1 = infinite pierce.")]
    public int pierceCount = 0;
    public float homingStrength = 0f;
    [Tooltip("If true, acts as a grappling hook (pulls light enemy or pulls caster to heavy target/wall).")]
    public bool isGrapplingHook = false;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        if (projectilePrefab == null)
        {
            Debug.LogWarning("ProjectileDelivery has no projectilePrefab assigned!");
            return;
        }

        Vector3 spawnPos = caster.position + caster.TransformDirection(originOffset);
        LayerMask mask = ResolveTargetMask(caster, enemyLayers, targetFilter);

        for (int i = 0; i < projectileCount; i++)
        {
            float yaw = projectileCount <= 1 ? 0f : Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (float)(projectileCount - 1));
            Quaternion rot = caster.rotation * Quaternion.Euler(0f, yaw, 0f);

            GameObject projObj = UnityEngine.Object.Instantiate(projectilePrefab, spawnPos, rot);
            if (projObj.TryGetComponent<SimpleProjectile>(out SimpleProjectile proj))
            {
                proj.InitializeModular(
                    caster,
                    speed,
                    lifetime,
                    mask,
                    pierceCount,
                    homingStrength,
                    isGrapplingHook,
                    onHitEffects);
            }
        }
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 spawnPos = caster.position + caster.TransformDirection(originOffset);
        Gizmos.DrawWireSphere(spawnPos, 0.2f);
        for (int i = 0; i < projectileCount; i++)
        {
            float yaw = projectileCount <= 1 ? 0f : Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, i / (float)(projectileCount - 1));
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * caster.forward;
            Gizmos.DrawRay(spawnPos, dir * 4f);
        }
    }
}

public enum DashDirectionMode
{
    Forward,
    Backward
}

[Serializable]
public class DashDelivery : AbilityDelivery
{
    public float distance = 5f;
    public float duration = 0.2f;
    public DashDirectionMode directionMode = DashDirectionMode.Forward;

    [Header("Collision & Impact")]
    public bool stopOnFirstHit = false;
    public float hitRadius = 1.2f;
    public float bounceBackForce = 0f;
    public float endAoERadius = 0f;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        AbilityRunner.GetOrAdd(caster)?.RunRoutine(DashRoutine(caster, enemyLayers, onHitEffects));
    }

    private IEnumerator DashRoutine(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        Vector3 dir = (directionMode == DashDirectionMode.Backward) ? -caster.forward : caster.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) yield break;
        dir.Normalize();

        float elapsed = 0f;
        float speed = duration > 0.01f ? distance / duration : distance;
        CharacterController cc = caster.GetComponent<CharacterController>();
        LayerMask mask = ResolveTargetMask(caster, enemyLayers, targetFilter);
        HashSet<GameObject> hitTargets = new HashSet<GameObject>();
        bool stoppedEarly = false;

        while (elapsed < duration && caster != null)
        {
            float step = speed * Time.deltaTime;
            if (cc != null && cc.enabled)
            {
                cc.Move(dir * step);
            }
            else
            {
                caster.position += dir * step;
            }

            if (hitRadius > 0f && onHitEffects != null && onHitEffects.Count > 0)
            {
                Collider[] hits = Physics.OverlapSphere(caster.position, hitRadius, mask);
                AbilityContext ctx = new AbilityContext(caster, caster.position, dir, enemyLayers);

                for (int i = 0; i < hits.Length; i++)
                {
                    GameObject go = hits[i].gameObject;
                    if (go.transform == caster) continue;
                    if (!hitTargets.Add(go)) continue;

                    ApplyEffects(ctx, go, onHitEffects);

                    if (stopOnFirstHit)
                    {
                        stoppedEarly = true;
                        break;
                    }
                }
            }

            if (stoppedEarly)
            {
                if (bounceBackForce > 0f && caster.TryGetComponent<KnockbackReceiver>(out KnockbackReceiver kb))
                {
                    kb.ApplyKnockback(-dir, bounceBackForce);
                }
                break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (endAoERadius > 0f && caster != null)
        {
            OverlapAndApply(caster, caster.position, caster.forward, endAoERadius, 360f, enemyLayers, targetFilter, onHitEffects);
        }
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 dir = (directionMode == DashDirectionMode.Backward) ? -caster.forward : caster.forward;
        Vector3 endPos = caster.position + dir * distance;
        Gizmos.DrawLine(caster.position, endPos);
        if (endAoERadius > 0f) Gizmos.DrawWireSphere(endPos, endAoERadius);
    }
}

[Serializable]
public class GroundZoneDelivery : AbilityDelivery
{
    public GameObject zonePrefab;
    public float radius = 3f;
    public float duration = 4f;
    public float tickInterval = 0.5f;
    public Vector3 originOffset = Vector3.zero;

    [Header("Detonation (Powder Keg / Mirage Decoy)")]
    public bool detonateOnEnd = false;
    public bool detonateOnProjectileHit = false;
    [SerializeReference] public List<AbilityEffect> detonateEffects = new List<AbilityEffect>();

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        Vector3 spawnPos = caster.position + caster.TransformDirection(originOffset);
        GameObject zoneObj = zonePrefab != null
            ? UnityEngine.Object.Instantiate(zonePrefab, spawnPos, Quaternion.identity)
            : new GameObject("AbilityGroundZone");

        if (zonePrefab == null) zoneObj.transform.position = spawnPos;

        if (!zoneObj.TryGetComponent<GroundZone>(out GroundZone zone))
        {
            zone = zoneObj.AddComponent<GroundZone>();
        }

        LayerMask mask = ResolveTargetMask(caster, enemyLayers, targetFilter);
        zone.Initialize(
            caster,
            mask,
            radius,
            duration,
            tickInterval,
            onHitEffects,
            detonateEffects,
            detonateOnEnd,
            detonateOnProjectileHit);
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Vector3 spawnPos = caster.position + caster.TransformDirection(originOffset);
        Gizmos.DrawWireSphere(spawnPos, radius);
    }
}

[Serializable]
public class ChainWarpDelivery : AbilityDelivery
{
    public float searchRadius = 7f;
    [Min(1)] public int maxTargets = 4;
    public float delayBetweenWarps = 0.12f;
    public bool returnToStart = true;

    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        AbilityRunner.GetOrAdd(caster)?.RunRoutine(WarpRoutine(caster, enemyLayers, onHitEffects));
    }

    private IEnumerator WarpRoutine(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        Vector3 startPos = caster.position;
        LayerMask mask = ResolveTargetMask(caster, enemyLayers, targetFilter);
        Collider[] candidates = Physics.OverlapSphere(startPos, searchRadius, mask);
        List<GameObject> targets = new List<GameObject>();

        for (int i = 0; i < candidates.Length && targets.Count < maxTargets; i++)
        {
            if (candidates[i].transform == caster) continue;
            if (candidates[i].TryGetComponent<Health>(out Health h) && !h.IsDead)
            {
                targets.Add(candidates[i].gameObject);
            }
        }

        for (int i = 0; i < targets.Count; i++)
        {
            if (caster == null) yield break;
            GameObject target = targets[i];
            if (target == null) continue;

            Vector3 dir = (target.transform.position - caster.position).normalized;
            caster.position = target.transform.position - dir * 1f;
            AbilityContext ctx = new AbilityContext(caster, caster.position, dir, enemyLayers);
            ApplyEffects(ctx, target, onHitEffects);

            yield return new WaitForSeconds(delayBetweenWarps);
        }

        if (returnToStart && caster != null)
        {
            caster.position = startPos;
        }
    }

    public override void DrawGizmo(Transform caster, Color gizmoColor)
    {
        Gizmos.color = gizmoColor;
        Gizmos.DrawWireSphere(caster.position, searchRadius);
    }
}

[Serializable]
public class SelfDelivery : AbilityDelivery
{
    public override void Execute(Transform caster, LayerMask enemyLayers, List<AbilityEffect> onHitEffects)
    {
        // Self-buffs/stances use onCastEffects on AbilitySO; if onHitEffects are provided, apply to caster too.
        if (onHitEffects != null && onHitEffects.Count > 0)
        {
            AbilityContext ctx = new AbilityContext(caster, caster.position, caster.forward, enemyLayers);
            ApplyEffects(ctx, caster.gameObject, onHitEffects);
        }
    }
}
