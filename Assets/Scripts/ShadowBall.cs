using UnityEngine;

// The player's Shadow Ball (L, costs a full meter). Flies horizontally in the direction the player
// faced when casting, hits the boss's body once for its damage, and disappears.
// It is not a weapon swing, so the boss's frontal parry (PlayerWeapon.ResolveSwing) never applies to it:
// it hits from the front or the back alike.
public class ShadowBall : MonoBehaviour
{
    [SerializeField] private float speed = 14f;
    [Tooltip("Size of the square used for the overlap check with the boss.")]
    [SerializeField] private float hitSize = 0.8f;
    [Tooltip("The ball is removed when it leaves this area (the inside of the arena).")]
    [SerializeField] private Rect arenaArea = new Rect(-9.5f, -4f, 19f, 10.5f);
    [Tooltip("Dark core; pulses so it reads differently from the boss's fireballs.")]
    [SerializeField] private Transform core;

    public int Direction { get; private set; }

    private BossController boss;
    private int damage;

    // Called by PlayerCombat right after spawning the ball.
    public void Launch(BossController target, int direction, int damageToBoss)
    {
        boss = target;
        Direction = direction;
        damage = damageToBoss;
    }

    private void Update()
    {
        transform.position += new Vector3(Direction * speed * Time.deltaTime, 0f, 0f);
        core.localScale = Vector3.one * (0.55f + 0.08f * Mathf.Sin(Time.time * 30f));

        Bounds hitbox = new Bounds(transform.position, new Vector3(hitSize, hitSize, 1f));
        if (!boss.IsDead && hitbox.Intersects(boss.Hurtbox))
        {
            boss.TakeDamage(damage, false, transform.position); // false: no stagger, like a reflected fireball
            Destroy(gameObject);            // gone after one hit, so it can only damage the boss once
            return;
        }

        if (!arenaArea.Contains(transform.position))
            Destroy(gameObject); // missed
    }
}
