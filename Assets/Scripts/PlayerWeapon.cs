using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum SwingResult { NotReady, Miss, RearHit, BossParried, Blocked }

// The player's weapon swing (K). Rewards hitting the boss in the back during its rear opening
// (opened by shadow-dashing through it) and punishes swinging into the boss's front.
// Each rear hit also adds 1 charge to the heal meter.
[RequireComponent(typeof(PlayerController), typeof(PlayerCombat))]
public class PlayerWeapon : MonoBehaviour
{
    [Header("Swing (K)")]
    [Tooltip("Recovery after EVERY swing, hit or miss. K presses during it are dropped, not queued.")]
    [SerializeField] private float swingCooldown = 0.4f;
    [Tooltip("How far the swing reaches in front of the player's centre.")]
    [SerializeField] private float meleeRange = 1.6f;
    [SerializeField] private float swingHeight = 1.4f;
    [Tooltip("Damage of a swing that lands on the boss's back while its rear opening is active.")]
    [SerializeField] private int rearHitDamage = 5;

    [Header("References")]
    [SerializeField] private BossController boss;
    [Tooltip("Pixel-art sword trail on the hero's own canvas (a child of Visual, so it flips). " +
             "Shown briefly on every accepted swing; the reach itself is the Scene-view gizmo (select the Player).")]
    [SerializeField] private SpriteRenderer swingVisual;
    [SerializeField] private float swingVisualTime = 0.1f;

    public event Action<SwingResult> Swung; // the UI shows REAR HIT! / BOSS PARRY! / BLOCKED

    public bool CanSwing => enabled && cooldownLeft <= 0f;
    public float CooldownLeft => Mathf.Max(0f, cooldownLeft);
    public float SwingCooldown => swingCooldown;
    public bool IsSwingArcShowing => visualTimeLeft > 0f; // the arc shows for swingVisualTime after the hit
    public int RearHitDamage => rearHitDamage;

    private PlayerController controller;
    private PlayerCombat combat;
    private Collider2D body;
    private float cooldownLeft;
    private float visualTimeLeft;

    private void Awake()
    {
        controller = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        body = GetComponent<Collider2D>();
        swingVisual.enabled = false;
    }

    private void Update()
    {
        // wasPressedThisFrame is only true on the frame K goes down,
        // so holding K gives one swing and a fresh press is needed for the next.
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.kKey.wasPressedThisFrame)
            TrySwing();

        cooldownLeft -= Time.deltaTime;
        visualTimeLeft -= Time.deltaTime;
        swingVisual.enabled = visualTimeLeft > 0f;
    }

    public SwingResult TrySwing()
    {
        if (!CanSwing)
            return SwingResult.NotReady; // still recovering: this press is simply ignored

        cooldownLeft = swingCooldown;
        visualTimeLeft = swingVisualTime;
        swingVisual.enabled = true;

        SwingResult result = ResolveSwing();
        Swung?.Invoke(result);
        return result;
    }

    // Where the game decides what a swing does.
    private SwingResult ResolveSwing()
    {
        if (boss.IsDead || !SwingArea().Intersects(boss.Hurtbox))
            return SwingResult.Miss; // nothing in reach: no cost

        float playerX = body.bounds.center.x;

        if (boss.IsInFront(playerX))
        {
            combat.TakeCounterHit(boss.transform.position.x); // the boss parries: exactly 1 heart
            return SwingResult.BossParried;
        }

        if (boss.IsRearWindowOpen)
        {
            boss.TakeDamage(rearHitDamage, false, transform.position); // false: no interrupt, the turn timer keeps running
            combat.AddMeterCharge();                // rear hits are the only thing that charges healing
            return SwingResult.RearHit;
        }

        return SwingResult.Blocked; // behind the boss but no opening: no damage either way
    }

    // Box from the player's centre out to meleeRange in the facing direction.
    private Bounds SwingArea()
    {
        Vector2 center = (Vector2)body.bounds.center + new Vector2(controller.Facing * meleeRange * 0.5f, 0f);
        return new Bounds(center, new Vector3(meleeRange, swingHeight, 1f));
    }

    // The swing reach, in the Scene view only.
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        Bounds area = SwingArea();
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(area.center, area.size);
    }

    // Used when the fight ends.
    public void Freeze()
    {
        swingVisual.enabled = false;
        enabled = false;
    }
}
