using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public enum HitResult { Parried, Dodged, Taken }

// The player's hearts, the timed directional parry (J), the meter (charged by rear hits) and its two
// uses: heal (H) or Shadow Ball (L), and the place that decides what a boss attack does to the player
// (ResolveSwordHit / ResolveFireballHit).
[RequireComponent(typeof(PlayerController))]
public class PlayerCombat : MonoBehaviour
{
    [Header("Hearts")]
    [SerializeField] private int maxHearts = 5;

    [Header("Parry (J)")]
    [Tooltip("How long the parry stays active after pressing J.")]
    [SerializeField] private float parryWindow = 0.2f;
    [Tooltip("Wait after a missed parry before J works again. Stops button mashing. " +
             "A successful parry has no wait, so the next shot in a volley can be parried right away.")]
    [SerializeField] private float parryCooldown = 0.35f;
    [Tooltip("Real-time freeze on a successful parry, so it feels impactful.")]
    [SerializeField] private float parryHitStop = 0.08f;

    [Header("Parry damage to the boss")]
    [Tooltip("Damage when a sword attack is parried.")]
    [SerializeField] private int swordParryDamage = 10;
    [Tooltip("Damage when a reflected fireball reaches the boss (each fireball hits once).")]
    [SerializeField] private int fireballReflectDamage = 3;

    [Header("Meter: heal (H) or Shadow Ball (L)")]
    [Tooltip("Rear weapon hits needed to fill the meter. A full meter is spent on either 1 heart (H) " +
             "or a Shadow Ball (L). Parries add nothing.")]
    [FormerlySerializedAs("parriesToFillMeter")] // renamed in Part 6, when rear hits replaced parries as the charge source
    [SerializeField, Min(1)] private int chargesToFillMeter = 2;
    [Tooltip("Fired from the player's centre in the facing direction.")]
    [SerializeField] private ShadowBall shadowBallPrefab;
    [Tooltip("Damage when the Shadow Ball reaches the boss (from the front or the back).")]
    [SerializeField] private int shadowBallDamage = 20;
    [SerializeField] private BossController boss;

    [Header("Getting hit")]
    [SerializeField] private Vector2 knockback = new Vector2(7f, 7f);
    [SerializeField] private float knockbackControlLock = 0.2f;

    [Header("Visuals")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [Tooltip("Shield in front of the hero (a child of Visual, so it flips with the facing). " +
             "Shown for exactly the parry window, and flashes briefly when a parry lands.")]
    [SerializeField] private SpriteRenderer parryFlash;
    [SerializeField] private Sprite shieldSprite;
    [SerializeField] private Sprite shieldFlashSprite;
    [Tooltip("How long the bright shield shows after a parry lands (the hit-stop freeze comes on top).")]
    [SerializeField] private float shieldFlashTime = 0.12f;
    [SerializeField] private Color normalColor = new Color(0.9f, 0.95f, 1f);
    [SerializeField] private Color shadowDashColor = new Color(0.3f, 0.2f, 0.5f, 0.6f);
    [SerializeField] private Color hurtColor = new Color(1f, 0.3f, 0.3f);
    [SerializeField] private Color healColor = new Color(0.5f, 1f, 0.6f);

    public event Action Parried; // the UI listens to this to show "PARRY!"
    public event Action Healed;  // ...and to this to show "+1 HEART"
    public event Action ShadowBallCast; // ...and "SHADOW BALL!"
    public event Action Hurt;           // PlayerAnimator plays the flinch (every heart lost, from any source)

    public int Hearts { get; private set; }
    public int MaxHearts => maxHearts;
    public int SwordParryDamage => swordParryDamage;
    public int FireballReflectDamage => fireballReflectDamage;
    public bool IsDead => Hearts <= 0;
    public bool IsParrying => parryTimeLeft > 0f;
    public bool IsShieldShowing => parryFlash.enabled;
    public bool IsShieldFlashing => parryFlash.enabled && shieldFlashLeft > 0f;

    public int MeterCharge { get; private set; }           // 0 .. ChargesToFill
    public int ChargesToFill => chargesToFillMeter;
    public bool IsMeterFull => MeterCharge >= chargesToFillMeter;
    public bool CanHeal => enabled && !IsDead && IsMeterFull && Hearts < maxHearts;
    public bool CanCastShadowBall => enabled && !IsDead && IsMeterFull; // allowed at full health too
    public int ShadowBallDamage => shadowBallDamage;

    private PlayerController controller;
    private Collider2D body;
    private readonly List<ShadowBall> shadowBalls = new List<ShadowBall>(); // so they can be cleared when the fight ends
    private float parryTimeLeft;
    private float parryCooldownLeft;
    private float hurtFlashLeft;
    private float healFlashLeft;
    private float shieldFlashLeft;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        body = GetComponent<Collider2D>();
        Hearts = maxHearts;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.jKey.wasPressedThisFrame)
            TryParry();
        // H and L both spend the whole meter. If both are pressed in the same frame, H is tried first;
        // if it spent the meter, L then finds it empty and does nothing.
        if (keyboard != null && keyboard.hKey.wasPressedThisFrame)
            TryHeal();
        if (keyboard != null && keyboard.lKey.wasPressedThisFrame)
            TryCastShadowBall();

        parryTimeLeft -= Time.deltaTime;
        parryCooldownLeft -= Time.deltaTime;
        hurtFlashLeft -= Time.deltaTime;
        healFlashLeft -= Time.deltaTime;
        shieldFlashLeft -= Time.deltaTime;
        UpdateVisuals();
    }

    // Called by PlayerWeapon for each rear hit: the only way to charge the meter.
    public void AddMeterCharge()
    {
        if (!enabled || IsDead)
            return;
        MeterCharge = Mathf.Min(MeterCharge + 1, chargesToFillMeter);
    }

    // Spends a full meter to restore exactly 1 heart.
    // Does nothing (and keeps the charge) if the meter is not full or hearts are already full.
    public bool TryHeal()
    {
        if (!CanHeal)
            return false;

        MeterCharge = 0; // the whole charge is spent
        Hearts += 1;
        healFlashLeft = 0.3f;
        Healed?.Invoke();
        return true;
    }

    // Spends a full meter on a Shadow Ball that flies straight in the facing direction.
    // The charge is gone as soon as it is fired, even if it then misses.
    // With a partial meter nothing is fired and the charge is kept. Returns the ball, or null.
    public ShadowBall TryCastShadowBall()
    {
        if (!CanCastShadowBall)
            return null;

        MeterCharge = 0; // the whole charge is spent
        int direction = controller.Facing;
        Vector2 from = (Vector2)body.bounds.center + new Vector2(direction * 0.5f, 0f);
        ShadowBall ball = Instantiate(shadowBallPrefab, from, Quaternion.identity);
        ball.Launch(boss, direction, shadowBallDamage);

        shadowBalls.RemoveAll(b => b == null); // forget balls that already hit or left the arena
        shadowBalls.Add(ball);
        ShadowBallCast?.Invoke();
        return ball;
    }

    public void TryParry()
    {
        if (!enabled || IsParrying || parryCooldownLeft > 0f)
            return;

        parryTimeLeft = parryWindow;
        parryCooldownLeft = parryWindow + parryCooldown;
    }

    // The two methods below are where every boss attack that reaches the player is decided.
    // Both use the same priority order: parry beats dash, dash beats taking damage.
    // Parries are directional: J only counts if the player faces the attack. Facing the wrong
    // way with J active is treated exactly as if J had not been pressed.

    // Called by the boss when its live sword hitbox overlaps the player.
    public HitResult ResolveSwordHit(BossController boss)
    {
        bool facingBoss = (boss.transform.position.x - transform.position.x) * controller.Facing > 0f;
        if (IsParrying && facingBoss)
        {
            OnParrySuccess();
            boss.TakeDamage(swordParryDamage, true, transform.position); // true = cancel the boss's attack
            return HitResult.Parried;
        }

        if (controller.IsDashing)
            return HitResult.Dodged;

        TakeHit(boss.transform.position.x);
        return HitResult.Taken;
    }

    // Called by a fireball when it overlaps the player. Each fireball is resolved on its own.
    public HitResult ResolveFireballHit(Fireball fireball)
    {
        // Uses the fireball's direction of travel, not the boss's position: a fireball moving right
        // arrives from the left, so the player must face left. (A purely vertical shot can be parried
        // facing either way.)
        bool facingFireball = fireball.Velocity.x * controller.Facing <= 0f;
        if (IsParrying && facingFireball)
        {
            OnParrySuccess();
            fireball.Reflect(fireballReflectDamage);
            return HitResult.Parried;
        }

        if (controller.IsDashing)
            return HitResult.Dodged;

        TakeHit(fireball.transform.position.x);
        return HitResult.Taken;
    }

    // A parry stops one attack only: the window closes, so the next shot needs a new press.
    // There is no cooldown after a success, so that new press can come right away.
    // Parries do not charge the heal meter (since Part 6 only rear hits do).
    private void OnParrySuccess()
    {
        parryTimeLeft = 0f;
        parryCooldownLeft = 0f;
        shieldFlashLeft = shieldFlashTime;
        UpdateVisuals(); // show the flash on this frame, before the hit-stop freezes time
        Parried?.Invoke();
        StartCoroutine(HitStop());
    }

    // Called by PlayerWeapon when the player swings into the boss's front and the boss parries it.
    // Always costs exactly 1 heart (even mid-dash: it is the player's own attack being punished).
    public void TakeCounterHit(float bossX)
    {
        TakeHit(bossX);
    }

    // Called by a Sword Slam shockwave when it overlaps the player. Exactly 1 heart, and on purpose
    // neither J nor a shadow dash helps: the only answer is to be above it (jump, or dash while airborne).
    public void TakeShockwaveHit(float waveX)
    {
        TakeHit(waveX);
    }

    // Called by the boss when the player touches its body (the boss already skips this during a dash).
    // Exactly 1 heart; the knockback pushes the player back out.
    public void TakeContactHit(float bossX)
    {
        TakeHit(bossX);
    }

    // Stops parrying, swinging and moving, and removes Shadow Balls in flight (used when the fight ends).
    public void Freeze()
    {
        foreach (ShadowBall ball in shadowBalls)
            if (ball != null)
                Destroy(ball.gameObject);
        shadowBalls.Clear();
        parryTimeLeft = 0f;
        shieldFlashLeft = 0f;
        if (TryGetComponent(out PlayerWeapon weapon))
            weapon.Freeze();
        controller.Freeze();
        UpdateVisuals();
        enabled = false;
    }

    private void TakeHit(float attackerX)
    {
        Hearts = Mathf.Max(0, Hearts - 1);
        hurtFlashLeft = 0.25f;
        Hurt?.Invoke();

        int awayFromAttacker = transform.position.x < attackerX ? -1 : 1;
        controller.ApplyKnockback(new Vector2(awayFromAttacker * knockback.x, knockback.y), knockbackControlLock);
    }

    private IEnumerator HitStop()
    {
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(parryHitStop);
        Time.timeScale = 1f;
    }

    private void UpdateVisuals()
    {
        bool flashing = shieldFlashLeft > 0f;
        parryFlash.enabled = IsParrying || flashing;
        parryFlash.sprite = flashing ? shieldFlashSprite : shieldSprite;

        if (hurtFlashLeft > 0f) bodyRenderer.color = hurtColor;
        else if (healFlashLeft > 0f) bodyRenderer.color = healColor;
        else if (controller.IsDashing) bodyRenderer.color = shadowDashColor;
        else bodyRenderer.color = normalColor;
    }
}
