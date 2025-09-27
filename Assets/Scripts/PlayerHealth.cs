using UnityEngine;
using System;

public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private int currentHealth;
    [Header("Damage Handling")]
    [SerializeField] private float invulnerabilitySeconds = 0.7f;
    private float lastDamageTime = -999f;

    public event Action<int, int> OnHealthChanged; // current, max
    public event Action OnDied;

    private void Awake()
    {
        currentHealth = maxHealth;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void TakeDamage(int amount)
    {
        if (amount <= 0) return;
        if (Time.time < lastDamageTime + invulnerabilitySeconds) return;
        currentHealth = Mathf.Max(0, currentHealth - amount);
        lastDamageTime = Time.time;
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
        if (currentHealth <= 0)
        {
            OnDied?.Invoke();
            Debug.Log("Player died");
        }
    }

    public void Heal(int amount)
    {
        if (amount <= 0) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void SetMaxHealth(int amount, bool fill = true)
    {
        maxHealth = Mathf.Max(1, amount);
        if (fill) currentHealth = maxHealth;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }
}



