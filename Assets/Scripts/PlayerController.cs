using UnityEngine;
using System.Collections;
using System;

public class PlayerController : MonoBehaviour
{
    [Header("Dog Movement Settings")]
    [SerializeField] private float walkSpeed = 4f;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float trotSpeed = 6f; // Medium speed for dog trotting
    [SerializeField] private float jumpForce = 5f; // Reduced for dog-like jumps
    [SerializeField] private float dodgeDistance = 3f; // Shorter dodge for quick side movements
    [SerializeField] private float dodgeDuration = 0.15f; // Faster dodge for dog-like movement
    [SerializeField] private float dodgeCooldown = 0.8f; // Shorter cooldown for more responsive movement
    [SerializeField] private float rotationSpeed = 12f; // Increased for quicker turning like a dog
    [SerializeField] private float rotationSmoothing = 12f; // Higher = snappier facing
    [SerializeField] private float moveSmoothing = 10f; // Higher = snappier speed changes
    [SerializeField] private float headTiltAmount = 15f; // Amount to tilt head when turning
    [SerializeField] private Transform tiltRoot; // Optional: visual root to tilt on vertical jump
    [SerializeField] private float tiltBackAngle = 45f; // Degrees to tilt back on vertical jump
    [SerializeField] private float tiltBackDuration = 0.1f; // Time to reach tilt
    [SerializeField] private float tiltReturnDuration = 0.2f; // Time to return from tilt

    [Header("Ground Check")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundDistance = 0.4f;
    [SerializeField] private LayerMask groundMask;

    [Header("Interaction")]
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private LayerMask interactableMask;
    [SerializeField] private float barkCooldown = 1f;

    [Header("Carry/Pickup")]
    [SerializeField] private Transform carryAnchor; // where items latch
    [SerializeField] private float pickupRadius = 2f;
    [SerializeField] private LayerMask pickupMask;
    [SerializeField] private float eatHoldSeconds = 2f;
    private PickupItem carriedItem;
    private float eatHoldStart = -1f;

    // Private variables
    private CharacterController controller;
    private Vector3 velocity;
    private bool isGrounded;
    private bool wasGrounded = true;
    private bool canDodge = true;
    private bool canBark = true;
    private float gravity = -9.81f * 2; // Increased gravity for better feel
    private Animator animator;
    private AudioSource audioSource;
    // Fired when the player performs a bark. Provides the player's world position
    public static event Action<Vector3> OnPlayerBark;

    // Animation parameter hashes for performance
    private int animIsWalking;
    private int animIsRunning;
    private int animJump;
    private int animDodge;
    private int animBark;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        animator = GetComponent<Animator>();
        audioSource = GetComponent<AudioSource>();

        // Add AudioSource component if it doesn't exist
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }

        // Create ground check if it doesn't exist
        if (groundCheck == null)
        {
            GameObject checkObj = new GameObject("GroundCheck");
            groundCheck = checkObj.transform;
            groundCheck.SetParent(transform);
            groundCheck.localPosition = new Vector3(0, -0.9f, 0); // Adjust based on character height
        }

        // Cache animation parameter hashes if animator exists
        if (animator != null)
        {
            animIsWalking = Animator.StringToHash("IsWalking");
            animIsRunning = Animator.StringToHash("IsRunning");
            animJump = Animator.StringToHash("Jump");
            animDodge = Animator.StringToHash("Dodge");
            animBark = Animator.StringToHash("Bark");
            
            // Dog-specific animation parameters
            animIsTrotting = Animator.StringToHash("IsTrotting");
            animIsSniffing = Animator.StringToHash("IsSniffing");
            animIsPanting = Animator.StringToHash("IsPanting");
        }

        // Default tilt root to this transform if not assigned
        if (tiltRoot == null)
        {
            tiltRoot = transform;
        }
    }

    private void Update()
    {
        HandleGroundCheck();
        HandleMovement();
        HandleJumpAndDodge();
        HandleInteractions();
        HandlePickup();
        ApplyGravity();
    }

    private void HandleGroundCheck()
    {
        // Store previous grounded state and check current
        bool prevGrounded = isGrounded;
        isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);

        // On landing transition
        if (isGrounded && !prevGrounded)
        {
            // Stop any horizontal sliding from air momentum
            velocity.x = 0f;
            velocity.z = 0f;
            // Re-enable control
            isJumping = false;
        }

        // Keep character grounded by clamping small negative vertical velocity
        if (isGrounded && velocity.y < 0f)
        {
            velocity.y = -2f;
        }

        wasGrounded = isGrounded;
    }

    // Animation parameter hashes for dog-specific animations
    private int animIsTrotting;
    private int animIsSniffing;
    private int animIsPanting;
    
    private bool isSniffing = false;
    private bool isPanting = false;
    private float movementTilt = 0f;
    
    private bool isDodging = false;
    private int animIsMoving;
    private int animMoveSpeed;
    
    private void HandleMovement()
    {
        if (isDodging) return; // Skip movement handling during dodge

        float x = Input.GetAxis("Horizontal");
        float z = Input.GetAxis("Vertical");

        // Get camera's forward and right directions (ignoring Y component for flat movement)
        Vector3 cameraForward = Camera.main.transform.forward;
        Vector3 cameraRight = Camera.main.transform.right;
        
        // Zero out Y component to keep movement on the horizontal plane
        cameraForward.y = 0;
        cameraRight.y = 0;
        cameraForward.Normalize();
        cameraRight.Normalize();

        // Create movement direction relative to camera orientation
        Vector3 moveDirection = cameraRight * x + cameraForward * z;
        
        // Skip movement control if jumping (no air control)
        if (!isJumping)
        {
            // Determine movement speed based on input
            bool isRunning = (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            PlayerStamina stamina = GetComponent<PlayerStamina>();
            if (isRunning && stamina != null)
            {
                if (stamina.CanSprint())
                {
                    stamina.ConsumeForSprint(Time.deltaTime);
                }
                else
                {
                    isRunning = false; // out of stamina
                }
            }
            bool isTrotting = moveDirection.magnitude > 0.5f && !isRunning;
            float currentSpeed;
            
            if (isRunning)
            {
                currentSpeed = runSpeed;
                isPanting = true; // Dogs pant when running
            }
            else if (isTrotting)
            {
                currentSpeed = trotSpeed;
                isPanting = false;
            }
            else
            {
                currentSpeed = walkSpeed;
                isPanting = false;
            }
            
            // Sniffing behavior when holding Ctrl
            isSniffing = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (isSniffing)
            {
                // Slow down when sniffing
                currentSpeed *= 0.5f;
            }

            // Smooth movement magnitude for better feel
            Vector3 desiredVelocity = moveDirection * currentSpeed;
            Vector3 horizontalVelocity = new Vector3(velocity.x, 0f, velocity.z);
            horizontalVelocity = Vector3.Lerp(horizontalVelocity, desiredVelocity, 1f - Mathf.Exp(-moveSmoothing * Time.deltaTime));
            velocity.x = horizontalVelocity.x;
            velocity.z = horizontalVelocity.z;
            
            // Dog-like head tilt when turning
            float turnAmount = 0;
            if (moveDirection.magnitude > 0.1f)
            {
                // Calculate the target rotation based on movement direction
                Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
                
                // Calculate turn amount for head tilt
                float angleDiff = Quaternion.Angle(transform.rotation, targetRotation);
                turnAmount = Mathf.Clamp(angleDiff / 180f, 0, 1) * Mathf.Sign(Vector3.Cross(transform.forward, moveDirection).y);
                
                // Smoothly rotate towards the target rotation
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
            }
            
            // Apply head tilt based on turning (would be applied to a head bone in a real implementation)
            movementTilt = Mathf.Lerp(movementTilt, turnAmount * headTiltAmount, Time.deltaTime * 5f);
            
            // Update animation states if animator exists
            if (animator != null)
            {
                bool isMoving = moveDirection.magnitude > 0.1f;
                animator.SetBool(animIsWalking, isMoving && !isRunning && !isTrotting);
                animator.SetBool(animIsRunning, isMoving && isRunning);
                
                // Set dog-specific animation parameters if they exist
                if (animIsTrotting != 0) animator.SetBool(animIsTrotting, isTrotting);
                if (animIsSniffing != 0) animator.SetBool(animIsSniffing, isSniffing);
                if (animIsPanting != 0) animator.SetBool(animIsPanting, isPanting);
                
                // Set general movement parameters
                if (animIsMoving != 0) animator.SetBool(animIsMoving, isMoving);
                if (animMoveSpeed != 0) animator.SetFloat(animMoveSpeed, currentSpeed / runSpeed);
            }
        }
        else
        {
            // In air - no control, but update animations
            if (animator != null)
            {
                animator.SetBool(animIsWalking, false);
                animator.SetBool(animIsRunning, false);
                if (animIsTrotting != 0) animator.SetBool(animIsTrotting, false);
                if (animIsSniffing != 0) animator.SetBool(animIsSniffing, false);
                if (animIsPanting != 0) animator.SetBool(animIsPanting, false);
                if (animIsMoving != 0) animator.SetBool(animIsMoving, true);
            }
        }
    }

    private void HandleJumpAndDodge()
    {
        // Jump when space is pressed and player is grounded
        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (isGrounded)
            {
                // Check if dodge key combo is pressed (Space + direction key)
                bool isDodgeCombo = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || 
                                   Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.D);

                if (isDodgeCombo && canDodge)
                {
                    StartCoroutine(Dodge());
                }
                else
                {
                    Jump();
                }
            }
        }
    }

    private bool isJumping = false; // Track if player is currently in a jump
    private Coroutine tiltCoroutine;

    private void Jump()
    {
        // Always jump in the direction the player is facing
        Vector3 jumpDirection = transform.forward;
        
        // Check if player is moving (using input axes)
        bool isMoving = Mathf.Abs(Input.GetAxis("Horizontal")) > 0.1f || Mathf.Abs(Input.GetAxis("Vertical")) > 0.1f;
        
        if (isMoving)
        {
            // Normal dog-like jump with forward momentum when moving
            velocity = jumpDirection * walkSpeed * 0.5f; // Horizontal momentum
            velocity.y = Mathf.Sqrt(jumpForce * -2f * gravity); // Vertical force
        }
        else
        {
            // Special case for stationary jumps: tilt back and jump vertically
            StartTiltBack();

            // No horizontal momentum
            velocity.x = 0f;
            velocity.z = 0f;
            // Full vertical force straight up
            velocity.y = Mathf.Sqrt(jumpForce * -2f * gravity);
        }
        
        // Set jumping state to true
        isJumping = true;
        
        // Trigger jump animation if animator exists
        if (animator != null)
        {
            animator.SetTrigger(animJump);
        }
    }

    private void StartTiltBack()
    {
        if (tiltCoroutine != null)
        {
            StopCoroutine(tiltCoroutine);
        }
        tiltCoroutine = StartCoroutine(TiltBackRoutine());
    }

    private IEnumerator TiltBackRoutine()
    {
        // Cache start rotation
        Quaternion startRot = tiltRoot.localRotation;
        Quaternion targetRot = Quaternion.Euler(-tiltBackAngle, 0f, 0f) * startRot;

        // Ease to tilt
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.0001f, tiltBackDuration);
            float eased = t * t * (3f - 2f * t); // smoothstep
            tiltRoot.localRotation = Quaternion.Slerp(startRot, targetRot, Mathf.Clamp01(eased));
            yield return null;
        }

        // Return to original
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / Mathf.Max(0.0001f, tiltReturnDuration);
            float eased = t * t * (3f - 2f * t);
            tiltRoot.localRotation = Quaternion.Slerp(targetRot, startRot, Mathf.Clamp01(eased));
            yield return null;
        }

        tiltRoot.localRotation = startRot;
        tiltCoroutine = null;
    }

    private IEnumerator Dodge()
    {
        canDodge = false;
        isDodging = true;

        // Always dodge in the direction the player is currently facing
        Vector3 dodgeDir = transform.forward.normalized;

        // Trigger dodge animation if animator exists
        if (animator != null)
        {
            animator.SetTrigger(animDodge);
        }

        // Perform the dodge movement with smooth interpolation
        float startTime = Time.time;
        Vector3 startPos = transform.position;
        Vector3 targetPos = startPos + dodgeDir * dodgeDistance;
        
        // Add slight vertical component for dog-like pounce
        float pounceHeight = 0.4f; // Slightly reduced height for smoother feel

        while (Time.time < startTime + dodgeDuration)
        {
            float t = (Time.time - startTime) / dodgeDuration;
            
            // Use smoothstep interpolation for more natural acceleration/deceleration
            float smoothT = t * t * (3f - 2f * t); // Smoothstep formula
            
            // Calculate arc motion with smoother interpolation
            float verticalOffset = Mathf.Sin(smoothT * Mathf.PI) * pounceHeight;
            
            // Calculate position directly instead of incremental movement for smoother motion
            Vector3 newPosition = Vector3.Lerp(startPos, targetPos, smoothT);
            newPosition.y = startPos.y + verticalOffset;
            
            // Move to the exact position (smoother than incremental movement)
            Vector3 moveVector = newPosition - transform.position;
            controller.Move(moveVector);
            
            yield return null;
        }
        
        // Ensure we end exactly at the target position
        Vector3 finalMove = targetPos - transform.position;
        finalMove.y = 0; // Don't adjust final height
        controller.Move(finalMove);

        // Cooldown before next dodge
        yield return new WaitForSeconds(dodgeCooldown - dodgeDuration);
        canDodge = true;
        isDodging = false;
    }

    private void HandleInteractions()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            // If carrying food, eat immediately instead of other interactions
            if (carriedItem != null && carriedItem.IsFood)
            {
                PlayerHealth ph = GetComponent<PlayerHealth>();
                if (ph != null) ph.Heal(carriedItem.FoodHealAmount);
                if (carriedItem != null) Destroy(carriedItem.gameObject);
                carriedItem = null;
                eatHoldStart = -1f;
                return;
            }
            // Try to interact with objects first
            if (!TryInteract())
            {
                // If no interaction, bark
                if (canBark && carriedItem == null && !PlayerTreeInteractor.IsCapturingTree)
                {
                    StartCoroutine(Bark());
                }
            }
        }
    }

    private bool TryInteract()
    {
        // Cast a ray forward to detect interactable objects
        RaycastHit hit;
        if (Physics.Raycast(Camera.main.transform.position, Camera.main.transform.forward, out hit, interactionDistance, interactableMask))
        {
            // Check if the object has an interactable component
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();
            if (interactable == null)
            {
                interactable = hit.collider.GetComponentInParent<IInteractable>();
            }
            if (interactable != null)
            {
                interactable.Interact(this);
                return true;
            }
        }

        // Fallback: proximity check in front of the player to catch parent/child collider setups
        Vector3 probeCenter = transform.position + transform.forward * (interactionDistance * 0.5f);
        Collider[] nearby = Physics.OverlapSphere(probeCenter, Mathf.Min(1.5f, interactionDistance), interactableMask);
        float bestDist = float.MaxValue;
        IInteractable best = null;
        foreach (var c in nearby)
        {
            IInteractable candidate = c.GetComponent<IInteractable>();
            if (candidate == null) candidate = c.GetComponentInParent<IInteractable>();
            if (candidate == null) continue;
            float d = Vector3.Distance(transform.position, c.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = candidate;
            }
        }
        if (best != null)
        {
            best.Interact(this);
            return true;
        }

        return false;
    }

    private void HandlePickup()
    {
        // Press F to pick up or drop
        if (Input.GetKeyDown(KeyCode.F))
        {
            if (carriedItem == null)
            {
                TryPickupNearby();
            }
            else
            {
                DropCarried();
            }
        }

        // If carrying non-food item, ignore eat flow
        if (!(carriedItem != null && carriedItem.IsFood))
        {
            // Not carrying food; reset any ongoing eat hold
            if (Input.GetKeyUp(KeyCode.F)) eatHoldStart = -1f;
        }
    }

    private void TryPickupNearby()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, pickupRadius, pickupMask);
        float best = float.MaxValue;
        PickupItem bestItem = null;
        foreach (var h in hits)
        {
            PickupItem p = h.GetComponent<PickupItem>();
            if (p == null) p = h.GetComponentInParent<PickupItem>();
            if (p == null) continue;
            float d = Vector3.Distance(transform.position, p.transform.position);
            if (d < best)
            {
                best = d;
                bestItem = p;
            }
        }
        if (bestItem != null)
        {
            if (carryAnchor == null)
            {
                // Create default anchor if not assigned
                GameObject anchor = new GameObject("CarryAnchor");
                carryAnchor = anchor.transform;
                carryAnchor.SetParent(transform);
                carryAnchor.localPosition = new Vector3(0.5f, 0.9f, 0.6f);
            }
            bestItem.OnPickedUp(carryAnchor);
            carriedItem = bestItem;
        }
    }

    private void DropCarried()
    {
        if (carriedItem == null) return;
        Vector3 impulse = transform.forward * 1.5f + Vector3.up * 0.2f;
        carriedItem.OnDropped(impulse);
        carriedItem = null;
        eatHoldStart = -1f;
    }

    [Header("Dog Behavior")]
    [SerializeField] private AudioSource[] barkSources; // Individual AudioSources set up for spatial audio
    [SerializeField] private float barkPitchVariation = 0.2f; // Random pitch variation for barks
    [SerializeField] private ParticleSystem barkEffect; // Optional particle effect for barking
    [SerializeField] private bool lockOnOnBark = true;
    [SerializeField] private float lockOnMaxDistance = 20f;
    [SerializeField] private LayerMask enemyMask;
    private Transform currentLockTarget;
    
    private IEnumerator Bark()
    {
        canBark = false;

        // Acquire and face target before barking
        if (lockOnOnBark)
        {
            AcquireLockTarget();
        }
        // Stamina cost for bark
        PlayerStamina stamina = GetComponent<PlayerStamina>();
        if (stamina != null && stamina.CanBark())
        {
            stamina.ConsumeForBark();
        }
        if (currentLockTarget != null)
        {
            Vector3 to = currentLockTarget.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.001f)
            {
                Quaternion look = Quaternion.LookRotation(to);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 1f - Mathf.Exp(-rotationSmoothing * Time.deltaTime));
            }
        }

        // Play bark animation with slight forward motion
        if (animator != null)
        {
            animator.SetTrigger(animBark);
        }

        // Add slight forward motion when barking (dogs often lunge slightly when barking)
        controller.Move(transform.forward * 0.3f);
        
        // Play random bark sound with pitch variation if available
        // Play bark via spatial AudioSource(s)
        if (barkSources != null && barkSources.Length > 0)
        {
            AudioSource src = barkSources[UnityEngine.Random.Range(0, barkSources.Length)];
            if (src != null)
            {
                float originalPitch = src.pitch;
                src.pitch = 1f + UnityEngine.Random.Range(-barkPitchVariation, barkPitchVariation);
                src.Play();
                src.pitch = originalPitch;
            }
        }
        
        // Play bark particle effect if available (for visualization)
        if (barkEffect != null)
        {
            barkEffect.Play();
        }

        // Debug message for testing
        Debug.Log("Dog barked!");

        // Notify listeners (e.g., enemy AI) that player barked
        OnPlayerBark?.Invoke(transform.position);

        // Lock was acquired before bark; do not reacquire here

        // Cooldown before next bark
        yield return new WaitForSeconds(barkCooldown);
        canBark = true;
    }

    private void AcquireLockTarget()
    {
        // Find nearest enemy in a cone in front
        Collider[] hits = Physics.OverlapSphere(transform.position, lockOnMaxDistance, enemyMask);
        float bestScore = float.MaxValue;
        Transform best = null;
        foreach (var h in hits)
        {
            Vector3 to = h.transform.position - transform.position;
            float distance = to.magnitude;
            to.y = 0f;
            if (distance < 0.1f) continue;
            float angle = Vector3.Angle(transform.forward, to);
            if (angle > 60f) continue; // front cone

            // Score: prefer closer and more centered
            float score = distance + angle * 0.05f;
            if (score < bestScore)
            {
                bestScore = score;
                best = h.transform;
            }
        }

        currentLockTarget = best;
    }

    private void ApplyGravity()
    {
        // Apply gravity
        velocity.y += gravity * Time.deltaTime;
        controller.Move(velocity * Time.deltaTime);
    }

    // Public method to get player's position (useful for other scripts)
    public Vector3 GetPosition()
    {
        return transform.position;
    }
}

// Interface for interactable objects
public interface IInteractable
{
    void Interact(PlayerController player);
}