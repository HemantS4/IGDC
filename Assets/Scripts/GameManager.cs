using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class GameManager : MonoBehaviour
{
    [Header("Player")] 
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Enemy Spawning")] 
    [SerializeField] private EnemyDogAI enemyPrefab;
    [SerializeField] private Transform[] homeSpawns; // Positions with Home tag or set explicitly
    [SerializeField] private int enemiesPerHome = 1;

    private readonly List<EnemyDogAI> activeEnemies = new List<EnemyDogAI>();

    [Header("Trees")] 
    [SerializeField] private string treeTag = "Tree";
    [SerializeField] private int totalTrees;
    [SerializeField] private int playerCapturedCount;
    [SerializeField] private int enemyCapturedCount;

    private void Awake()
    {
        if (playerHealth == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) playerHealth = playerObj.GetComponent<PlayerHealth>();
        }

        // Initialize tree counts
        GameObject[] trees = GameObject.FindGameObjectsWithTag(treeTag);
        totalTrees = trees != null ? trees.Length : 0;
        playerCapturedCount = 0;
        enemyCapturedCount = 0;
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDied += HandlePlayerDeath;
        }

        TreeCapturePoint.OnTreeCaptured += OnTreeCaptured;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDied -= HandlePlayerDeath;
        }

        TreeCapturePoint.OnTreeCaptured -= OnTreeCaptured;
    }

    private void Start()
    {
        if (homeSpawns == null || homeSpawns.Length == 0)
        {
            // Auto-find homes by tag
            GameObject[] homes = GameObject.FindGameObjectsWithTag("Home");
            homeSpawns = new Transform[homes.Length];
            for (int i = 0; i < homes.Length; i++) homeSpawns[i] = homes[i].transform;
        }
        SpawnEnemiesAtHomes();

        // Count initial captured trees
        RecountTrees();
    }

    private void SpawnEnemiesAtHomes()
    {
        if (enemyPrefab == null || homeSpawns == null) return;
        foreach (Transform home in homeSpawns)
        {
            for (int i = 0; i < enemiesPerHome; i++)
            {
                EnemyDogAI enemy = Instantiate(enemyPrefab, home.position, home.rotation);
                activeEnemies.Add(enemy);
            }
        }
    }

    private void HandlePlayerDeath()
    {
        Scene current = SceneManager.GetActiveScene();
        SceneManager.LoadScene(current.buildIndex);
    }

    private void OnTreeCaptured(TeamSide team, TreeCapturePoint point)
    {
        // Recount when capture events happen
        RecountTrees();
    }

    private void RecountTrees()
    {
        playerCapturedCount = 0;
        enemyCapturedCount = 0;
        GameObject[] trees = GameObject.FindGameObjectsWithTag(treeTag);
        foreach (var t in trees)
        {
            var cp = t.GetComponent<TreeCapturePoint>();
            if (cp == null) continue;
            if (cp.IsCapturedBy(TeamSide.Player)) playerCapturedCount++;
            else if (cp.IsCapturedBy(TeamSide.Enemy)) enemyCapturedCount++;
        }
        totalTrees = trees != null ? trees.Length : 0;
        // You can add UI updates here if needed
    }
}




