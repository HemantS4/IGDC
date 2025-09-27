using UnityEngine;

public class PickupItem : MonoBehaviour
{
    [Header("Type")]
    [SerializeField] private bool isFood = false;
    [SerializeField] private int foodHealAmount = 20; // Deprecated: use FoodPickup on the object

    [Header("Physics")]
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Collider mainCollider;

    [Header("Visual Offset While Held")]
    [SerializeField] private Vector3 localHeldPosition = Vector3.zero;
    [SerializeField] private Vector3 localHeldEulerAngles = Vector3.zero;

    private FoodPickup foodPickupScript; // optional existing script on food prefabs

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (mainCollider == null) mainCollider = GetComponent<Collider>();
        foodPickupScript = GetComponent<FoodPickup>();
    }

    public bool IsFood => isFood;
    public int FoodHealAmount
    {
        get
        {
            if (foodPickupScript != null) return foodPickupScript.GetHealAmount();
            return foodHealAmount;
        }
    }

    public void OnPickedUp(Transform parent)
    {
        // Disable FoodPickup auto-heal if present while being carried
        if (foodPickupScript != null) foodPickupScript.enabled = false;

        if (rb != null)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        if (mainCollider != null)
        {
            mainCollider.enabled = false; // avoid bumping while carried
        }

        transform.SetParent(parent);
        transform.localPosition = localHeldPosition;
        transform.localRotation = Quaternion.Euler(localHeldEulerAngles);
    }

    public void OnDropped(Vector3 impulse)
    {
        transform.SetParent(null);
        if (mainCollider != null) mainCollider.enabled = true;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.AddForce(impulse, ForceMode.VelocityChange);
        }
        // Re-enable FoodPickup trigger behavior when on ground
        if (foodPickupScript != null) foodPickupScript.enabled = true;
    }
}


