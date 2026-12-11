using UnityEngine;

// The small amber spark shown where a hit lands on the boss (replaces the old white body flash).
// BossController.TakeDamage calls Show with the impact point. The timer uses real time, so a parry's
// hit-stop (Time.timeScale = 0) shows the spark through the freeze without stretching it.
public class HitSpark : MonoBehaviour
{
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float showTime = 0.12f;

    private float timeLeft;

    public bool IsShowing => spriteRenderer.enabled;
    public float ShowTime => showTime;

    private void Awake()
    {
        spriteRenderer.enabled = false;
    }

    public void Show(Vector2 at)
    {
        transform.position = new Vector3(at.x, at.y, transform.position.z);
        timeLeft = showTime;
        spriteRenderer.enabled = true;
    }

    private void Update()
    {
        if (!spriteRenderer.enabled)
            return;
        timeLeft -= Time.unscaledDeltaTime;
        if (timeLeft <= 0f)
            spriteRenderer.enabled = false;
    }
}
