using UnityEngine;
using System.Collections.Generic;

public class HumanNPCSpawner : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private HumanRandomNPC humanPrefab;
    [SerializeField] private string treeTag = "Tree";
    [SerializeField] private Transform[] spawnPoints; // optional; if empty, uses around trees

    [Header("Rules")]
    [SerializeField] private int maxConcurrentHumans = 8;
    [SerializeField] private float spawnDelaySeconds = 5f;

    private readonly List<HumanRandomNPC> activeHumans = new List<HumanRandomNPC>();
    private float nextSpawnTime = 0f;

    private void OnEnable()
    {
        TreeCapturePoint.OnTreeCaptured += OnTreeCaptured;
    }

    private void OnDisable()
    {
        TreeCapturePoint.OnTreeCaptured -= OnTreeCaptured;
    }

    private void Update()
    {
        CleanupDeadEntries();

        if (Time.time < nextSpawnTime) return;
        if (activeHumans.Count >= maxConcurrentHumans) return;
        if (!CanSpawnBasedOnTreeState()) return;

        TrySpawnOne();
        nextSpawnTime = Time.time + spawnDelaySeconds;
    }

    private bool CanSpawnBasedOnTreeState()
    {
        GameObject[] trees = GameObject.FindGameObjectsWithTag(treeTag);
        if (trees == null || trees.Length == 0) return false;
        bool anyNeutralOrPlayer = false;
        int enemyOwned = 0;
        foreach (var t in trees)
        {
            var cp = t.GetComponent<TreeCapturePoint>();
            if (cp == null) continue;
            if (!cp.IsCaptured) { anyNeutralOrPlayer = true; }
            else if (cp.CapturedBy == TeamSide.Player) { anyNeutralOrPlayer = true; }
            else if (cp.CapturedBy == TeamSide.Enemy) { enemyOwned++; }
        }
        // Spawn if there is at least one neutral or player tree, and not all trees are enemy owned
        return anyNeutralOrPlayer && enemyOwned < trees.Length;
    }

    private void TrySpawnOne()
    {
        if (humanPrefab == null) return;

        Vector3 pos;
        Quaternion rot = Quaternion.identity;
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform sp = spawnPoints[Random.Range(0, spawnPoints.Length)];
            pos = sp.position;
            rot = sp.rotation;
        }
        else
        {
            // Pick a random tree and spawn nearby
            GameObject[] trees = GameObject.FindGameObjectsWithTag(treeTag);
            if (trees == null || trees.Length == 0) return;
            var t = trees[Random.Range(0, trees.Length)].transform;
            Vector2 circle = Random.insideUnitCircle * 3f;
            pos = t.position + new Vector3(circle.x, 0f, circle.y);
        }

        HumanRandomNPC npc = Instantiate(humanPrefab, pos, rot);
        activeHumans.Add(npc);
    }

    private void CleanupDeadEntries()
    {
        for (int i = activeHumans.Count - 1; i >= 0; i--)
        {
            if (activeHumans[i] == null)
            {
                activeHumans.RemoveAt(i);
            }
        }
    }

    private void OnTreeCaptured(TeamSide team, TreeCapturePoint point)
    {
        // Force re-check on next Update
        nextSpawnTime = 0f;
    }
}



