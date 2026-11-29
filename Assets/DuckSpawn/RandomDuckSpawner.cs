using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RandomDuckSpawner : MonoBehaviour
{
    [Header("Rubber Duck Prefab")]
    public GameObject RubberDuckPrefab;

    [Header("Spawn Point Groups")]
    public Transform SpawnPointsParent;

    [Header("Spawn Settings")]
    [Min(0f)]
    public float HeightOffset = 0.5f;

    [Min(0f)]
    public float RespawnTime = 15f;

    [Header("Collection")]
    public string CollectorTag = "";

    // Track each individual spawn point.
    private readonly Dictionary<Transform, RubberDuckCollectible>
        activeDucks = new();

    // Track which spawn point belongs to each duck.
    private readonly Dictionary<RubberDuckCollectible, Transform>
        duckSpawnPoints = new();

    // Each spawn point has its own respawn timer.
    private readonly HashSet<Transform>
        respawningPoints = new();

    // ==========================================
    // INITIALIZATION
    // ==========================================

    void Start()
    {
        SpawnDucks();
    }

    // ==========================================
    // SPAWN ALL DUCKS
    // ==========================================

    public void SpawnDucks()
    {
        if (SpawnPointsParent == null)
        {
            SpawnPointsParent =
                transform.Find("DuckSpawnPoints");
        }

        if (RubberDuckPrefab == null)
        {
            Debug.LogError(
                "DuckSpawner: RubberDuckPrefab is not assigned!",
                this
            );

            return;
        }

        if (SpawnPointsParent == null)
        {
            Debug.LogError(
                "DuckSpawner: Cannot find DuckSpawnPoints!",
                this
            );

            return;
        }

        int rowCount = 0;
        int duckCount = 0;

        foreach (Transform row in SpawnPointsParent)
        {
            if (!row.gameObject.activeInHierarchy)
                continue;

            rowCount++;

            // Spawn a duck at EVERY point in this row.
            foreach (Transform point in row)
            {
                if (!point.gameObject.activeInHierarchy)
                    continue;

                SpawnAtPoint(row, point);

                duckCount++;
            }
        }

        Debug.Log(
            "DuckSpawner: Found " +
            rowCount +
            " rows and " +
            duckCount +
            " active spawn points.",
            this
        );

        if (rowCount == 0)
        {
            Debug.LogWarning(
                "DuckSpawner: No active rows found!",
                this
            );
        }
    }

    // ==========================================
    // SPAWN AN INDIVIDUAL DUCK
    // ==========================================

    private void SpawnAtPoint(
        Transform row,
        Transform point)
    {
        if (row == null ||
            point == null ||
            RubberDuckPrefab == null)
        {
            return;
        }

        if (!point.gameObject.activeInHierarchy)
            return;

        // Prevent duplicate ducks at this point.
        if (activeDucks.TryGetValue(
                point,
                out var existingDuck) &&
            existingDuck != null)
        {
            return;
        }

        // Do not spawn while this point
        // is waiting for its respawn timer.
        if (respawningPoints.Contains(point))
            return;

        Vector3 spawnPosition =
            point.position +
            Vector3.up * HeightOffset;

        GameObject duck = Instantiate(
            RubberDuckPrefab,
            spawnPosition,
            Quaternion.identity,
            transform
        );

        duck.name =
            "RubberDuck_" +
            row.name +
            "_" +
            point.name;

        RubberDuckCollectible collectible =
            duck.GetComponent<RubberDuckCollectible>();

        if (collectible == null)
        {
            collectible =
                duck.AddComponent<RubberDuckCollectible>();
        }

        // Connect the duck to its original row.
        collectible.Setup(
            this,
            row,
            CollectorTag
        );

        // Track the exact spawn point.
        activeDucks[point] = collectible;

        duckSpawnPoints[collectible] = point;

        duck.SetActive(true);

        Debug.Log(
            "DuckSpawner: Spawned duck in " +
            row.name +
            " at " +
            point.name,
            duck
        );
    }

    // ==========================================
    // HANDLE DUCK COLLECTION
    // ==========================================

    public void DuckCollected(
        RubberDuckCollectible duck,
        GameObject collector)
    {
        if (duck == null)
            return;

        // Find the specific point that this
        // duck was spawned at.
        if (!duckSpawnPoints.TryGetValue(
                duck,
                out Transform point))
        {
            return;
        }

        if (point == null)
            return;

        Transform row = duck.SpawnRow;

        if (row == null)
            return;

        // Verify this is the correct duck.
        if (!activeDucks.TryGetValue(
                point,
                out var activeDuck))
        {
            return;
        }

        if (activeDuck != duck)
            return;

        // Remove only the collected duck.
        // Other ducks in this row remain active.
        activeDucks.Remove(point);

        duckSpawnPoints.Remove(duck);

        string collectorName =
            collector != null
                ? collector.name
                : "Unknown Kart";

        Debug.Log(
            "DuckSpawner: " +
            collectorName +
            " collected a duck from " +
            row.name +
            " at " +
            point.name +
            ". Respawning in " +
            RespawnTime +
            " seconds."
        );

        // Disable only this duck.
        duck.gameObject.SetActive(false);

        Destroy(duck.gameObject);

        // Start an independent respawn timer.
        if (respawningPoints.Add(point))
        {
            StartCoroutine(
                RespawnAfterDelay(row, point)
            );
        }
    }

    // ==========================================
    // RESPAWN INDIVIDUAL DUCK
    // ==========================================

    private IEnumerator RespawnAfterDelay(
        Transform row,
        Transform point)
    {
        yield return new WaitForSeconds(
            RespawnTime
        );

        respawningPoints.Remove(point);

        if (row != null &&
            point != null &&
            row.gameObject.activeInHierarchy &&
            point.gameObject.activeInHierarchy)
        {
            // Respawn only the duck that
            // was previously collected.
            SpawnAtPoint(row, point);
        }
    }

    // ==========================================
    // DISPLAY SPAWN POINTS IN UNITY
    // ==========================================

    void OnDrawGizmosSelected()
    {
        Transform parent = SpawnPointsParent;

        if (parent == null)
        {
            parent =
                transform.Find("DuckSpawnPoints");
        }

        if (parent == null)
            return;

        Gizmos.color = Color.yellow;

        foreach (Transform row in parent)
        {
            foreach (Transform point in row)
            {
                Gizmos.DrawWireSphere(
                    point.position +
                    Vector3.up * HeightOffset,
                    0.5f
                );
            }
        }
    }
}