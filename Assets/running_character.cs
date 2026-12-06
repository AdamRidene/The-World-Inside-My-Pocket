using UnityEngine;

public class running_character : MonoBehaviour
{
    [Header("Movement & Jump")]
    public float moveSpeed = 5f;
    public float jumpForce = 12f;
    public float coyoteTime = 0.1f;
    public float jumpBufferTime = 0.12f;

    [Header("Ground Detection")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.15f;
    public LayerMask groundLayer;

    [Header("Going Down Frame Sync (2 Falling + 1 Ground)")]
    public string goingDownStateName = "going_down"; // Must match the Animator state name
    public int totalGoingDownFrames = 4;             // 4 frames (0:00 to 0:04 at 12fps)
    public int landingFrameIndex = 2;                // 3rd sprite (0-based index 2)

    private Rigidbody2D rb;
    private Animator animator;
    private SpriteRenderer spriteRenderer;

    private float moveInput;
    private float coyoteTimer;
    private float jumpBufferTimer;
    private bool isGrounded;
    private bool wasGrounded;
    private bool isJumpAnticipating;
    private bool isLanding;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        // 1. Ground check & coyote timer
        wasGrounded = isGrounded;
        if (groundCheck != null)
        {
            isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
        }

        coyoteTimer = isGrounded ? coyoteTime : Mathf.Max(0f, coyoteTimer - Time.deltaTime);

        // 2. Horizontal movement & sprite flip
        moveInput = Input.GetAxisRaw("Horizontal");

        if (moveInput > 0)
            spriteRenderer.flipX = false;
        else if (moveInput < 0)
            spriteRenderer.flipX = true;

        // 3. Start Jump animation (upward velocity is applied by Animation Event)
        bool jumpPressed = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow);
        jumpBufferTimer = jumpPressed ? jumpBufferTime : Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);

        if (jumpBufferTimer > 0f && coyoteTimer > 0f && !isJumpAnticipating)
        {
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            isJumpAnticipating = true;
            isLanding = false;
            animator.speed = 1f;
            animator.SetBool("isLanding", false);
            animator.SetTrigger("jump");
        }

        // 4. Snap directly to the touchdown frame the moment feet hit the ground (including apex landings)
        if (!wasGrounded && isGrounded && rb.linearVelocity.y <= 1.5f)
        {
            StartLandingFrame();
        }
        // 5. Fallback so the character never gets stuck in landing if the final event is missed
        else if (isLanding)
        {
            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.IsName(goingDownStateName) && stateInfo.normalizedTime >= 0.99f)
            {
                OnLandingFinished();
            }
        }
        // 5b. Grounded safety net: recover if Animator stayed in jump_animation after an apex ledge landing
        else if (isGrounded && !isJumpAnticipating && rb.linearVelocity.y <= 0.1f)
        {
            animator.speed = 1f;
            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            if (stateInfo.IsName("jump_animation") && stateInfo.normalizedTime > 0.15f)
            {
                StartLandingFrame();
            }
        }

        // 6. Reset jump anticipation if the player walks off a ledge before takeoff
        bool isFalling = !isGrounded && rb.linearVelocity.y < -0.1f && coyoteTimer <= 0f;
        if (isFalling)
        {
            isJumpAnticipating = false;
        }

        // 7. Update Animator parameters
        animator.SetBool("isRunning", moveInput != 0 && isGrounded && !isLanding);
        animator.SetBool("isFalling", isFalling);
        animator.SetBool("isLanding", isLanding);
    }

    void FixedUpdate()
    {
        rb.linearVelocity = new Vector2(moveInput * moveSpeed, rb.linearVelocity.y);
    }

    // --- ANIMATION EVENTS ---

    // Add to the exact takeoff frame of your Jump clip
    public void TriggerJumpForce()
    {
        isJumpAnticipating = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
    }

    // Add to frame 0:01 (2nd falling sprite) of your going_down clip
    public void HoldFallFrame()
    {
        if (!isGrounded)
        {
            animator.speed = 0f;
        }
    }

    // Add to frame 0:03 (copied end keyframe) of your going_down clip
    public void OnLandingFinished()
    {
        isLanding = false;
        animator.speed = 1f;
        animator.SetBool("isLanding", false);
    }

    private void StartLandingFrame()
    {
        isLanding = true;
        isJumpAnticipating = false;
        animator.speed = 1f;
        animator.SetBool("isFalling", false);
        animator.SetBool("isLanding", true);

        float normalizedTime = Mathf.Clamp01((float)landingFrameIndex / totalGoingDownFrames);
        animator.Play(goingDownStateName, 0, normalizedTime);
    }

    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
    }
}
