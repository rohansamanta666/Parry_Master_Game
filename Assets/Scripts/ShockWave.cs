using UnityEngine;

// The Sword Slam's shockwave: a low, jagged wave that slides along the floor away from the impact point.
// Its hitbox is a box from the floor up to 'height', and its art is built from that same width and
// height, so what you see is exactly what can hit you.
// It costs 1 heart once (then it is spent). It cannot be parried and a shadow dash does not protect:
// the player has to be above it.
public class ShockWave : MonoBehaviour
{
    [Tooltip("Disabled child sprite that is copied to make each spike.")]
    [SerializeField] private SpriteRenderer spikeTemplate;
    [SerializeField] private Color color = new Color(0.75f, 0.95f, 1f, 0.95f);
    [SerializeField] private Color spentColor = new Color(0.75f, 0.95f, 1f, 0.35f);
    [Tooltip("Spike heights from back to front, as a fraction of the wave height. The tallest must be 1.")]
    [SerializeField] private float[] spikeHeights = { 0.45f, 0.7f, 0.55f, 0.85f, 1f };
    [Tooltip("The wave is removed when its centre passes these x positions (the inside faces of the walls).")]
    [SerializeField] private float minX = -9.5f;
    [SerializeField] private float maxX = 9.5f;

    public bool IsSpent { get; private set; }   // already took its heart
    public Bounds Hitbox => new Bounds(
        new Vector3(transform.position.x, floorY + height * 0.5f, 0f), new Vector3(width, height, 1f));

    private PlayerCombat player;
    private Collider2D playerCollider;
    private int direction;
    private float speed, width, height, floorY;
    private SpriteRenderer[] spikes;

    // Called by the boss on impact. The spawn position is on the floor.
    public void Launch(PlayerCombat target, Collider2D targetCollider, int moveDirection,
                       float waveSpeed, float waveWidth, float waveHeight)
    {
        player = target;
        playerCollider = targetCollider;
        direction = moveDirection;
        speed = waveSpeed;
        width = waveWidth;
        height = waveHeight;
        floorY = transform.position.y;
        BuildSpikes();
    }

    private void Update()
    {
        transform.position += new Vector3(direction * speed * Time.deltaTime, 0f, 0f);

        if (!IsSpent && Hitbox.Intersects(playerCollider.bounds))
        {
            IsSpent = true; // one wave, one heart: knockback can't make it hit again
            player.TakeShockwaveHit(transform.position.x);
            foreach (SpriteRenderer spike in spikes)
                spike.color = spentColor;
        }

        if (transform.position.x < minX || transform.position.x > maxX)
            Destroy(gameObject); // reached the arena edge
    }

    // Diamond spikes (rotated squares) standing on the floor. The lower half of each diamond is hidden
    // behind the floor sprite, so the visible part is a triangle from the floor up to its height.
    // Spikes overlap a little and the outer ones line up with the hitbox edges.
    private void BuildSpikes()
    {
        int count = spikeHeights.Length;
        float spikeWidth = width / count * 1.6f;
        spikes = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            float x = -width * 0.5f + spikeWidth * 0.5f + i * (width - spikeWidth) / (count - 1);
            float h = height * spikeHeights[i];

            // A unit square rotated 45 degrees is a diamond 1.414 wide and tall; the parent scale stretches it.
            var holder = new GameObject("Spike" + i).transform;
            holder.SetParent(transform, false);
            holder.localPosition = new Vector3(x * direction, 0f, 0f); // tallest spike leads in the travel direction
            holder.localScale = new Vector3(spikeWidth / 1.414f, 2f * h / 1.414f, 1f);

            SpriteRenderer spike = Instantiate(spikeTemplate, holder);
            spike.transform.localPosition = Vector3.zero;
            spike.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            spike.transform.localScale = Vector3.one;
            spike.color = color;
            spike.enabled = true;
            spikes[i] = spike;
        }
    }

    // Select a wave in the Scene view (while playing) to see its hitbox.
    private void OnDrawGizmos()
    {
        if (spikes == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(Hitbox.center, Hitbox.size);
    }
}
