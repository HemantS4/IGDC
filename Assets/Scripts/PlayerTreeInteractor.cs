using UnityEngine;

public class PlayerTreeInteractor : MonoBehaviour
{
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private LayerMask treeMask;
    public static bool IsCapturingTree { get; private set; }

    private TreeCapturePoint current;

    private void Update()
    {
        // Find nearest tree in radius
        TreeCapturePoint nearest = FindNearestTree();

        bool holding = Input.GetKey(KeyCode.E);
        if (!holding)
        {
            if (current != null)
            {
                current.EndCapture(TeamSide.Player);
            }
            current = null;
            IsCapturingTree = false;
            return;
        }

        if (nearest == null)
        {
            if (current != null) current.EndCapture(TeamSide.Player);
            current = null;
            IsCapturingTree = false;
            return;
        }

        if (current != nearest)
        {
            if (current != null) current.EndCapture(TeamSide.Player);
            current = nearest;
            current.BeginCapture(TeamSide.Player);
        }

        // Tick progress
        current.TickCapture(TeamSide.Player, Time.deltaTime);
        IsCapturingTree = true;
    }

    private TreeCapturePoint FindNearestTree()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, interactRadius, treeMask);
        float best = float.MaxValue;
        TreeCapturePoint bestPoint = null;
        foreach (var h in hits)
        {
            TreeCapturePoint p = h.GetComponentInParent<TreeCapturePoint>();
            if (p == null) p = h.GetComponent<TreeCapturePoint>();
            if (p == null) continue;
            float d = (h.transform.position - transform.position).sqrMagnitude;
            if (d < best)
            {
                best = d;
                bestPoint = p;
            }
        }
        return bestPoint;
    }
}



