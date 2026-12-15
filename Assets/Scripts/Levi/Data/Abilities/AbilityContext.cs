using UnityEngine;

/// <summary>
/// Runtime execution context passed through deliveries and effects.
/// </summary>
public struct AbilityContext
{
    public Transform Caster;
    public Vector3 Origin;
    public Vector3 Direction;
    public LayerMask TargetLayers;
    public int PierceCount;
    public Health CasterHealth;
    public StatusEffectController CasterStatus;

    public AbilityContext(Transform caster, Vector3 origin, Vector3 direction, LayerMask targetLayers, int pierceCount = 0)
    {
        Caster = caster;
        Origin = origin;
        Direction = direction.sqrMagnitude > 0.001f ? direction.normalized : (caster != null ? caster.forward : Vector3.forward);
        TargetLayers = targetLayers;
        PierceCount = pierceCount;
        CasterHealth = caster != null ? caster.GetComponent<Health>() : null;
        CasterStatus = caster != null ? caster.GetComponent<StatusEffectController>() : null;
    }
}
