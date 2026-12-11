using UnityEngine;

// One boss projectile. It flies in a straight line toward where the player was when it was fired.
// Each fireball resolves its own hit, so every shot in a volley is a separate parry chance.
// The flame art points along its travel direction (the tail trails behind).
// Once parried it is "reflected": it switches to the blue-white art, homes in on the boss,
// can no longer hurt the player, and deals its damage to the boss once.
public class Fireball : MonoBehaviour
{
    [SerializeField] private float speed = 9f;
    [SerializeField] private float reflectedSpeed = 16f;
    [Tooltip("Size of the square used for overlap checks.")]
    [SerializeField] private float hitSize = 0.45f;
    [Tooltip("The fireball is removed when it leaves this area (the inside of the arena).")]
    [SerializeField] private Rect arenaArea = new Rect(-9.5f, -4f, 19f, 10.5f);
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Blue-white flame used once the fireball has been parried back at the boss.")]
    [SerializeField] private Sprite reflectedSprite;

    public bool IsReflected { get; private set; }
    public Vector2 Velocity => velocity; // the player must face against this to parry (see PlayerCombat)

    private BossController boss;
    private PlayerCombat player;
    private Collider2D playerCollider;
    private Vector2 velocity;
    private int reflectedDamage;

    // Called by the boss right after spawning the fireball.
    public void Launch(BossController owner, PlayerCombat target, Collider2D targetCollider, Vector2 direction)
    {
        boss = owner;
        player = target;
        playerCollider = targetCollider;
        velocity = direction.normalized * speed;
        PointAlongVelocity();
    }

    // The art is drawn flying right (+x), so rotating +x onto the velocity puts the tail behind it.
    private void PointAlongVelocity()
    {
        if (velocity.sqrMagnitude > 0f)
            transform.right = velocity;
    }

    // Called by PlayerCombat on a successful parry.
    public void Reflect(int damageToBoss)
    {
        IsReflected = true;
        reflectedDamage = damageToBoss;
        spriteRenderer.sprite = reflectedSprite;
        AimAtBoss(); // turn round now, so the blue-white art never points back at the player
    }

    private void AimAtBoss()
    {
        velocity = ((Vector2)boss.Hurtbox.center - (Vector2)transform.position).normalized * reflectedSpeed;
        PointAlongVelocity();
    }

    private void Update()
    {
        if (IsReflected)
            AimAtBoss();
        else
            PointAlongVelocity();
        transform.position += (Vector3)(velocity * Time.deltaTime);
        Bounds hitbox = new Bounds(transform.position, new Vector3(hitSize, hitSize, 1f));

        if (IsReflected)
        {
            if (hitbox.Intersects(boss.Hurtbox))
            {
                boss.TakeDamage(reflectedDamage, false, transform.position);
                Destroy(gameObject); // gone after one hit, so it can only damage the boss once
            }
            return;
        }

        if (hitbox.Intersects(playerCollider.bounds))
        {
            HitResult result = player.ResolveFireballHit(this);
            if (result == HitResult.Taken)
            {
                Destroy(gameObject);
                return;
            }
            // Parried: now reflected and already aimed at the boss. Dodged: passes through the dashing player.
        }

        if (!arenaArea.Contains(transform.position))
            Destroy(gameObject);
    }
}
