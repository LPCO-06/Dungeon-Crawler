using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "NewPlayerClass", menuName = "DungeonCrawler/Player Class")]
public class PlayerClassSO : ScriptableObject
{
    [Header("Class Identity")]
    public string className = "Wolf";
    public string classDescription = "Lorem ipsum.";

    [Header("Base Stats")]
    public float maxHealth = 16f;
    public float moveSpeed = 5.5f;

    [Header("4-Slot Ability Kit (with 1a/1b & 2a/2b choices)")]
    public AbilitySO primaryAttack;
    public AbilitySO secondaryAttack;
    [FormerlySerializedAs("skill1")] public AbilitySO skill1a;
    public AbilitySO skill1b;
    [FormerlySerializedAs("skill2")] public AbilitySO skill2a;
    public AbilitySO skill2b;

    [Header("UI")] public Sprite icon;

    public AbilitySO GetSkill1(bool useVariantB) => (useVariantB && skill1b != null) ? skill1b : skill1a;
    public AbilitySO GetSkill2(bool useVariantB) => (useVariantB && skill2b != null) ? skill2b : skill2a;
}