using System.Collections.Generic;
using PurrNet;
using UnityEngine;

[RequireComponent(typeof(Health), typeof(PlayerController), typeof(PlayerCombat))]
public class PlayerClassManager : NetworkBehaviour
{
    [Header("Available Classes")]
    [Tooltip("Assign all playable PlayerClassSO assets here so class indices sync across the network.")]
    [SerializeField] private List<PlayerClassSO> availableClasses = new List<PlayerClassSO>();
    [SerializeField] private int defaultClassIndex = 0;

    private SyncVar<int> activeClassIndex = new SyncVar<int>(0);
    private SyncVar<bool> activeUseSkill1b = new SyncVar<bool>(false);
    private SyncVar<bool> activeUseSkill2b = new SyncVar<bool>(false);

    private Health health;
    private PlayerController controller;
    private PlayerCombat combat;

    public IReadOnlyList<PlayerClassSO> AvailableClasses => availableClasses;

    public PlayerClassSO StartingClass => (availableClasses.Count > defaultClassIndex && defaultClassIndex >= 0)
        ? availableClasses[defaultClassIndex]
        : null;

    public PlayerClassSO CurrentClass { get; private set; }
    public int CurrentClassIndex => activeClassIndex.value;
    public bool UseSkill1b => activeUseSkill1b.value;
    public bool UseSkill2b => activeUseSkill2b.value;

    private void Awake()
    {
        health = GetComponent<Health>();
        controller = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
    }

    protected override void OnSpawned()
    {
        base.OnSpawned();
        activeClassIndex.onChanged += OnClassIndexChanged;
        activeUseSkill1b.onChanged += OnSkillVariantChanged;
        activeUseSkill2b.onChanged += OnSkillVariantChanged;

        if (isServer)
        {
            activeClassIndex.value = Mathf.Clamp(defaultClassIndex, 0, Mathf.Max(0, availableClasses.Count - 1));
        }

        ApplyCurrentClass();
    }

    protected override void OnDespawned()
    {
        activeClassIndex.onChanged -= OnClassIndexChanged;
        activeUseSkill1b.onChanged -= OnSkillVariantChanged;
        activeUseSkill2b.onChanged -= OnSkillVariantChanged;
        base.OnDespawned();
    }

    private void OnClassIndexChanged(int newIndex)
    {
        ApplyCurrentClass();
    }

    private void OnSkillVariantChanged(bool _)
    {
        ApplyCurrentClass();
    }

    /// <summary>
    /// Call this from your Class Selection UI on the local player (lobby or in-game).
    /// </summary>
    public void RequestClassChange(int classIndex, bool useSkill1b = false, bool useSkill2b = false)
    {
        if (!isOwner) return;
        SetClassServerRpc(classIndex, useSkill1b, useSkill2b);
    }

    [ServerRpc]
    private void SetClassServerRpc(int classIndex, bool useSkill1b, bool useSkill2b)
    {
        if (classIndex >= 0 && classIndex < availableClasses.Count)
        {
            activeClassIndex.value = classIndex;
            activeUseSkill1b.value = useSkill1b;
            activeUseSkill2b.value = useSkill2b;
        }
    }

    private void ApplyCurrentClass()
    {
        int index = activeClassIndex.value;
        if (index < 0 || index >= availableClasses.Count) return;

        PlayerClassSO chosenClass = availableClasses[index];
        if (chosenClass == null) return;

        CurrentClass = chosenClass;
        health.InitializeHealth(chosenClass.maxHealth);
        controller.SetMoveSpeed(chosenClass.moveSpeed);
        combat.EquipClassAbilities(chosenClass, activeUseSkill1b.value, activeUseSkill2b.value);
    }
}