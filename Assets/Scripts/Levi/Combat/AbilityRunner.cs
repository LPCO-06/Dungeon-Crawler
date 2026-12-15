using System.Collections;
using UnityEngine;

/// <summary>
/// Lightweight coroutine host attached to casters (Players/Enemies) to execute
/// multi-hit, delayed, channeled, or dash-based abilities.
/// </summary>
public class AbilityRunner : MonoBehaviour
{
    public static AbilityRunner GetOrAdd(Transform caster)
    {
        if (caster == null) return null;
        if (!caster.TryGetComponent<AbilityRunner>(out AbilityRunner runner))
        {
            runner = caster.gameObject.AddComponent<AbilityRunner>();
        }
        return runner;
    }

    public Coroutine RunRoutine(IEnumerator routine)
    {
        return StartCoroutine(routine);
    }
}
