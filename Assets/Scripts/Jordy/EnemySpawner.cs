using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [SerializeField] private GameObject[] enemyPrefabs;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private int totalEnemies = 5;
    [SerializeField] private int maxAliveAtOnce = 3;
    [SerializeField] private float spawnDelay = 1.5f;

    private readonly List<GameObject> aliveEnemies = new List<GameObject>();
    private bool hasTriggered;

    private void OnTriggerEnter(Collider other)
    {
        Activate(other.gameObject);
    }

    // 2D games
    private void OnTriggerEnter2D(Collider2D other)
    {
        Activate(other.gameObject);
    }

    private void Activate(GameObject other)
    {
        if (hasTriggered || !other.CompareTag("Player")) return;
        hasTriggered = true;
        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        int spawned = 0;

        while (spawned < totalEnemies)
        {
            aliveEnemies.RemoveAll(e => e == null);

            if (aliveEnemies.Count < maxAliveAtOnce)
            {
                GameObject prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
                Transform point = spawnPoints[Random.Range(0, spawnPoints.Length)];
                aliveEnemies.Add(Instantiate(prefab, point.position, point.rotation));
                spawned++;
            }

            yield return new WaitForSeconds(spawnDelay);
        }
    }
}