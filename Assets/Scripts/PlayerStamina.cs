using UnityEngine;
using System;

public class PlayerStamina : MonoBehaviour
{
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float regenPerSecond = 12f;
    [SerializeField] private float sprintDrainPerSecond = 20f;
    [SerializeField] private float barkCost = 8f;

    public float CurrentStamina { get; private set; }
    public event Action<float, float> OnStaminaChanged; // current, max

    private void Awake()
    {
        CurrentStamina = maxStamina;
        OnStaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    private void Update()
    {
        Regenerate(Time.deltaTime);
    }

    public bool CanSprint() => CurrentStamina > 1f;
    public bool CanBark() => CurrentStamina >= barkCost;

    public void ConsumeForSprint(float deltaTime)
    {
        float before = CurrentStamina;
        CurrentStamina = Mathf.Max(0f, CurrentStamina - sprintDrainPerSecond * deltaTime);
        if (CurrentStamina != before) OnStaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    public void ConsumeForBark()
    {
        float before = CurrentStamina;
        CurrentStamina = Mathf.Max(0f, CurrentStamina - barkCost);
        if (CurrentStamina != before) OnStaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    public void Regenerate(float deltaTime)
    {
        float before = CurrentStamina;
        CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + regenPerSecond * deltaTime);
        if (CurrentStamina != before) OnStaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }

    public void Refill()
    {
        CurrentStamina = maxStamina;
        OnStaminaChanged?.Invoke(CurrentStamina, maxStamina);
    }
}



