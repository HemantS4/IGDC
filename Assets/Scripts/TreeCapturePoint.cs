using UnityEngine;

public enum TeamSide
{
    None = 0,
    Player = 1,
    Enemy = 2
}

public class TreeCapturePoint : MonoBehaviour
{
    [Header("Capture Settings")]
    [SerializeField] private float captureTimeSeconds = 3f;
    [SerializeField] private bool resetOnInterrupt = true;

    [Header("Visuals")]
    [SerializeField] private Renderer treeRenderer;
    [SerializeField] private Material neutralMaterial;
    [SerializeField] private Material playerCapturedMaterial; // e.g., gold
    [SerializeField] private Material enemyCapturedMaterial;  // e.g., red

    [Header("Audio")]
    [SerializeField] private AudioSource playerCaptureSource; // looped, spatial
    [SerializeField] private AudioSource enemyCaptureSource;  // looped, spatial

    private float captureProgress = 0f; // 0 to 1
    private TeamSide currentCapturer = TeamSide.None;
    private bool isCaptured = false;
    private TeamSide capturedBy = TeamSide.None;

    public static event System.Action<TeamSide, TreeCapturePoint> OnTreeCaptured; // team, point

    // Expose capture state for AI decisions
    public bool IsCaptured => isCaptured;
    public TeamSide CapturedBy => capturedBy;
    public bool IsCapturedBy(TeamSide team) { return isCaptured && capturedBy == team; }

    private void Awake()
    {
        // Configure sources if assigned
        if (playerCaptureSource != null) { playerCaptureSource.loop = true; playerCaptureSource.playOnAwake = false; }
        if (enemyCaptureSource != null) { enemyCaptureSource.loop = true; enemyCaptureSource.playOnAwake = false; }
        if (treeRenderer == null)
        {
            treeRenderer = GetComponentInChildren<Renderer>();
        }
        ApplyMaterial(neutralMaterial);
    }

    private void Update()
    {
        // No UI billboard needed for now
    }

    public void BeginCapture(TeamSide team)
    {
        // Allow recapture: if already captured by the other team, reset to neutral and allow capture
        if (isCaptured && capturedBy != team)
        {
            isCaptured = false;
            capturedBy = TeamSide.None;
            captureProgress = 0f;
            ApplyMaterial(neutralMaterial);
        }
        else if (isCaptured && capturedBy == team)
        {
            // Already owned by this team; nothing to do
            return;
        }

        if (currentCapturer != team)
        {
            // Switch capturer
            currentCapturer = team;
            if (resetOnInterrupt) captureProgress = 0f;
            PlayLoopForTeam(team);
        }
    }

    public void EndCapture(TeamSide team)
    {
        if (currentCapturer == team)
        {
            currentCapturer = TeamSide.None;
            StopLoopIfPlaying(team);
        }
    }

    public void TickCapture(TeamSide team, float deltaTime)
    {
        if (isCaptured)
        {
            // If someone tries to take over while owned by the other team, ignore until BeginCapture resets it
            return;
        }
        if (currentCapturer != team) return;

        float rate = captureTimeSeconds <= 0.01f ? 1f : (1f / captureTimeSeconds);
        captureProgress = Mathf.Clamp01(captureProgress + rate * deltaTime);
        // No UI bars now

        if (captureProgress >= 1f)
        {
            CompleteCapture(team);
        }
    }

    private void CompleteCapture(TeamSide team)
    {
        isCaptured = true;
        capturedBy = team;
        currentCapturer = TeamSide.None;
        StopAllLoops();
        ApplyMaterial(team == TeamSide.Player ? playerCapturedMaterial : enemyCapturedMaterial);
        // Hook for gameplay: e.g., notify a manager
        Debug.Log($"Tree captured by {team}");
        OnTreeCaptured?.Invoke(team, this);
    }

    private void ApplyMaterial(Material mat)
    {
        if (treeRenderer == null || mat == null) return;
        treeRenderer.material = mat;
    }

    private void PlayLoopForTeam(TeamSide team)
    {
        if (team == TeamSide.Player)
        {
            if (enemyCaptureSource != null && enemyCaptureSource.isPlaying) enemyCaptureSource.Stop();
            if (playerCaptureSource != null) playerCaptureSource.Play();
        }
        else
        {
            if (playerCaptureSource != null && playerCaptureSource.isPlaying) playerCaptureSource.Stop();
            if (enemyCaptureSource != null) enemyCaptureSource.Play();
        }
    }

    private void StopLoopIfPlaying(TeamSide team)
    {
        if (team == TeamSide.Player)
        {
            if (playerCaptureSource != null) playerCaptureSource.Stop();
        }
        else
        {
            if (enemyCaptureSource != null) enemyCaptureSource.Stop();
        }
    }

    private void StopAllLoops()
    {
        if (playerCaptureSource != null) playerCaptureSource.Stop();
        if (enemyCaptureSource != null) enemyCaptureSource.Stop();
    }
}



