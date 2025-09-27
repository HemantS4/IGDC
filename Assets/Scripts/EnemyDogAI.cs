using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class EnemyDogAI : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private string treeTag = "Tree";
    [SerializeField] private string homeTag = "Home";
    [SerializeField] private Transform home; // Optional explicit home
    [SerializeField] private float detectionRadius = 15f;
    [SerializeField] private float barkRange = 4f;
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float rotationSpeed = 10f;
    [SerializeField] private int barksToScare = 3;
    [SerializeField] private float retreatSpeedMultiplier = 1.5f;
    [SerializeField] private AudioSource[] barkSources;
    [SerializeField] private float barkCooldown = 1.2f;
    [SerializeField] private GameObject lockOnIndicator; // Optional visual indicator

    [Header("Pathfinding")]
    [SerializeField] private float pathfindingNodeSpacing = 1f;
    [SerializeField] private float maxPathDistance = 50f;
    [SerializeField] private float obstacleCheckRadius = 0.5f;
    [SerializeField] private LayerMask obstacleLayerMask = -1;
    [SerializeField] private float repathInterval = 0.5f;
    [SerializeField] private float stuckThreshold = 2f;
    [SerializeField] private float stuckTime = 3f;
    [SerializeField] private bool showDebugPath = false;

    private Transform player;
    private Transform tree;
    private TreeCapturePoint treeCapturePoint;
    private Transform[] allTrees;
    private Vector3 homePosition;
    private Transform currentBase;
    private CharacterController controller;
    private AudioSource audioSource;

    // Pathfinding variables
    private List<Vector3> currentPath = new List<Vector3>();
    private int currentPathIndex = 0;
    private Vector3 lastTargetPosition;
    private float lastRepathTime = 0f;
    private Vector3 lastPosition;
    private float stuckTimer = 0f;
    private bool isPathfinding = false;
    private bool hasValidPath = false;
    private bool isStuck = false;

    private float gravity = -9.81f * 2f;
    private Vector3 velocity;
    private bool canBark = true;
    private int barksHeard = 0;
    private bool isRetreating = false;
    private bool scaredUseHome = false;
    private bool intendDespawnAtHome = false;

    [Header("Combat")]
    [SerializeField] private int attackDamage = 10;
    [SerializeField] private float attackRange = 1.4f;
    [SerializeField] private float attackCooldown = 1.0f;
    private float lastAttackTime = -999f;

    [Header("Roaming")] 
    [SerializeField] private float roamRepathTime = 4f;
    [SerializeField] private float roamArriveDistance = 0.6f;
    private bool isRoaming = false;
    private Vector3 roamMinBounds;
    private Vector3 roamMaxBounds;
    private Vector3 roamTarget;
    private float nextRoamPickTime = 0f;

    [Header("Targeting")]
    [SerializeField] private float retargetInterval = 2.0f;
    private float nextRetargetTime = 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) player = playerObj.transform;

        // Resolve home
        if (home == null)
        {
            GameObject homeObj = GameObject.FindGameObjectWithTag(homeTag);
            if (homeObj != null) home = homeObj.transform;
        }

        // Pick nearest tree as home and cache all trees
        GameObject[] trees = GameObject.FindGameObjectsWithTag(treeTag);
        allTrees = new Transform[trees.Length];
        float best = float.MaxValue;
        for (int i = 0; i < trees.Length; i++)
        {
            var t = trees[i];
            allTrees[i] = t.transform;
            float d = (t.transform.position - transform.position).sqrMagnitude;
            if (d < best)
            {
                best = d;
                tree = t.transform;
            }
        }
        if (tree != null)
        {
            treeCapturePoint = tree.GetComponent<TreeCapturePoint>();
        }

        // Compute roam bounds from trees
        if (allTrees != null && allTrees.Length > 0)
        {
            roamMinBounds = roamMaxBounds = allTrees[0].position;
            foreach (var tr in allTrees)
            {
                roamMinBounds = Vector3.Min(roamMinBounds, tr.position);
                roamMaxBounds = Vector3.Max(roamMaxBounds, tr.position);
            }
        }

        // Initial base preference is tree if available, else home, else current position
        currentBase = tree != null ? tree : (home != null ? home : transform);
        homePosition = home != null ? home.position : (tree != null ? tree.position : transform.position);
        
        lastPosition = transform.position;
    }

    private void Update()
    {
        if (player == null)
        {
            ApplyGravity();
            return;
        }

        // Check if we're stuck
        if (Vector3.Distance(transform.position, lastPosition) < stuckThreshold)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer > stuckTime)
            {
                isStuck = true;
                // If stuck, go back to spawn location
                GoBackToSpawn();
                ApplyGravity();
                return;
            }
        }
        else
        {
            stuckTimer = 0f;
            isStuck = false;
        }
        lastPosition = transform.position;

        if (isRetreating)
        {
            MoveTowardsWithPathfinding(homePosition, moveSpeed * retreatSpeedMultiplier);
            if (Vector3.Distance(transform.position, homePosition) < 0.5f)
            {
                isRetreating = false;
                barksHeard = 0;
                if (intendDespawnAtHome && home != null)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            ApplyGravity();
            return;
        }

        float distToPlayer = Vector3.Distance(transform.position, player.position);
        float distToBase = currentBase != null ? Vector3.Distance(transform.position, currentBase.position) : Mathf.Infinity;

        // If player is closer than our current base (threat), move to player and bark
        if (distToPlayer <= detectionRadius && distToPlayer < distToBase)
        {
            MoveTowardsWithPathfinding(player.position, moveSpeed);
            if (distToPlayer <= barkRange)
            {
                TryBark();
            }
            // Player nearby interrupts capture
            EndCaptureIfAny();

            // Attack if close enough with cooldown
            TryMeleeAttack(distToPlayer);
        }
        else
        {
            // Patrol/return to tree or roam if no capturable trees
            Vector3 basePos = scaredUseHome && home != null ? home.position : (currentBase != null ? currentBase.position : transform.position);
            if (!isRoaming)
            {
                MoveTowardsWithPathfinding(basePos, moveSpeed);
            }
            else
            {
                Roam();
            }

            // Attempt to capture tree when close
            if (treeCapturePoint != null)
            {
                float distToTree = Vector3.Distance(transform.position, tree.position);
                if (distToTree <= 2.0f)
                {
                    treeCapturePoint.BeginCapture(TeamSide.Enemy);
                    treeCapturePoint.TickCapture(TeamSide.Enemy, Time.deltaTime);
                }
                else
                {
                    treeCapturePoint.EndCapture(TeamSide.Enemy);
                }
            }

            // Despawn at home if we are heading home due to being scared
            if (scaredUseHome && home != null && intendDespawnAtHome)
            {
                if (Vector3.Distance(transform.position, home.position) < 0.5f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
        }

        // Periodically re-evaluate for new capturable trees
        if (Time.time >= nextRetargetTime)
        {
            RetargetIfNeeded();
            nextRetargetTime = Time.time + retargetInterval;
        }

        ApplyGravity();
    }

    private void GoBackToSpawn()
    {
        // Clear current path and go directly to spawn location
        ClearPath();
        Vector3 spawnPos = homePosition;
        MoveTowardsDirect(spawnPos, moveSpeed);
        
        // Stop at spawn location
        if (Vector3.Distance(transform.position, spawnPos) < 1f)
        {
            // Stop moving and stay at spawn
            return;
        }
    }

    private void MoveTowardsWithPathfinding(Vector3 target, float speed)
    {
        // Simple reroute: try direct, else scan angles for a clear detour
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return;

        Vector3 desired = to.normalized;
        float probeDistance = Mathf.Max(1.0f, speed * 0.5f);

        if (IsDirectionClear(desired, probeDistance))
        {
            MoveInDirection(desired, speed);
            hasValidPath = true;
            return;
        }

        // Fan scan angles left/right
        int[] angles = new int[] { 15, -15, 30, -30, 45, -45, 60, -60, 90, -90, 120, -120, 150, -150, 180 };
        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 detour = Quaternion.AngleAxis(angles[i], Vector3.up) * desired;
            if (IsDirectionClear(detour, probeDistance))
            {
                MoveInDirection(detour, speed);
                hasValidPath = true;
                return;
            }
        }

        // Nothing clear: fallback to spawn/home
        hasValidPath = false;
        GoBackToSpawn();
    }

    private bool IsDirectPathClear(Vector3 start, Vector3 end)
    {
        Vector3 direction = (end - start).normalized;
        float distance = Vector3.Distance(start, end);
        
        // Check for obstacles along the path
        RaycastHit hit;
        if (Physics.SphereCast(start, obstacleCheckRadius, direction, out hit, distance, obstacleLayerMask))
        {
            return false;
        }
        
        return true;
    }

    private bool IsDirectionClear(Vector3 direction, float distance)
    {
        Vector3 origin = transform.position;
        RaycastHit hit;
        if (Physics.SphereCast(origin, obstacleCheckRadius, direction, out hit, distance, obstacleLayerMask))
        {
            return false;
        }
        return true;
    }

    private void MoveInDirection(Vector3 direction, float speed)
    {
        Vector3 move = direction * speed * Time.deltaTime;
        controller.Move(move);

        Vector3 to = direction;
        if (to.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z));
            transform.rotation = Quaternion.Slerp(transform.rotation, look, rotationSpeed * Time.deltaTime);
        }
    }

    private bool FindPathAroundObstacles(Vector3 target)
    {
        isPathfinding = true;
        
        // Use A* pathfinding with a simple grid-based approach
        List<Vector3> path = AStarPathfinding(transform.position, target);
        
        if (path != null && path.Count > 0)
        {
            currentPath = path;
            currentPathIndex = 0;
            isPathfinding = false;
            return true;
        }

        // Fallback: try to find a path by going around the nearest obstacle
        Vector3 alternativePath = FindAlternativePath(target);
        if (alternativePath != Vector3.zero)
        {
            currentPath = new List<Vector3> { alternativePath, target };
            currentPathIndex = 0;
            isPathfinding = false;
            return true;
        }

        isPathfinding = false;
        return false;
    }

    private List<Vector3> AStarPathfinding(Vector3 start, Vector3 end)
    {
        // Simple A* implementation using a grid
        Dictionary<Vector3, float> gCost = new Dictionary<Vector3, float>();
        Dictionary<Vector3, float> fCost = new Dictionary<Vector3, float>();
        Dictionary<Vector3, Vector3> cameFrom = new Dictionary<Vector3, Vector3>();
        List<Vector3> openSet = new List<Vector3>();
        HashSet<Vector3> closedSet = new HashSet<Vector3>();

        Vector3 startNode = SnapToGrid(start);
        Vector3 endNode = SnapToGrid(end);

        openSet.Add(startNode);
        gCost[startNode] = 0;
        fCost[startNode] = Vector3.Distance(startNode, endNode);

        int iterations = 0;
        int maxIterations = 500; // Reduced for performance

        while (openSet.Count > 0 && iterations < maxIterations)
        {
            iterations++;

            // Find node with lowest f cost
            Vector3 current = openSet[0];
            foreach (Vector3 node in openSet)
            {
                if (fCost.ContainsKey(node) && fCost[node] < fCost[current])
                {
                    current = node;
                }
            }

            openSet.Remove(current);
            closedSet.Add(current);

            // Check if we reached the goal
            if (Vector3.Distance(current, endNode) < pathfindingNodeSpacing)
            {
                return ReconstructPath(cameFrom, current, start);
            }

            // Check neighbors
            Vector3[] neighbors = GetNeighbors(current);
            foreach (Vector3 neighbor in neighbors)
            {
                if (closedSet.Contains(neighbor) || IsObstacleAt(neighbor))
                    continue;

                float tentativeGCost = gCost[current] + Vector3.Distance(current, neighbor);

                if (!openSet.Contains(neighbor))
                {
                    openSet.Add(neighbor);
                }
                else if (tentativeGCost >= gCost[neighbor])
                {
                    continue;
                }

                cameFrom[neighbor] = current;
                gCost[neighbor] = tentativeGCost;
                fCost[neighbor] = gCost[neighbor] + Vector3.Distance(neighbor, endNode);
            }
        }

        return null; // No path found
    }

    private Vector3 SnapToGrid(Vector3 position)
    {
        return new Vector3(
            Mathf.Round(position.x / pathfindingNodeSpacing) * pathfindingNodeSpacing,
            position.y,
            Mathf.Round(position.z / pathfindingNodeSpacing) * pathfindingNodeSpacing
        );
    }

    private Vector3[] GetNeighbors(Vector3 position)
    {
        List<Vector3> neighbors = new List<Vector3>();
        
        // 8-directional movement
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0) continue;
                
                Vector3 neighbor = position + new Vector3(x * pathfindingNodeSpacing, 0, z * pathfindingNodeSpacing);
                
                // Check if neighbor is within max distance
                if (Vector3.Distance(transform.position, neighbor) <= maxPathDistance)
                {
                    neighbors.Add(neighbor);
                }
            }
        }
        
        return neighbors.ToArray();
    }

    private bool IsObstacleAt(Vector3 position)
    {
        return Physics.CheckSphere(position, obstacleCheckRadius, obstacleLayerMask);
    }

    private List<Vector3> ReconstructPath(Dictionary<Vector3, Vector3> cameFrom, Vector3 current, Vector3 start)
    {
        List<Vector3> path = new List<Vector3>();
        path.Add(current);

        while (cameFrom.ContainsKey(current))
        {
            current = cameFrom[current];
            path.Add(current);
        }

        path.Reverse();
        return path;
    }

    private Vector3 FindAlternativePath(Vector3 target)
    {
        // Try to find a path by going around the nearest obstacle
        Vector3 direction = (target - transform.position).normalized;
        Vector3 perpendicular = new Vector3(-direction.z, 0, direction.x);
        
        // Try both sides
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 alternativeTarget = transform.position + perpendicular * side * 5f;
            
            if (IsDirectPathClear(transform.position, alternativeTarget))
            {
                return alternativeTarget;
            }
        }
        
        return Vector3.zero;
    }

    private void MoveAlongPath(float speed)
    {
        if (currentPath.Count == 0 || currentPathIndex >= currentPath.Count)
        {
            ClearPath();
            return;
        }

        Vector3 target = currentPath[currentPathIndex];
        Vector3 direction = (target - transform.position).normalized;
        
        // Move towards current waypoint
        Vector3 move = direction * speed * Time.deltaTime;
        controller.Move(move);
        
        // Rotate towards current waypoint
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, rotationSpeed * Time.deltaTime);
        }
        
        // Check if we've reached the current waypoint
        if (Vector3.Distance(transform.position, target) < pathfindingNodeSpacing * 0.5f)
        {
            currentPathIndex++;
            
            // Check if we've reached the end of the path
            if (currentPathIndex >= currentPath.Count)
            {
                ClearPath();
            }
        }
    }

    private void ClearPath()
    {
        currentPath.Clear();
        currentPathIndex = 0;
        hasValidPath = false;
        stuckTimer = 0f;
    }

    private void MoveTowardsDirect(Vector3 target, float speed)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(to);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, rotationSpeed * Time.deltaTime);
        }
        Vector3 move = transform.forward * speed * Time.deltaTime;
        controller.Move(move);
    }

    private void EndCaptureIfAny()
    {
        if (treeCapturePoint != null)
        {
            treeCapturePoint.EndCapture(TeamSide.Enemy);
        }
    }

    private void TryBark()
    {
        if (!canBark || barkSources == null || barkSources.Length == 0) return;
        canBark = false;
        var src = barkSources[UnityEngine.Random.Range(0, barkSources.Length)];
        if (src != null) src.Play();
        StartCoroutine(BarkCooldown());
    }

    private IEnumerator BarkCooldown()
    {
        yield return new WaitForSeconds(barkCooldown);
        canBark = true;
    }

    private void OnPlayerBarked(Vector3 playerPos)
    {
        // Count bark only if player is close enough
        if (Vector3.Distance(transform.position, playerPos) <= barkRange + 0.5f)
        {
            barksHeard++;
            if (barksHeard >= barksToScare)
            {
                isRetreating = true;
                scaredUseHome = true;
                intendDespawnAtHome = true;
                // After being scared, prefer home and ignore tree as base
                currentBase = home != null ? home : currentBase;
                if (home != null) homePosition = home.position;
            }
        }
    }

    private void OnEnable()
    {
        PlayerController.OnPlayerBark += OnPlayerBarked;
        TreeCapturePoint.OnTreeCaptured += OnTreeCaptured;
    }

    private void OnDisable()
    {
        PlayerController.OnPlayerBark -= OnPlayerBarked;
        TreeCapturePoint.OnTreeCaptured -= OnTreeCaptured;
    }

    private void OnTreeCaptured(TeamSide team, TreeCapturePoint point)
    {
        // On any capture event, reassess targeting so we can reclaim when player recaptures
        RetargetIfNeeded();
    }

    private void SelectNextTargetTreeOrRoam()
    {
        Transform best = null;
        float bestScore = float.MaxValue;
        TreeCapturePoint bestPoint = null;
        if (allTrees != null)
        {
            foreach (var t in allTrees)
            {
                if (t == null) continue;
                var p = t.GetComponent<TreeCapturePoint>();
                if (p == null) continue;
                // Prefer trees not yet captured by enemy
                if (p.IsCapturedBy(TeamSide.Enemy)) continue;
                float d = (t.position - transform.position).sqrMagnitude;
                if (d < bestScore)
                {
                    bestScore = d;
                    best = t;
                    bestPoint = p;
                }
            }
        }
        if (best != null)
        {
            tree = best;
            treeCapturePoint = bestPoint;
            currentBase = tree;
            isRoaming = false;
        }
        else
        {
            // No capturable trees; start roaming inside tree bounds
            isRoaming = true;
            nextRoamPickTime = 0f;
        }
    }

    private void RetargetIfNeeded()
    {
        // If current target is null or already enemy-owned, or if roaming and a target appears, pick a new one
        bool needNew = false;
        if (treeCapturePoint == null) needNew = true;
        else if (treeCapturePoint.IsCapturedBy(TeamSide.Enemy)) needNew = true;
        else if (isRoaming) needNew = true;
        if (needNew)
        {
            SelectNextTargetTreeOrRoam();
        }
    }

    private void Roam()
    {
        if (Time.time >= nextRoamPickTime || Vector3.Distance(transform.position, roamTarget) <= roamArriveDistance)
        {
            roamTarget = new Vector3(
                Random.Range(roamMinBounds.x, roamMaxBounds.x),
                transform.position.y,
                Random.Range(roamMinBounds.z, roamMaxBounds.z)
            );
            nextRoamPickTime = Time.time + roamRepathTime;
        }
        MoveTowardsWithPathfinding(roamTarget, moveSpeed * 0.8f);
    }

    private void TryMeleeAttack(float distToPlayer)
    {
        if (distToPlayer > attackRange) return;
        if (Time.time < lastAttackTime + attackCooldown) return;
        var ph = player != null ? player.GetComponent<PlayerHealth>() : null;
        if (ph != null)
        {
            ph.TakeDamage(attackDamage);
            lastAttackTime = Time.time;
        }
    }

    private void ApplyGravity()
    {
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
        if (controller.isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!showDebugPath) return;

        // Draw path
        if (currentPath != null && currentPath.Count > 1)
        {
            Gizmos.color = Color.green;
            for (int i = 0; i < currentPath.Count - 1; i++)
            {
                Gizmos.DrawLine(currentPath[i], currentPath[i + 1]);
            }
        }

        // Draw current waypoint
        if (currentPathIndex < currentPath.Count)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(currentPath[currentPathIndex], 0.5f);
        }
    }
}