using UnityEngine;

public class PlayerStaminaCaptureListener : MonoBehaviour
{
    private PlayerStamina stamina;

    private void Awake()
    {
        stamina = GetComponent<PlayerStamina>();
    }

    private void OnEnable()
    {
        TreeCapturePoint.OnTreeCaptured += OnTreeCaptured;
    }

    private void OnDisable()
    {
        TreeCapturePoint.OnTreeCaptured -= OnTreeCaptured;
    }

    private void OnTreeCaptured(TeamSide team, TreeCapturePoint point)
    {
        if (stamina == null) return;
        if (team == TeamSide.Player)
        {
            stamina.Refill();
        }
    }
}





