using UnityEngine;
using System.Collections;

public class PeopleNPC : MonoBehaviour, IInteractable
{
    [Header("Movement Path")]
    [SerializeField] private Transform[] waypoints;
    [SerializeField] private float moveSpeed = 2.2f;
    [SerializeField] private float rotationSpeed = 6f;
    [SerializeField] private float waypointTolerance = 0.3f;
    [SerializeField] private bool loop = true;

    [Header("Pathfinding")]
    [SerializeField] private float pathfindingNodeSpacing = 1f;
    [SerializeField] private float maxPathDistance = 50f;
    [SerializeField] private float obstacleCheckRadius = 0.5f;
    [SerializeField] private LayerMask obstacleLayerMask = -1;
    [SerializeField] private float repathInterval = 0.5f;
    [SerializeField] private float stuckThreshold = 0.05f;
    [SerializeField] private float stuckTime = 2.5f;
    [SerializeField] private bool showDebugPath = false;

    [Header("Interaction & Outcomes")]
    [SerializeField] private Renderer personRenderer;
    [SerializeField] private Material normalMaterial;
    [SerializeField] private Material goodMaterial;
    [SerializeField] private Material badMaterial;
    // Removed heal amount control from here; food comes from FoodPickup or direct heal not used
    [SerializeField] private int damageAmount = 10;
    [SerializeField] private GameObject foodPickupPrefab; // optional: drop food prefab instead of direct heal
    [SerializeField] private float dropFoodChance = 0.5f; // base chance to drop food
    [SerializeField] private float baseBadChance = 0.45f; // base chance to hurt the player
    [SerializeField] private float runAwayChance = 0.05f; // small chance to run away on interaction
    [SerializeField] private float barkBadChanceBonus = 0.2f; // extra hurt chance if barked >= 4
    [SerializeField] private float preActionDelay = 2f; // show material before action

    [Header("Bark Reaction")]
    [SerializeField] private float runChanceOnBark = 0.2f;
    [SerializeField] private float runSpeedMultiplier = 2f;
    [SerializeField] private float runDuration = 2.5f;

    [Header("Home & Despawn")]
    [SerializeField] private Transform home; // optional: set in inspector or by tag
    [SerializeField] private string homeTag = "Home";
    [SerializeField] private float despawnDistance = 0.6f;

    private int currentIndex = 0;
    private bool interacted = false;
    private bool isRunningFromBark = false;
    private float runUntilTime = 0f;
    private int timesBarkedAt = 0;
    private bool goingHomeToDespawn = false;
    private Vector3 spawnPosition;

    // Pathfinding state
    private System.Collections.Generic.List<Vector3> currentPath = new System.Collections.Generic.List<Vector3>();
    private int currentPathIndex = 0;
    private float lastRepathTime = 0f;
    private Vector3 lastPosition;
    private float stuckTimer = 0f;
    private bool hasValidPath = false;

    private void Awake()
    {
        if (personRenderer == null)
        {
            personRenderer = GetComponentInChildren<Renderer>();
        }
        ApplyMaterial(normalMaterial);
        if (home == null)
        {
            GameObject homeObj = GameObject.FindGameObjectWithTag(homeTag);
            if (homeObj != null) home = homeObj.transform;
        }
        spawnPosition = transform.position;
        lastPosition = transform.position;
    }

    private void OnEnable()
    {
        PlayerController.OnPlayerBark += OnPlayerBark;
    }

    private void OnDisable()
    {
        PlayerController.OnPlayerBark -= OnPlayerBark;
    }

    private void Update()
    {
        // Stuck detection
        if (Vector3.Distance(transform.position, lastPosition) < stuckThreshold)
        {
            stuckTimer += Time.deltaTime;
        }
        else
        {
            stuckTimer = 0f;
        }
        lastPosition = transform.position;

        Patrol();
    }

    private void Patrol()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        // Continue patrolling even after interaction; 'interacted' only blocks re-interaction

        float speed = moveSpeed;
        if (isRunningFromBark && Time.time < runUntilTime)
        {
            speed *= runSpeedMultiplier;
        }
        else
        {
            isRunningFromBark = false;
        }

        // If we're going home to despawn, override target
        if (goingHomeToDespawn && home != null)
        {
            MoveTowardsWithPathfinding(home.position, speed);
            if (Vector3.Distance(transform.position, home.position) <= despawnDistance)
            {
                Destroy(gameObject);
            }
            return;
        }

        Transform target = waypoints[currentIndex];
        MoveTowardsWithPathfinding(target.position, speed);

        // Check if we've reached the current waypoint
        if (Vector3.Distance(transform.position, target.position) <= waypointTolerance)
        {
            currentIndex++;
            if (currentIndex >= waypoints.Length)
            {
                currentIndex = loop ? 0 : waypoints.Length - 1;
            }
        }
    }

    public void Interact(PlayerController player)
    {
        if (interacted) return;
        interacted = true;
        StartCoroutine(ResolveInteraction(player));
    }

    private IEnumerator ResolveInteraction(PlayerController player)
    {
        // Build probabilities (normalize from fields)
        float hurtChance = baseBadChance + (timesBarkedAt >= 4 ? barkBadChanceBonus : 0f);
        float foodChance = dropFoodChance;
        float runChance = runAwayChance;
        float total = Mathf.Max(0.0001f, hurtChance + foodChance + runChance);
        float r = UnityEngine.Random.value * total;

        // Determine outcome
        if (r < runChance)
        {
            // Run away outcome (no pre material)
            isRunningFromBark = true;
            runUntilTime = Time.time + runDuration;
            yield break;
        }
        r -= runChance;

        bool willHurt = r < hurtChance;
        if (willHurt)
        {
            ApplyMaterial(badMaterial);
            yield return new WaitForSeconds(preActionDelay);
            PlayerHealth health = player.GetComponent<PlayerHealth>();
            if (health != null) health.TakeDamage(damageAmount);
            ApplyMaterial(normalMaterial);
            // After interaction, go home and despawn
            if (home != null)
            {
                goingHomeToDespawn = true;
            }
            yield break;
        }

        // Drop food outcome (or direct heal fallback)
        ApplyMaterial(goodMaterial);
        yield return new WaitForSeconds(preActionDelay);
        if (foodPickupPrefab != null)
        {
            Vector3 spawnPos = transform.position + transform.forward * 0.6f;
            Instantiate(foodPickupPrefab, spawnPos, Quaternion.identity);
        }
        else
        {
            // No direct heal fallback anymore to avoid duplicate control; ensure prefab is assigned
        }
        ApplyMaterial(normalMaterial);
        // After interaction, go home and despawn
        if (home != null)
        {
            goingHomeToDespawn = true;
        }
        yield break;
    }

    private void OnPlayerBark(Vector3 playerPos)
    {
        // If the player barked near us, increment bark count and possibly run
        float distance = Vector3.Distance(transform.position, playerPos);
        if (distance <= 8f)
        {
            timesBarkedAt++;
            if (!interacted && UnityEngine.Random.value < runChanceOnBark)
            {
                isRunningFromBark = true;
                runUntilTime = Time.time + runDuration;
            }
        }
    }

    private void ApplyMaterial(Material mat)
    {
        if (personRenderer != null && mat != null)
        {
            personRenderer.material = mat;
        }
    }

    private void MoveTowardsWithPathfinding(Vector3 target, float speed)
    {
        // Rate-limit repathing
        if (Time.time - lastRepathTime < repathInterval && hasValidPath)
        {
            if (currentPath.Count > 0 && currentPathIndex < currentPath.Count)
            {
                MoveAlongPath(speed);
                return;
            }
        }

        lastRepathTime = Time.time;

        // Direct path first
        if (IsDirectPathClear(transform.position, target))
        {
            currentPath.Clear();
            currentPath.Add(target);
            currentPathIndex = 0;
            hasValidPath = true;
            MoveAlongPath(speed);
            return;
        }

        // A* around obstacles
        var path = AStarPathfinding(transform.position, target);
        if (path != null && path.Count > 0)
        {
            currentPath = path;
            currentPathIndex = 0;
            hasValidPath = true;
            MoveAlongPath(speed);
            return;
        }

        // No route: go back to spawn and stop
        hasValidPath = false;
        GoBackToSpawn(speed);
    }

    private void MoveTowardsDirect(Vector3 target, float speed)
    {
        Vector3 to = target - transform.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(flat);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, rotationSpeed * Time.deltaTime);
        }
        transform.position += transform.forward * speed * Time.deltaTime;
    }

    private void MoveAlongPath(float speed)
    {
        if (currentPath.Count == 0 || currentPathIndex >= currentPath.Count)
        {
            ClearPath();
            return;
        }

        Vector3 waypoint = currentPath[currentPathIndex];
        Vector3 dir = (waypoint - transform.position).normalized;
        transform.position += dir * speed * Time.deltaTime;

        Vector3 to = waypoint - transform.position;
        Vector3 flat = new Vector3(to.x, 0f, to.z);
        if (flat.sqrMagnitude > 0.001f)
        {
            Quaternion look = Quaternion.LookRotation(flat);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, rotationSpeed * Time.deltaTime);
        }

        if (Vector3.Distance(transform.position, waypoint) < pathfindingNodeSpacing * 0.5f)
        {
            currentPathIndex++;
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

    private bool IsDirectPathClear(Vector3 start, Vector3 end)
    {
        Vector3 dir = (end - start).normalized;
        float dist = Vector3.Distance(start, end);
        RaycastHit hit;
        if (Physics.SphereCast(start, obstacleCheckRadius, dir, out hit, dist, obstacleLayerMask))
        {
            return false;
        }
        return true;
    }

    private System.Collections.Generic.List<Vector3> AStarPathfinding(Vector3 start, Vector3 end)
    {
        var gCost = new System.Collections.Generic.Dictionary<Vector3, float>();
        var fCost = new System.Collections.Generic.Dictionary<Vector3, float>();
        var cameFrom = new System.Collections.Generic.Dictionary<Vector3, Vector3>();
        var open = new System.Collections.Generic.List<Vector3>();
        var closed = new System.Collections.Generic.HashSet<Vector3>();

        Vector3 startNode = SnapToGrid(start);
        Vector3 endNode = SnapToGrid(end);

        open.Add(startNode);
        gCost[startNode] = 0f;
        fCost[startNode] = Vector3.Distance(startNode, endNode);

        int iterations = 0;
        int maxIterations = 500;
        while (open.Count > 0 && iterations < maxIterations)
        {
            iterations++;
            Vector3 current = open[0];
            for (int i = 0; i < open.Count; i++)
            {
                Vector3 n = open[i];
                if (fCost.ContainsKey(n) && fCost[n] < fCost[current]) current = n;
            }

            open.Remove(current);
            closed.Add(current);

            if (Vector3.Distance(current, endNode) < pathfindingNodeSpacing)
            {
                return ReconstructPath(cameFrom, current, start);
            }

            foreach (var neighbor in GetNeighbors(current))
            {
                if (closed.Contains(neighbor) || IsObstacleAt(neighbor)) continue;

                float tentativeG = gCost[current] + Vector3.Distance(current, neighbor);
                if (!open.Contains(neighbor)) open.Add(neighbor);
                else if (tentativeG >= gCost[neighbor]) continue;

                cameFrom[neighbor] = current;
                gCost[neighbor] = tentativeG;
                fCost[neighbor] = tentativeG + Vector3.Distance(neighbor, endNode);
            }
        }

        return null;
    }

    private Vector3 SnapToGrid(Vector3 p)
    {
        return new Vector3(
            Mathf.Round(p.x / pathfindingNodeSpacing) * pathfindingNodeSpacing,
            p.y,
            Mathf.Round(p.z / pathfindingNodeSpacing) * pathfindingNodeSpacing
        );
    }

    private System.Collections.Generic.IEnumerable<Vector3> GetNeighbors(Vector3 p)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0) continue;
                Vector3 n = p + new Vector3(x * pathfindingNodeSpacing, 0f, z * pathfindingNodeSpacing);
                if (Vector3.Distance(transform.position, n) <= maxPathDistance) yield return n;
            }
        }
    }

    private bool IsObstacleAt(Vector3 p)
    {
        return Physics.CheckSphere(p, obstacleCheckRadius, obstacleLayerMask);
    }

    private System.Collections.Generic.List<Vector3> ReconstructPath(System.Collections.Generic.Dictionary<Vector3, Vector3> cameFrom, Vector3 current, Vector3 start)
    {
        var path = new System.Collections.Generic.List<Vector3>();
        path.Add(current);
        while (cameFrom.ContainsKey(current))
        {
            current = cameFrom[current];
            path.Add(current);
        }
        path.Reverse();
        return path;
    }

    private void GoBackToSpawn(float speed)
    {
        // Simple direct move to spawn; stop when close
        MoveTowardsDirect(spawnPosition, speed);
        if (Vector3.Distance(transform.position, spawnPosition) < 0.6f)
        {
            ClearPath();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!showDebugPath) return;
        if (currentPath != null && currentPath.Count > 1)
        {
            Gizmos.color = Color.green;
            for (int i = 0; i < currentPath.Count - 1; i++)
            {
                Gizmos.DrawLine(currentPath[i], currentPath[i + 1]);
            }
        }
        if (currentPathIndex < currentPath.Count)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(currentPath[currentPathIndex], 0.4f);
        }
    }
}


