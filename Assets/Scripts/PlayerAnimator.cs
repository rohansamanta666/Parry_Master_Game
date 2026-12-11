using UnityEngine;

// Picks the player's sprite each frame from what the gameplay scripts are already doing.
// It only changes the picture: movement, damage, hitboxes, cooldowns and projectiles stay in
// PlayerController, PlayerWeapon and PlayerCombat.
// Mirroring left/right is still done by PlayerController (it flips the Visual object), so every frame is drawn facing right.
//
// One-off actions start only from events that fire when the action really happens (an accepted swing,
// a parry that landed, a heart restored, a Shadow Ball launched, a heart lost), so a refused key press
// never plays an animation. The newest action wins; defeat overrides everything.
[RequireComponent(typeof(PlayerController), typeof(PlayerWeapon), typeof(PlayerCombat))]
public class PlayerAnimator : MonoBehaviour
{
    private enum Action { None, Swing, Guard, ParrySuccess, Heal, Cast, Hurt }

    [Header("Renderers")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [Tooltip("Effect layer behind the body: dash trail, heal glow.")]
    [SerializeField] private SpriteRenderer fxBack;
    [Tooltip("Effect layer in front of the body: parry spark, cast flare.")]
    [SerializeField] private SpriteRenderer fxFront;

    [Header("Poses (all drawn facing right, same canvas and foot line)")]
    [SerializeField] private Sprite idle;
    [SerializeField] private Sprite[] run = new Sprite[4];
    [SerializeField] private Sprite jump;
    [SerializeField] private Sprite fall;
    [SerializeField] private Sprite swingStrike;
    [SerializeField] private Sprite swingRecover;
    [SerializeField] private Sprite guard;
    [SerializeField] private Sprite parrySuccess;
    [SerializeField] private Sprite dash;
    [SerializeField] private Sprite heal;
    [SerializeField] private Sprite cast;
    [SerializeField] private Sprite hurt;
    [SerializeField] private Sprite defeat;

    [Header("Effects (same canvas)")]
    [SerializeField] private Sprite dashTrail;
    [SerializeField] private Sprite parrySpark;
    [SerializeField] private Sprite healGlow;
    [SerializeField] private Sprite castFlare;

    [Header("Timing")]
    [Tooltip("Distance the player runs per run frame, so the feet keep pace with the ground.")]
    [SerializeField] private float runStride = 0.6f;
    [Tooltip("Below this horizontal speed (units/s) the player counts as standing still.")]
    [SerializeField] private float runSpeedThreshold = 0.5f;
    [Tooltip("Off the ground this long (or clearly rising) before the jump/fall poses show, so settling onto " +
             "the floor at the start of the fight does not flash the fall pose.")]
    [SerializeField] private float minAirTime = 0.1f;
    [Tooltip("Flinch after losing a heart (matches the red hurt tint).")]
    [SerializeField] private float hurtPoseTime = 0.25f;
    [Tooltip("Pose and spark after a parry lands.")]
    [SerializeField] private float parryPoseTime = 0.2f;
    [Tooltip("Pose and green glow after a heart is restored.")]
    [SerializeField] private float healPoseTime = 0.35f;
    [Tooltip("Pose and flare after a Shadow Ball launches.")]
    [SerializeField] private float castPoseTime = 0.25f;

    public Sprite CurrentSprite => bodyRenderer.sprite;
    public Sprite CurrentFrontFx => fxFront.enabled ? fxFront.sprite : null;
    public Sprite CurrentBackFx => fxBack.enabled ? fxBack.sprite : null;

    private PlayerController controller;
    private PlayerWeapon weapon;
    private PlayerCombat combat;
    private Rigidbody2D body;
    private float runDistance;     // distance run on the ground; picks the run frame
    private float lastX;
    private float airTime;         // seconds since the player was last on the ground
    private bool wasParrying;
    private Action action;         // the newest one-off action still playing
    private float actionTime;      // seconds since it started

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        weapon = GetComponent<PlayerWeapon>();
        combat = GetComponent<PlayerCombat>();
        body = GetComponent<Rigidbody2D>();
        lastX = body.position.x;
        fxBack.enabled = false;
        fxFront.enabled = false;
    }

    private void OnEnable()
    {
        weapon.Swung += OnSwung;                         // accepted swings only
        combat.Parried += OnParried;                     // a parry that actually stopped an attack
        combat.Healed += OnHealed;                       // a heart actually restored
        combat.ShadowBallCast += OnCast;                 // a ball actually launched
        combat.Hurt += OnHurt;                           // a heart actually lost
    }

    private void OnDisable()
    {
        weapon.Swung -= OnSwung;
        combat.Parried -= OnParried;
        combat.Healed -= OnHealed;
        combat.ShadowBallCast -= OnCast;
        combat.Hurt -= OnHurt;
    }

    private void OnSwung(SwingResult result) => Play(Action.Swing);
    private void OnParried() => Play(Action.ParrySuccess);
    private void OnHealed() => Play(Action.Heal);
    private void OnCast() => Play(Action.Cast);
    private void OnHurt() => Play(Action.Hurt);

    private void Play(Action newAction)
    {
        action = newAction;
        actionTime = 0f;
    }

    private void LateUpdate()
    {
        // Physics moves the body at its own fixed rate, so some frames move it twice and some not at all:
        // read the speed from the Rigidbody, and count the distance actually covered for the run frames.
        float step = Mathf.Abs(body.position.x - lastX);
        lastX = body.position.x;
        airTime = controller.IsGrounded ? 0f : airTime + Time.deltaTime;

        // The guard starts when the parry window really opens (J accepted), and lasts exactly as long.
        if (combat.IsParrying && !wasParrying) Play(Action.Guard);
        wasParrying = combat.IsParrying;
        if (!IsActionPlaying()) action = Action.None;

        bodyRenderer.sprite = PickSprite(step);
        UpdateEffects();
        actionTime += Time.deltaTime;
    }

    private bool IsActionPlaying()
    {
        switch (action)
        {
            case Action.Swing: return actionTime < weapon.SwingCooldown; // recovery ends when K is ready again
            case Action.Guard: return combat.IsParrying;
            case Action.ParrySuccess: return actionTime < parryPoseTime;
            case Action.Heal: return actionTime < healPoseTime;
            case Action.Cast: return actionTime < castPoseTime;
            case Action.Hurt: return actionTime < hurtPoseTime;
            default: return false;
        }
    }

    private Sprite PickSprite(float step)
    {
        if (combat.IsDead)
            return defeat;

        switch (action)
        {
            // The hit already resolved on the accepted K press: strike while the swing arc shows, then recover.
            case Action.Swing: return weapon.IsSwingArcShowing ? swingStrike : swingRecover;
            case Action.Guard: return guard;
            case Action.ParrySuccess: return parrySuccess;
            case Action.Heal: return heal;
            case Action.Cast: return cast;
            case Action.Hurt: return hurt;
        }

        if (controller.IsDashing)
            return dash;

        // In the air: rising or falling.
        Vector2 velocity = body.linearVelocity;
        bool clearlyRising = velocity.y > 1f; // a jump or a knockback, not settling onto the floor
        if (!controller.IsGrounded && (clearlyRising || airTime >= minAirTime))
            return velocity.y > 0f ? jump : fall;

        // Running on the ground: the frame follows the distance covered.
        if (Mathf.Abs(velocity.x) > runSpeedThreshold)
        {
            runDistance += step;
            return run[Mathf.FloorToInt(runDistance / runStride) % run.Length];
        }

        runDistance = 0f; // the next run starts on its first frame
        return idle;
    }

    private void UpdateEffects()
    {
        bool dead = combat.IsDead;
        Sprite back = null, front = null;
        if (!dead && controller.IsDashing) back = dashTrail;          // only while the dash is really active
        else if (!dead && action == Action.Heal) back = healGlow;
        if (!dead && action == Action.ParrySuccess) front = parrySpark;
        else if (!dead && action == Action.Cast) front = castFlare;

        fxBack.enabled = back != null;
        fxBack.sprite = back;
        fxFront.enabled = front != null;
        fxFront.sprite = front;
    }
}
