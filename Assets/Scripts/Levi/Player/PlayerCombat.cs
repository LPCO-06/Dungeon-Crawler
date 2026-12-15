using PurrNet;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCombat : NetworkBehaviour
{
    [Header("Target Detection")]
    [SerializeField] private LayerMask enemyLayers;

    [Header("Input Action References")]
    [SerializeField] private InputActionReference primaryAction;
    [SerializeField] private InputActionReference secondaryAction;
    [SerializeField] private InputActionReference skill1Action;
    [SerializeField] private InputActionReference skill2Action;

    [Header("Debug Visualization")]
    [SerializeField] private bool showAbilityGizmos = true;

    private AbilitySO[] abilities = new AbilitySO[4];
    private float[] cooldownTimers = new float[4];
    private StatusEffectController statusController;

    private void Awake()
    {
        statusController = GetComponent<StatusEffectController>();
    }

    protected override void OnSpawned()
    {
        base.OnSpawned();
        if (!isOwner) return;

        EnableAction(primaryAction);
        EnableAction(secondaryAction);
        EnableAction(skill1Action);
        EnableAction(skill2Action);
    }

    protected override void OnDespawned()
    {
        if (isOwner)
        {
            DisableAction(primaryAction);
            DisableAction(secondaryAction);
            DisableAction(skill1Action);
            DisableAction(skill2Action);
        }
        base.OnDespawned();
    }

    private void EnableAction(InputActionReference actionRef)
    {
        if (actionRef != null) actionRef.action.Enable();
    }

    private void DisableAction(InputActionReference actionRef)
    {
        if (actionRef != null) actionRef.action.Disable();
    }

    public void EquipClassAbilities(PlayerClassSO playerClass, bool useSkill1b = false, bool useSkill2b = false)
    {
        abilities[0] = playerClass.primaryAttack;
        abilities[1] = playerClass.secondaryAttack;
        abilities[2] = playerClass.GetSkill1(useSkill1b);
        abilities[3] = playerClass.GetSkill2(useSkill2b);

        for (int i = 0; i < cooldownTimers.Length; i++)
        {
            cooldownTimers[i] = 0f;
        }
    }

    public AbilitySO GetAbility(int slotIndex)
    {
        if (abilities == null || slotIndex < 0 || slotIndex >= abilities.Length) return null;
        return abilities[slotIndex];
    }

    public float GetRemainingCooldown(int slotIndex)
    {
        if (cooldownTimers == null || slotIndex < 0 || slotIndex >= cooldownTimers.Length) return 0f;
        return Mathf.Max(0f, cooldownTimers[slotIndex]);
    }

    private void Update()
    {
        for (int i = 0; i < cooldownTimers.Length; i++)
        {
            if (cooldownTimers[i] > 0f)
            {
                cooldownTimers[i] -= Time.deltaTime;
            }
        }

        if (!isOwner) return;
        if (statusController != null && statusController.IsStunned) return;

        if (IsTriggered(primaryAction)) TryUseAbility(0);
        if (IsTriggered(secondaryAction)) TryUseAbility(1);
        if (IsTriggered(skill1Action)) TryUseAbility(2);
        if (IsTriggered(skill2Action)) TryUseAbility(3);
    }

    private bool IsTriggered(InputActionReference actionRef)
    {
        return actionRef != null && actionRef.action != null && actionRef.action.WasPressedThisFrame();
    }

    private void TryUseAbility(int slotIndex)
    {
        AbilitySO ability = abilities[slotIndex];
        if (ability == null || cooldownTimers[slotIndex] > 0f) return;

        float atkSpeed = (statusController != null && statusController.AttackSpeedMultiplier > 0f)
            ? statusController.AttackSpeedMultiplier
            : 1f;
        cooldownTimers[slotIndex] = ability.cooldown / atkSpeed;
        RequestUseAbilityServerRpc(slotIndex, transform.position, transform.rotation);
    }

    [ServerRpc]
    private void RequestUseAbilityServerRpc(int slotIndex, Vector3 castPosition, Quaternion castRotation)
    {
        if (slotIndex < 0 || slotIndex >= abilities.Length) return;

        AbilitySO ability = abilities[slotIndex];
        if (ability == null) return;

        // Sync transform position/rotation on server before activating hitbox/projectile
        transform.SetPositionAndRotation(castPosition, castRotation);
        ability.Activate(transform, enemyLayers);
    }

    private void OnDrawGizmosSelected()
    {
        if (!showAbilityGizmos) return;

        Color[] slotColors = { Color.cyan, Color.green, Color.yellow, Color.magenta };

        if (Application.isPlaying)
        {
            for (int i = 0; i < abilities.Length; i++)
            {
                if (abilities[i] != null)
                {
                    abilities[i].DrawGizmo(transform, slotColors[i]);
                }
            }
        }
        else if (TryGetComponent<PlayerClassManager>(out PlayerClassManager classManager) && classManager.StartingClass != null)
        {
            PlayerClassSO previewClass = classManager.StartingClass;
            if (previewClass.primaryAttack != null) previewClass.primaryAttack.DrawGizmo(transform, slotColors[0]);
            if (previewClass.secondaryAttack != null) previewClass.secondaryAttack.DrawGizmo(transform, slotColors[1]);
            if (previewClass.skill1a != null) previewClass.skill1a.DrawGizmo(transform, slotColors[2]);
            if (previewClass.skill2a != null) previewClass.skill2a.DrawGizmo(transform, slotColors[3]);
        }
    }
}