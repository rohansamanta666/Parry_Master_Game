using System;
using UnityEngine;

// Picks the boss's sprites each frame from BossController's state. It only changes the picture:
// the state machine, hitboxes, timings and projectile spawns all stay in BossController.
// Mirroring is still done by BossController (it flips the whole boss), so every frame is drawn facing left.
[RequireComponent(typeof(BossController))]
public class BossAnimator : MonoBehaviour
{
    // One pose: the body frame, an optional sword layer drawn on the same canvas (tinted with the tell
    // colour during a windup), and how far the torso moved, so the visor box can follow the face.
    [Serializable]
    public struct Pose
    {
        public Sprite body;
        [Tooltip("Separate sword layer on the same canvas. Empty = the body frame holds its own sword.")]
        public Sprite sword;
        [Tooltip("Torso offset in art blocks (+x = toward the back, +y = up), as drawn facing left.")]
        public Vector2 torsoShift;
    }

    [Header("Renderers")]
    [Tooltip("The boss artwork (Art).")]
    [SerializeField] private SpriteRenderer artRenderer;
    [Tooltip("Sword layer in front of the art, so the sword can glow in the tell colour.")]
    [SerializeField] private SpriteRenderer swordRenderer;
    [Tooltip("The visor box on the face. Its colour is the current tell; it moves with the torso.")]
    [SerializeField] private SpriteRenderer visor;
    [Tooltip("Pixel-art arc the size of the quick slash hitbox (2.8 x 2.6, reaching 3.3 in front). " +
             "Shown exactly while that hitbox is live.")]
    [SerializeField] private SpriteRenderer slashArc;

    [Header("Poses (all drawn facing left, same canvas and foot line)")]
    [SerializeField] private Sprite idle;
    [SerializeField] private Pose[] walk = new Pose[4];
    [SerializeField] private Pose slashWindup, slashSwing, slashRecover;
    [SerializeField] private Pose lungeWindup, lungeThrust, lungeRecover;
    [Tooltip("Volley: lantern lifted while charging and between shots; release = one fireball leaving.")]
    [SerializeField] private Pose volleyCharge, volleyRelease, volleyRecover;
    [Tooltip("Slam: raise for the first 40% of the windup, hold (the pause), strike on the shockwave's frame, recover.")]
    [SerializeField] private Pose slamRaise, slamHold, slamStrike, slamRecover;

    [Header("Timing")]
    [Tooltip("Distance the boss walks per walk frame, so the feet keep pace with the ground.")]
    [SerializeField] private float walkStride = 0.35f;
    [Tooltip("How long the release pose shows after each fireball spawns (the shots are 0.45 s apart).")]
    [SerializeField] private float releasePoseTime = 0.15f;
    [Tooltip("One art pixel-block in the artwork's own units (26.5 px at 300 pixels per unit).")]
    [SerializeField] private float artBlock = 0.0883f;

    public Sprite CurrentSprite => artRenderer.sprite;
    public Sprite CurrentSwordSprite => swordRenderer.enabled ? swordRenderer.sprite : null;
    public int ReleasePosesStarted { get; private set; } // one per spawned fireball (read by tests)

    private BossController boss;
    private Vector3 visorRestPosition;
    private float walkDistance;
    private float lastX;
    private float releaseTimeLeft;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        visorRestPosition = visor.transform.localPosition;
        lastX = transform.position.x;
        swordRenderer.enabled = false;
        slashArc.enabled = false;
    }

    // FireballFired is raised exactly when a fireball is spawned, so every release pose matches a real shot.
    private void OnEnable() => boss.FireballFired += OnFireballFired;
    private void OnDisable() => boss.FireballFired -= OnFireballFired;
    private void OnFireballFired()
    {
        releaseTimeLeft = releasePoseTime;
        ReleasePosesStarted++;
    }

    private void LateUpdate()
    {
        float step = Mathf.Abs(transform.position.x - lastX);
        lastX = transform.position.x;

        Pose pose = PickPose(step);
        releaseTimeLeft -= Time.deltaTime;

        artRenderer.sprite = pose.body;
        swordRenderer.enabled = pose.sword != null;
        swordRenderer.sprite = pose.sword;
        // During a windup the sword glows in the same tell colour as the visor; on the strike it is plain steel.
        swordRenderer.color = boss.State == BossState.Windup ? visor.color : Color.white;
        visor.transform.localPosition = visorRestPosition + (Vector3)(pose.torsoShift * artBlock);

        // The arc sits exactly on the live slash hitbox. It is a child of the boss, so the boss's flip mirrors it.
        bool arc = boss.enabled && boss.CurrentMove == BossMove.Slash && boss.IsSwordHitboxLive;
        slashArc.enabled = arc;
        if (arc) slashArc.transform.position = boss.SwordHitbox.center;
    }

    private Pose PickPose(float step)
    {
        // A halted boss (fight over) is disabled where it stood; a dead one keeps its greyed-out idle art.
        bool inMove = boss.enabled &&
            (boss.State == BossState.Windup || boss.State == BossState.Attack || boss.State == BossState.Recover);

        if (inMove)
        {
            walkDistance = 0f;
            switch (boss.CurrentMove)
            {
                // Windup = the tell, Attack = exactly while the hitbox is live, Recover = sword lowered.
                case BossMove.Slash: return ByState(slashWindup, slashSwing, slashRecover);
                case BossMove.Lunge: return ByState(lungeWindup, lungeThrust, lungeRecover);

                case BossMove.Volley:
                    if (releaseTimeLeft > 0f) return volleyRelease; // a fireball just left the lantern
                    return boss.State == BossState.Recover ? volleyRecover : volleyCharge;

                case BossMove.Slam:
                    if (boss.State == BossState.Windup)
                    {
                        float raiseTime = boss.SlamTimings.windup * BossController.SlamRaiseFraction;
                        bool raising = boss.SlamTimings.windup - boss.StateTimeLeft < raiseTime;
                        return raising ? slamRaise : slamHold;
                    }
                    // Attack starts on the frame the shockwave spawns (BossController.EnterAttack).
                    return boss.State == BossState.Attack ? slamStrike : slamRecover;
            }
        }

        if (boss.IsWalking && boss.enabled)
        {
            // Only between attacks: the walk frame follows the distance covered.
            walkDistance += step;
            return walk[Mathf.FloorToInt(walkDistance / walkStride) % walk.Length];
        }

        walkDistance = 0f; // the next walk starts on its first frame
        return new Pose { body = idle };
    }

    private Pose ByState(Pose windup, Pose attack, Pose recover) =>
        boss.State == BossState.Windup ? windup : boss.State == BossState.Attack ? attack : recover;
}
