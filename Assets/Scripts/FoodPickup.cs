using UnityEngine;

public class FoodPickup : MonoBehaviour
{
    [SerializeField] private int healAmount = 20;
    [SerializeField] private AudioSource pickupSource; // spatial audio on the food object

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        PlayerHealth health = other.GetComponent<PlayerHealth>();
        if (health != null)
        {
            health.Heal(healAmount);
        }
        if (pickupSource != null)
        {
            pickupSource.Play();
            Destroy(gameObject, Mathf.Max(0.05f, pickupSource.clip != null ? pickupSource.clip.length : 0.2f));
        }
        else
        {
            Destroy(gameObject);
        }
    }
    public int GetHealAmount()
    {
        return healAmount;
    }
}



