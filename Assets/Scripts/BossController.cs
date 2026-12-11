using System.Collections.Generic;
using UnityEngine;

public enum BossState { Idle, Windup, Attack, Recover, Dead }
public enum BossMove { Slash, Lunge, Volley, Slam }

[System.Serializable]
public class MoveTimings
{
    [Tooltip("Telegraph time: the tell is shown, no hitbox yet.")]
    public float windup;
    [Tooltip("How long the sword hitbox is live.")]
    public float active;
    [Tooltip("Pause after the attack before the boss can act again.")]
    public float recovery;

    public MoveTimings(float windup, float active, float recovery)
    {
        this.windup = windup;
        this.active = active;
        this.recovery = recovery;
    }
}

// The boss "brain": a small state machine.
//   Idle (walk toward the player) -> (pick a move by distance) -> Windup (tell) -> Attack (hitbox live) -> Recover -> Idle
// A successful player parry interrupts the attack and sends the boss into a longer Recover.
// The boss only walks in Idle, so windups, attacks, recoveries, staggers and rear openings are never cut short.
public class BossController : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 60;

    [Header("Target")]
    [SerializeField] private PlayerCombat player;
    [SerializeField] private Collider2D playerCollider;

    [Header("Choosing a move (by horizontal distance to the player)")]
    [Tooltip("The boss stands still this long when the fight starts, then begins pursuing and attacking.")]
    [SerializeField] private float startDelay = 1.2f;
    [Tooltip("Random wait (min, max) in Idle between attacks. The boss walks toward the player during it.")]
    [SerializeField] private Vector2 idleTimeRange = new Vector2(0.4f, 0.9f);
    [Tooltip("Close range: at or under this distance the boss slashes. The slash hitbox reaches 3.3 from the boss's centre (see Slash Reach).")]
    [SerializeField] private float slashRange = 3f;
    [Tooltip("Mid range is from Slash Range up to this; further is 'very far'. The lunge reaches about 9 (see Lunge Reach).")]
    [SerializeField] private float lungeRange = 8f;
    [Tooltip("After a lunge starts, wait this long before the next lunge. Between lunges the boss walks.")]
    [SerializeField] private float lungeCooldown = 3f;

    [Header("Backstep (variety when the player stays close)")]
    [Tooltip("After this many quick slashes in a row, the boss may step back to mid range when its recovery ends.")]
    [SerializeField, Min(1)] private int slashesBeforeBackstep = 2;
    [Tooltip("Chance (0..1) of a backstep once the slash streak is reached. Rolled once per recovery.")]
    [SerializeField, Range(0f, 1f)] private float backstepChance = 0.5f;
    [Tooltip("How far the boss steps back. From the walk stop distance (2.2) this ends at about 3.8: mid range.")]
    [SerializeField] private float backstepDistance = 1.6f;
    [SerializeField] private float backstepSpeed = 6f;

    [Header("Walking (only in Idle, between attacks)")]
    [SerializeField] private float walkSpeed = 3f;
    [Tooltip("The boss stops walking at this distance. Body contact starts at 1.6 (body 1.2 + player 0.4 half-widths). " +
             "A 4-unit shadow dash started at 2.4 or closer ends clear of the body, so this leaves room to dash through.")]
    [SerializeField] private float closeStopDistance = 2.2f;

    [Header("Quick Slash (close range, short tell)")]
    [SerializeField] private MoveTimings slash = new MoveTimings(0.35f, 0.12f, 0.45f);
    [Tooltip("Hitbox centre relative to the boss's feet. X is toward the facing direction.")]
    [SerializeField] private Vector2 slashHitboxOffset = new Vector2(1.9f, 1.5f);
    [SerializeField] private Vector2 slashHitboxSize = new Vector2(2.8f, 2.6f);

    [Header("Forward Lunge (long tell, travels across the arena)")]
    [SerializeField] private MoveTimings lunge = new MoveTimings(0.8f, 0.35f, 0.6f);
    [SerializeField] private float lungeSpeed = 18f;
    [SerializeField] private Vector2 lungeHitboxOffset = new Vector2(1.3f, 1.5f);
    [SerializeField] private Vector2 lungeHitboxSize = new Vector2(2.8f, 3f);

    [Header("Fireball Volley (ranged, glowing orb tell). Here 'active' = time between shots")]
    [SerializeField] private MoveTimings volley = new MoveTimings(0.9f, 0.45f, 0.8f);
    [Tooltip("Shots per volley: random between x and y (inclusive).")]
    [SerializeField] private Vector2Int volleyShotCount = new Vector2Int(3, 4);
    [SerializeField] private Fireball fireballPrefab;
    [Tooltip("Glowing orb in front of the boss. Grows during the tell; fireballs spawn from it.")]
    [SerializeField] private SpriteRenderer castOrb;

    [Header("Sword Slam (mid range: overhead strike that sends a shockwave along the floor)")]
    [Tooltip("windup = sword raised overhead (raise, then pause); active = the strike; recovery = after the strike.")]
    [SerializeField] private MoveTimings slam = new MoveTimings(0.85f, 0.15f, 0.7f);
    [Tooltip("After a slam starts, wait this long before the next slam (separate from the lunge cooldown).")]
    [SerializeField] private float slamCooldown = 6f;
    [Tooltip("Shockwave speed along the floor.")]
    [SerializeField] private float waveSpeed = 9f;
    [Tooltip("Shockwave height above the floor: both its hitbox and its tallest spike. The player's jump clears it.")]
    [SerializeField] private float waveHeight = 1f;
    [Tooltip("Shockwave width (hitbox and art).")]
    [SerializeField] private float waveWidth = 1.2f;
    [Tooltip("Where the sword hits the floor, in front of the boss's centre. The wave starts here.")]
    [SerializeField] private float slamImpactOffset = 1.8f;
    [SerializeField] private ShockWave shockWavePrefab;

    [Header("When parried")]
    [Tooltip("Recover time after the player parries. Longer than a normal recovery.")]
    [SerializeField] private float parriedStagger = 0.7f;

    [Header("Rear opening (player shadow-dashes through the boss)")]
    [Tooltip("How long the boss's back stays open after the player shadow-dashes through it from the front. " +
             "The timer starts when the dash ends. The boss keeps its facing until it runs out, then turns.")]
    [SerializeField] private float rearWindowDuration = 0.65f;

    [Header("Body contact")]
    [Tooltip("Trigger collider on the boss's body. Touching it costs the player 1 heart (not during a shadow dash).")]
    [SerializeField] private Collider2D bodyCollider;

    [Header("Arena limits for the boss's centre")]
    [SerializeField] private float minX = -8.2f;
    [SerializeField] private float maxX = 8.2f;

    [Header("Visuals")]
    [Tooltip("The body box. Squashed and stretched by the lunge crouch and the slam, which also changes the hurtbox; " +
             "the artwork is not a child of it, so the pixel art is never distorted (BossAnimator draws those poses).")]
    [SerializeField] private Transform bodyPart;
    [Tooltip("Invisible box the size of the hurtbox (its bounds are the Hurtbox). Always clear: hits show the " +
             "Hit Spark instead, and the rear opening has no marker (the boss keeping its back turned is the cue).")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [Tooltip("Small amber spark shown for a moment where each hit lands.")]
    [SerializeField] private HitSpark hitSpark;
    [Tooltip("The boss artwork. BossAnimator picks its frame each frame; greyed out on death.")]
    [SerializeField] private SpriteRenderer artRenderer;
    [SerializeField] private SpriteRenderer visorRenderer;
    [SerializeField] private Color slashTellColor = new Color(1f, 0.95f, 0.3f);  // yellow visor = quick slash
    [SerializeField] private Color lungeTellColor = new Color(1f, 0.15f, 0.1f);  // red visor = lunge
    [SerializeField] private Color volleyTellColor = new Color(0.75f, 0.4f, 1f); // violet visor = volley
    [SerializeField] private Color slamTellColor = new Color(0.45f, 0.95f, 1f);  // cyan visor = sword slam
    [SerializeField] private Color deadColor = new Color(0.25f, 0.25f, 0.28f);

    public BossState State { get; private set; }
    public BossMove CurrentMove { get; private set; }
    public int Health { get; private set; }
    public int MaxHealth => maxHealth;
    public bool IsDead => State == BossState.Dead;
    public Color SlashTellColor => slashTellColor;
    public Color TellColor(BossMove move) =>
        move == BossMove.Slash ? slashTellColor : move == BossMove.Lunge ? lungeTellColor :
        move == BossMove.Volley ? volleyTellColor : slamTellColor;
    public float StateTimeLeft => Mathf.Max(0f, stateTimeLeft); // seconds left in the current state (for BossAnimator)
    public event System.Action FireballFired; // once per fireball actually spawned (BossAnimator plays a release pose)
    public MoveTimings SlashTimings => slash;
    public MoveTimings LungeTimings => lunge;
    public MoveTimings VolleyTimings => volley;
    public MoveTimings SlamTimings => slam;
    public float SlamCooldownLeft => Mathf.Max(0f, slamCooldownLeft);
    public float WaveSpeed => waveSpeed;
    public float WaveHeight => waveHeight;
    public float WaveWidth => waveWidth;
    public Bounds Hurtbox => bodyRenderer.bounds; // where reflected fireballs hit
    // When false the boss stands still in Idle until StartMove is called (used by tests; handy for practising one move).
    public bool AutoAttack { get; set; } = true;

    // Pursuit and range, read-only for the HUD/tests. Reach = how far from the boss's centre each sword move can hit.
    public float SlashRange => slashRange;
    public float LungeRange => lungeRange;
    public float CloseStopDistance => closeStopDistance;
    public float WalkSpeed => walkSpeed;
    public float SlashReach => slashHitboxOffset.x + slashHitboxSize.x * 0.5f;
    public float LungeReach => lungeSpeed * lunge.active + lungeHitboxOffset.x + lungeHitboxSize.x * 0.5f;
    public float LungeCooldownLeft => Mathf.Max(0f, lungeCooldownLeft);
    public bool IsVolleyLocked => volleyLocked;
    public bool IsWalking { get; private set; }
    public bool IsBackstepping => backstepping;
    public int SlashStreak => slashStreak;
    // The live sword hitbox (slash or lunge Attack state). Drawn as a Scene-view gizmo, never in the Game view.
    public bool IsSwordHitboxLive { get; private set; }
    public Bounds SwordHitbox { get; private set; }
    public float DistanceToPlayer => Mathf.Abs(player.transform.position.x - transform.position.x);

    public int Facing => facing;
    public bool IsRearWindowOpen => rearWindowLeft > 0f;
    public float RearWindowLeft => Mathf.Max(0f, rearWindowLeft);
    public float RearWindowDuration => rearWindowDuration;
    public bool IsInFront(float x) => (x - transform.position.x) * facing > 0f;
    public bool IsBehind(float x) => (x - transform.position.x) * facing < 0f;
    // A negative distance between the two colliders means they overlap.
    public bool PlayerOverlapsBody => bodyCollider.Distance(playerCollider).isOverlapped;

    private PlayerController playerMovement;
    private bool contactHitThisTouch; // one heart per touch: reset only when the player separates
    private float rearWindowLeft;
    private bool trackingDash;        // the player is mid-dash and we are watching it
    private bool dashStartedInFront;  // ...and it started in front of the boss, at body height

    private float startDelayLeft;     // the boss neither walks nor attacks until this runs out
    private float lungeCooldownLeft;  // 0 = a lunge is ready
    private float slamCooldownLeft;   // 0 = a slam is ready
    private int slamDirection;        // the facing the boss committed to when the slam's windup began
    private readonly List<ShockWave> shockWaves = new List<ShockWave>(); // cleared when the fight ends
    private bool volleyLocked;        // set by a volley; cleared by reaching mid range or by lunging
    private int slashStreak;          // quick slashes in a row (any other move resets it)
    private bool backstepPlanned;     // rolled when a slash recovery ends; used at the next Idle
    private bool backstepping;
    private float backstepLeft;       // distance still to step back
    private float backstepLastDistance;

    private float stateTimeLeft;
    private int facing = -1;         // -1 = facing left, +1 = facing right
    private int attackDirection = -1; // facing when the current attack started; a lunge or slash keeps it
    private bool attackConnected;     // each attack can hit the player at most once
    private int shotsLeft;            // fireballs still to fire in the current volley
    private readonly List<Fireball> fireballs = new List<Fireball>(); // so they can be cleared when the fight ends

    private Vector3 bodyRestPosition, bodyRestScale;
    private Color visorRestColor;

    private void Awake()
    {
        playerMovement = player.GetComponent<PlayerController>();
        Health = maxHealth;
        bodyRestPosition = bodyPart.localPosition;
        bodyRestScale = bodyPart.localScale;
        visorRestColor = visorRenderer.color;
        castOrb.enabled = false;
        startDelayLeft = startDelay;
        EnterIdle(startDelay);

        if (shockWavePrefab == null)
            Debug.LogError("Boss: 'Shock Wave Prefab' is empty, so Sword Slam cannot spawn its wave. " +
                           "Drag Assets/Prefabs/ShockWave.prefab onto it in the Inspector and save the scene.", this);
    }

    private void Update()
    {
        UpdateArtColor();

        if (IsDead)
            return;

        TrackDashCrossing();
        CheckBodyContact();
        UpdateRearWindow();

        stateTimeLeft -= Time.deltaTime;
        startDelayLeft -= Time.deltaTime;
        lungeCooldownLeft -= Time.deltaTime;
        slamCooldownLeft -= Time.deltaTime;
        IsWalking = false;

        switch (State)
        {
            case BossState.Idle:
                UpdateIdle();
                break;

            case BossState.Windup:
                if (CurrentMove == BossMove.Volley) GrowCastOrb();
                if (CurrentMove == BossMove.Slam) StretchForSlam();
                if (stateTimeLeft <= 0f) EnterAttack();
                break;

            case BossState.Attack when CurrentMove == BossMove.Volley:
                UpdateVolley();
                break;

            case BossState.Attack when CurrentMove == BossMove.Slam:
                // The damage is all in the shockwave (spawned on impact); the sword itself has no hitbox here.
                if (stateTimeLeft <= 0f) EnterRecover(slam.recovery);
                break;

            case BossState.Attack:
                // The lunge stops when its sword hits the player, so the body does not
                // carry on into them and add a second (contact) hit from the same attack.
                if (CurrentMove == BossMove.Lunge && !attackConnected) MoveForward(lungeSpeed);
                CheckSwordHit();
                if (State == BossState.Attack && stateTimeLeft <= 0f) EnterRecover(Timings(CurrentMove).recovery);
                break;

            case BossState.Recover:
                if (stateTimeLeft <= 0f)
                {
                    // Two quick slashes in a row (the player keeps standing close): sometimes step back afterwards.
                    backstepPlanned = CurrentMove == BossMove.Slash && slashStreak >= slashesBeforeBackstep &&
                                      Random.value < backstepChance;
                    EnterIdle(Random.Range(idleTimeRange.x, idleTimeRange.y));
                }
                break;
        }
    }

    // Touching the boss's body costs 1 heart. A continuous overlap costs one heart in total;
    // the player has to separate before another touch can hurt again.
    // A shadow dash passes through safely. If the dash ends while still inside the body,
    // the next frame is no longer a dash, so the touch costs a heart then (once).
    private void CheckBodyContact()
    {
        if (!PlayerOverlapsBody)
        {
            contactHitThisTouch = false; // separated: the next touch counts again
            return;
        }

        if (contactHitThisTouch || playerMovement.IsDashing)
            return;

        contactHitThisTouch = true;
        player.TakeContactHit(transform.position.x);
    }

    // Opens the rear window when the player shadow-dashes through the boss's body:
    // the dash must start in front of the boss at body height and finish behind it, clear of the body.
    // Walking or jumping past the boss, dashing over its head, or a dash that ends inside the body
    // does not count.
    private void TrackDashCrossing()
    {
        bool dashing = playerMovement.IsDashing;
        Bounds playerBounds = playerCollider.bounds;

        if (dashing && !trackingDash) // a dash just started
        {
            trackingDash = true;
            bool atBodyHeight = playerBounds.min.y < Hurtbox.max.y && playerBounds.max.y > Hurtbox.min.y;
            dashStartedInFront = atBodyHeight && IsInFront(playerBounds.center.x);
        }
        else if (!dashing && trackingDash) // the dash just finished
        {
            trackingDash = false;
            if (dashStartedInFront && IsBehind(playerBounds.center.x) && !PlayerOverlapsBody)
                rearWindowLeft = rearWindowDuration; // the timer starts now, when the dash ends
        }
    }

    private void UpdateRearWindow()
    {
        if (!IsRearWindowOpen)
            return;

        // Rear hits never touch this timer; only time closes the window.
        rearWindowLeft -= Time.deltaTime;
        if (!IsRearWindowOpen)
            TurnToPlayer(); // window over: the boss turns around to face the player
    }

    private void UpdateArtColor()
    {
        artRenderer.color = IsDead ? deadColor : Color.white;
    }

    // Between attacks: walk toward the player, and attack once the idle wait is over and a move fits the distance.
    private void UpdateIdle()
    {
        // Standing still: tests/practice mode, the fight's opening pause, the rear opening
        // (the punish window is never cut short) and while the player is mid-dash (a crossing is judged
        // against the boss's facing when the dash began).
        if (!AutoAttack || startDelayLeft > 0f || IsRearWindowOpen || playerMovement.IsDashing)
        {
            backstepping = false; // a punish window or a dash cancels a backstep (and one that was planned)
            backstepPlanned = false;
            return;
        }

        float distance = DistanceToPlayer;
        if (backstepping)
        {
            UpdateBackstep();
            return;
        }
        if (backstepPlanned)
        {
            backstepPlanned = false;
            bool followUpReady = lungeCooldownLeft <= 0f || slamCooldownLeft <= 0f;
            if (distance <= slashRange && followUpReady)
            {
                StartBackstep(distance);
                return;
            }
        }

        if (distance <= lungeRange)
            volleyLocked = false; // the boss has closed in to mid range: volleys are allowed again

        if (stateTimeLeft <= 0f)
        {
            BossMove? move = ChooseMove(distance);
            if (move.HasValue)
            {
                StartMove(move.Value);
                return;
            }
        }

        WalkTowardPlayer(distance);
    }

    // The whole decision, from the horizontal distance to the player. Null means "keep walking".
    //   close (<= slashRange):       slash
    //   mid   (<= lungeRange):       lunge if it is off cooldown, else sword slam if off cooldown, otherwise walk in
    //   very far:                    volley, unless one was just cast; then lunge if ready, otherwise walk
    // Public so tests can check the choice for any distance.
    public BossMove? ChooseMove(float distance)
    {
        if (distance <= slashRange)
            return BossMove.Slash;

        bool lungeReady = lungeCooldownLeft <= 0f;
        bool slamReady = slamCooldownLeft <= 0f;
        if (distance <= lungeRange)
        {
            if (lungeReady) return BossMove.Lunge;
            if (slamReady) return BossMove.Slam; // the occasional slam fills the gap between lunges
            return null;
        }

        if (!volleyLocked)
            return BossMove.Volley;
        return lungeReady ? BossMove.Lunge : (BossMove?)null;
    }

    private void StartBackstep(float distance)
    {
        FacePlayer();
        backstepping = true;
        backstepLeft = backstepDistance;
        backstepLastDistance = distance;
        slashStreak = 0;
    }

    // Steps straight back, still facing the player. Ends after backstepDistance, at a wall, or as soon as the
    // player closes in (follows); then the normal choice runs at once: lunge/slam at mid range, slash if still close.
    private void UpdateBackstep()
    {
        float step = Mathf.Min(backstepSpeed * Time.deltaTime, backstepLeft);
        Vector3 position = transform.position;
        float x = Mathf.Clamp(position.x - facing * step, minX, maxX);
        bool blocked = Mathf.Abs(x - position.x) < step - 0.0001f;
        IsWalking = x != position.x;
        position.x = x;
        transform.position = position;
        backstepLeft -= step;

        float distance = DistanceToPlayer;
        bool followed = distance < backstepLastDistance;
        backstepLastDistance = distance;
        if (backstepLeft <= 0f || blocked || followed)
        {
            backstepping = false;
            stateTimeLeft = 0f; // choose the next move right away
        }
    }

    // Walks toward the player but stops at closeStopDistance (just outside body contact). Stays in the arena.
    private void WalkTowardPlayer(float distance)
    {
        if (distance <= closeStopDistance)
            return;

        FacePlayer();
        float step = Mathf.Min(walkSpeed * Time.deltaTime, distance - closeStopDistance);
        Vector3 position = transform.position;
        position.x = Mathf.Clamp(position.x + facing * step, minX, maxX);
        IsWalking = position.x != transform.position.x;
        transform.position = position;
    }

    // Starts a move's windup and shows its tell. Public so tests can force a specific move
    // (and, for a volley, a specific number of shots).
    public void StartMove(BossMove move, int volleyShots = 0)
    {
        FacePlayer();
        CurrentMove = move;
        slashStreak = move == BossMove.Slash ? slashStreak + 1 : 0;
        backstepping = false;
        State = BossState.Windup;
        stateTimeLeft = Timings(move).windup;

        if (move == BossMove.Lunge)
        {
            lungeCooldownLeft = lungeCooldown;
            volleyLocked = false; // the lunge closed the gap: a volley is allowed again
        }
        else if (move == BossMove.Volley)
        {
            volleyLocked = true;  // no second volley until the boss reaches mid range or lunges
        }
        else if (move == BossMove.Slam)
        {
            slamCooldownLeft = slamCooldown;
            slamDirection = facing; // the wave goes this way, even if the boss is turned during the windup
        }

        if (move == BossMove.Slash)
        {
            // Tell: yellow visor, and BossAnimator shows the sword raised behind the head.
            visorRenderer.color = slashTellColor;
        }
        else if (move == BossMove.Volley)
        {
            // Tell: violet visor and a glowing orb that grows in front of the boss.
            visorRenderer.color = volleyTellColor;
            castOrb.enabled = true;
            shotsLeft = volleyShots > 0 ? volleyShots : Random.Range(volleyShotCount.x, volleyShotCount.y + 1);
        }
        else if (move == BossMove.Slam)
        {
            // Tell: cyan visor; BossAnimator raises the sword overhead and holds it there; the body box stretches up.
            visorRenderer.color = slamTellColor;
        }
        else
        {
            // Tell: red visor; BossAnimator shows the low crouch with the sword drawn back; the body box crouches too.
            visorRenderer.color = lungeTellColor;
            bodyPart.localPosition = bodyRestPosition + new Vector3(0.3f, -0.3f, 0f);
            bodyPart.localScale = new Vector3(bodyRestScale.x, bodyRestScale.y - 0.6f, 1f);
        }
        // Every sword pose is drawn into BossAnimator's frames, which tint the sword with the visor's tell colour.
    }

    private void EnterAttack()
    {
        State = BossState.Attack;
        stateTimeLeft = Timings(CurrentMove).active;
        attackConnected = false;
        attackDirection = facing; // the attack keeps this direction even if the boss turns mid-attack

        bodyPart.localPosition = bodyRestPosition;
        bodyPart.localScale = bodyRestScale;

        if (CurrentMove == BossMove.Volley)
        {
            stateTimeLeft = 0f; // first shot fires straight away
            return;
        }

        if (CurrentMove == BossMove.Slam)
        {
            // Strike (BossAnimator shows the sword hitting the floor on this same frame): body box squashed,
            // one shockwave from the impact point.
            bodyPart.localScale = new Vector3(bodyRestScale.x + 0.2f, bodyRestScale.y - 0.4f, 1f);
            bodyPart.localPosition = bodyRestPosition + new Vector3(0f, -0.2f, 0f);
            SpawnShockWave();
            return;
        }

        IsSwordHitboxLive = true; // slash or lunge: the hitbox is live for the whole Attack state
        GetHitbox(CurrentMove, out Vector2 center, out Vector2 size);
        SwordHitbox = new Bounds(center, size);
    }

    // Fires one fireball every 'volley.active' seconds until the volley is empty.
    private void UpdateVolley()
    {
        if (stateTimeLeft > 0f)
            return;

        FireFireball();
        shotsLeft--;
        if (shotsLeft > 0)
            stateTimeLeft = volley.active;
        else
            EnterRecover(volley.recovery);
    }

    private void FireFireball()
    {
        Vector2 from = castOrb.transform.position;
        Vector2 aimAt = playerCollider.bounds.center; // aimed at where the player is right now
        Fireball fireball = Instantiate(fireballPrefab, from, Quaternion.identity);
        fireball.Launch(this, player, playerCollider, aimAt - from);

        fireballs.RemoveAll(f => f == null); // forget fireballs that were already destroyed
        fireballs.Add(fireball);
        FireballFired?.Invoke();
    }

    // Slam windup: the body box stretches up during the first 40%, then holds (the pause before the strike).
    // BossAnimator uses the same 40% split for its raise and hold poses.
    public const float SlamRaiseFraction = 0.4f;
    private void StretchForSlam()
    {
        float raise = Mathf.Clamp01((1f - stateTimeLeft / slam.windup) / SlamRaiseFraction);
        bodyPart.localScale = new Vector3(bodyRestScale.x, bodyRestScale.y + 0.3f * raise, 1f);
        bodyPart.localPosition = bodyRestPosition + new Vector3(0f, 0.15f * raise, 0f);
    }

    private void SpawnShockWave()
    {
        if (shockWavePrefab == null)
            return; // already reported in Awake; the slam still plays out, just without a wave

        Vector2 impact = new Vector2(transform.position.x + slamDirection * slamImpactOffset, transform.position.y);
        ShockWave wave = Instantiate(shockWavePrefab, impact, Quaternion.identity);
        wave.Launch(player, playerCollider, slamDirection, waveSpeed, waveWidth, waveHeight);

        shockWaves.RemoveAll(w => w == null);
        shockWaves.Add(wave);
    }

    private void GrowCastOrb()
    {
        float progress = 1f - Mathf.Clamp01(stateTimeLeft / volley.windup);
        castOrb.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 0.8f, progress);
    }

    private void CheckSwordHit()
    {
        GetHitbox(CurrentMove, out Vector2 center, out Vector2 size);
        SwordHitbox = new Bounds(center, size); // follows the boss during a lunge

        if (attackConnected)
            return;

        Bounds hitbox = new Bounds(center, new Vector3(size.x, size.y, 1f));
        if (!hitbox.Intersects(playerCollider.bounds))
            return;

        HitResult result = player.ResolveSwordHit(this);
        if (result == HitResult.Taken)
            attackConnected = true;
        // Parried: TakeParryDamage has already cancelled this attack.
        // Dodged: keep checking. If the dash ends while still inside a live hitbox, the hit lands.
    }

    // Sword parry: interruptAttack = true (cancels the attack, longer recovery).
    // Reflected fireball, rear hit, Shadow Ball: interruptAttack = false (just damage, the boss keeps going).
    // hitFrom is where the hit came from (the player, the fireball...): the spark appears where it meets the body.
    public void TakeDamage(int damage, bool interruptAttack, Vector2 hitFrom)
    {
        if (IsDead)
            return;

        Health = Mathf.Max(0, Health - damage);
        hitSpark.Show(ImpactPoint(hitFrom));

        if (Health == 0)
            Die();
        else if (interruptAttack)
            EnterRecover(parriedStagger);
    }

    // Without a source (used by tests): the spark appears in the middle of the body.
    public void TakeDamage(int damage, bool interruptAttack) => TakeDamage(damage, interruptAttack, Hurtbox.center);

    // The point on the body box nearest to the hit, nudged a little inside so the spark overlaps the boss.
    private Vector2 ImpactPoint(Vector2 hitFrom)
    {
        Bounds body = Hurtbox;
        Vector2 edge = body.ClosestPoint(new Vector3(hitFrom.x, hitFrom.y, body.center.z));
        return Vector2.MoveTowards(edge, body.center, 0.2f);
    }

    // Stops the boss where it is and removes its fireballs (used when the fight ends).
    public void Halt()
    {
        rearWindowLeft = 0f;
        backstepping = false;
        UpdateArtColor();
        ResetPose();
        foreach (Fireball fireball in fireballs)
            if (fireball != null)
                Destroy(fireball.gameObject);
        fireballs.Clear();
        foreach (ShockWave wave in shockWaves)
            if (wave != null)
                Destroy(wave.gameObject);
        shockWaves.Clear();
        enabled = false;
    }

    private void Die()
    {
        State = BossState.Dead;
        ResetPose();
        visorRenderer.color = deadColor;
    }

    private void EnterRecover(float duration)
    {
        State = BossState.Recover;
        stateTimeLeft = duration;
        ResetPose();
    }

    private void EnterIdle(float duration)
    {
        State = BossState.Idle;
        stateTimeLeft = duration;
    }

    private void ResetPose()
    {
        IsSwordHitboxLive = false;
        castOrb.enabled = false;
        bodyPart.localPosition = bodyRestPosition;
        bodyPart.localScale = bodyRestScale;
        visorRenderer.color = IsDead ? deadColor : visorRestColor; // Halt() after death keeps the visor dark
    }

    private void MoveForward(float speed)
    {
        Vector3 position = transform.position;
        position.x = Mathf.Clamp(position.x + attackDirection * speed * Time.deltaTime, minX, maxX);
        transform.position = position;
    }

    // Normal turning, used when a move starts. Skipped while the player is dashing
    // (so a crossing is judged against the original facing) and while the back is open.
    private void FacePlayer()
    {
        if (IsRearWindowOpen || playerMovement.IsDashing)
            return;
        TurnToPlayer();
    }

    private void TurnToPlayer()
    {
        facing = player.transform.position.x < transform.position.x ? -1 : 1;
        // The boss art faces left at scale +1, so mirror it when facing right.
        transform.localScale = new Vector3(-facing, 1f, 1f);
    }

    private MoveTimings Timings(BossMove move)
    {
        if (move == BossMove.Slash) return slash;
        if (move == BossMove.Lunge) return lunge;
        if (move == BossMove.Slam) return slam;
        return volley;
    }

    private void GetHitbox(BossMove move, out Vector2 center, out Vector2 size)
    {
        Vector2 offset = move == BossMove.Slash ? slashHitboxOffset : lungeHitboxOffset;
        size = move == BossMove.Slash ? slashHitboxSize : lungeHitboxSize;
        center = (Vector2)transform.position + new Vector2(attackDirection * offset.x, offset.y);
    }

    // The live sword hitbox, in the Scene view only (the Game view shows the art and the slash arc instead).
    private void OnDrawGizmos()
    {
        if (!IsSwordHitboxLive) return;
        Gizmos.color = new Color(1f, 0.85f, 0.4f);
        Gizmos.DrawWireCube(SwordHitbox.center, SwordHitbox.size);
    }

    // Select the boss in the Scene view to see both hitboxes while tuning.
    private void OnDrawGizmosSelected()
    {
        int dir = Application.isPlaying ? facing : -1;
        Vector2 feet = transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(feet + new Vector2(dir * slashHitboxOffset.x, slashHitboxOffset.y), slashHitboxSize);
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(feet + new Vector2(dir * lungeHitboxOffset.x, lungeHitboxOffset.y), lungeHitboxSize);

        // Distance thresholds on both sides: white = walk stop, yellow = slash range, red = lunge (mid) range.
        DrawRangeLines(feet, closeStopDistance, Color.white);
        DrawRangeLines(feet, slashRange, Color.yellow);
        DrawRangeLines(feet, lungeRange, Color.red);
    }

    private static void DrawRangeLines(Vector2 feet, float distance, Color color)
    {
        Gizmos.color = color;
        for (int side = -1; side <= 1; side += 2)
            Gizmos.DrawLine(feet + new Vector2(side * distance, 0f), feet + new Vector2(side * distance, 4f));
    }
}
