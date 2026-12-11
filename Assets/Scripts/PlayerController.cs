using UnityEngine;
using UnityEngine.InputSystem;

// Moves the player: run, jump and the shadow dash.
// Input is read every frame in Update, then applied to the Rigidbody2D in FixedUpdate,
// which runs in step with the physics simulation.
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;

    [Header("Jump")]
    [SerializeField] private float jumpSpeed = 17f;
    [Tooltip("Letting go of Space while rising multiplies upward speed by this, so a quick tap gives a short hop.")]
    [SerializeField, Range(0f, 1f)] private float jumpCutMultiplier = 0.5f;
    [SerializeField] private float maxFallSpeed = 22f;

    [Header("Shadow Dash (Left Shift)")]
    [SerializeField] private float dashSpeed = 20f;
    [Tooltip("Length of the dash in seconds. The player is protected from attacks for this whole time.")]
    [SerializeField] private float dashDuration = 0.2f;
    [Tooltip("Time from the start of one dash until the next dash is allowed.")]
    [SerializeField] private float dashCooldown = 0.6f;

    [Header("Visuals")]
    [Tooltip("Child object holding the sprites. It is mirrored on X so the player faces where it moves.")]
    [SerializeField] private Transform visual;

    private Rigidbody2D body;
    private ContactFilter2D groundFilter;

    private float moveInput;   // -1 = left, 0 = none, +1 = right
    private bool jumpPressed;  // set in Update, consumed in FixedUpdate
    private bool jumpReleased;

    private float dashTimeLeft;
    private float dashCooldownLeft;
    private int dashDirection = 1;
    private float controlLockLeft; // after a knockback, input is ignored for a moment

    public bool IsGrounded { get; private set; }
    public bool IsDashing => dashTimeLeft > 0f;
    public int Facing { get; private set; } = 1; // +1 = right, -1 = left

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();

        // We are grounded when touching a surface whose normal points roughly up.
        // Walls (normal sideways) and ceilings (normal down) do not count.
        groundFilter = new ContactFilter2D();
        groundFilter.SetNormalAngle(45f, 135f);
    }

    private void Update()
    {
        ReadInput();

        if (moveInput != 0f && !IsDashing)
            SetFacing(moveInput > 0f ? 1 : -1);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        dashCooldownLeft -= dt;
        controlLockLeft -= dt;
        IsGrounded = body.IsTouching(groundFilter);

        if (IsDashing)
        {
            // Straight horizontal line, no gravity, ignores move input.
            body.linearVelocity = new Vector2(dashDirection * dashSpeed, 0f);
            dashTimeLeft -= dt;
        }
        else if (controlLockLeft <= 0f)
        {
            ApplyMoveAndJump();
        }

        jumpPressed = false;
        jumpReleased = false;
    }

    private void ApplyMoveAndJump()
    {
        Vector2 velocity = body.linearVelocity;
        velocity.x = moveInput * moveSpeed; // instant, snappy horizontal control

        if (jumpPressed && IsGrounded)
            velocity.y = jumpSpeed;

        if (jumpReleased && velocity.y > 0f)
            velocity.y *= jumpCutMultiplier;

        velocity.y = Mathf.Max(velocity.y, -maxFallSpeed);
        body.linearVelocity = velocity;
    }

    // Dash toward the held direction, or the facing direction if no direction is held.
    public void TryStartDash()
    {
        if (!enabled || IsDashing || dashCooldownLeft > 0f)
            return;

        dashDirection = moveInput != 0f ? (moveInput > 0f ? 1 : -1) : Facing;
        SetFacing(dashDirection);
        dashTimeLeft = dashDuration;
        dashCooldownLeft = dashCooldown;
    }

    // Called by PlayerCombat when a hit lands: cancels any dash and pushes the player away.
    public void ApplyKnockback(Vector2 velocity, float lockTime)
    {
        dashTimeLeft = 0f;
        controlLockLeft = lockTime;
        body.linearVelocity = velocity;
    }

    // Stops all player control (used when the fight ends). Gravity still applies.
    public void Freeze()
    {
        dashTimeLeft = 0f;
        body.linearVelocity = new Vector2(0f, Mathf.Min(body.linearVelocity.y, 0f));
        enabled = false;
    }

    // +1 = face right, -1 = face left. Normally driven by movement input; public so tests can turn the player.
    public void SetFacing(int direction)
    {
        Facing = direction;
        visual.localScale = new Vector3(Facing, 1f, 1f);
    }

    private void ReadInput()
    {
        Keyboard keyboard = Keyboard.current;
        moveInput = 0f;
        if (keyboard == null)
            return; // no keyboard connected

        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveInput -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveInput += 1f;

        // Flags stay set until the next FixedUpdate, so a press is never missed
        // even when several frames render between physics steps.
        if (keyboard.spaceKey.wasPressedThisFrame) jumpPressed = true;
        if (keyboard.spaceKey.wasReleasedThisFrame) jumpReleased = true;

        if (keyboard.leftShiftKey.wasPressedThisFrame) TryStartDash();
    }
}
