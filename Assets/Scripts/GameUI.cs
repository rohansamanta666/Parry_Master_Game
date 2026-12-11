using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Draws the HUD: player hearts, the meter (charged by rear hits; full = H heal or L Shadow Ball), boss health bar,
// popups ("PARRY!", "+1 HEART", "SHADOW BALL!", "REAR HIT!", "BOSS PARRY!", "BLOCKED") and the end screen.
public class GameUI : MonoBehaviour
{
    [SerializeField] private PlayerCombat player;
    [SerializeField] private PlayerWeapon weapon;
    [SerializeField] private BossController boss;

    [Header("Hearts")]
    [SerializeField] private Image[] hearts;
    [Tooltip("Pixel-art heart for each heart the player still has.")]
    [SerializeField] private Sprite heartFull;
    [Tooltip("Outline-only heart for each lost heart.")]
    [SerializeField] private Sprite heartEmpty;

    [Header("Heal meter (charged by rear hits)")]
    [SerializeField] private Image energyFill;
    [Tooltip("Shown when the meter is full: 'HEAL READY' if a heart is missing.")]
    [SerializeField] private Text energyLabel;
    [SerializeField] private Color energyCharging = new Color(0.45f, 0.75f, 1f);
    [SerializeField] private Color energyReady = new Color(0.5f, 1f, 0.6f);

    [Header("Boss")]
    [SerializeField] private Image bossHealthFill;

    [Header("Popup")]
    [FormerlySerializedAs("parryText")] // renamed in Part 4; keeps the existing scene reference
    [SerializeField] private Text popupText;
    [FormerlySerializedAs("parryTextDuration")]
    [SerializeField] private float popupDuration = 0.6f;
    [SerializeField] private Color parryPopupColor = new Color(0.65f, 0.95f, 1f);
    [SerializeField] private Color healPopupColor = new Color(0.5f, 1f, 0.6f);
    [SerializeField] private Color rearHitPopupColor = new Color(1f, 0.85f, 0.35f);
    [SerializeField] private Color bossParryPopupColor = new Color(1f, 0.3f, 0.25f);
    [SerializeField] private Color shadowBallColor = new Color(0.78f, 0.55f, 1f);

    [Header("End screen")]
    [SerializeField] private GameObject endPanel;
    [SerializeField] private Text endTitle;

    private float popupTimeLeft;

    public bool IsEndScreenVisible => endPanel.activeSelf;
    public bool IsHealReadyShown => energyLabel.enabled && player.CanHeal;
    public bool IsShadowBallReadyShown => energyLabel.enabled && player.CanCastShadowBall;
    public string MeterLabel => energyLabel.enabled ? energyLabel.text : null;
    public string VisiblePopup => popupText.enabled ? popupText.text : null;
    public int FilledHeartIcons { get { int n = 0; foreach (Image h in hearts) if (h.sprite == heartFull) n++; return n; } }
    public int EmptyHeartIcons { get { int n = 0; foreach (Image h in hearts) if (h.sprite == heartEmpty) n++; return n; } }

    private void OnEnable()
    {
        player.Parried += ShowParry;
        player.Healed += ShowHeal;
        player.ShadowBallCast += ShowShadowBall;
        weapon.Swung += ShowSwingResult;
    }

    private void OnDisable()
    {
        player.Parried -= ShowParry;
        player.Healed -= ShowHeal;
        player.ShadowBallCast -= ShowShadowBall;
        weapon.Swung -= ShowSwingResult;
    }

    private void Start()
    {
        endPanel.SetActive(false);
        popupText.enabled = false;
    }

    private void Update()
    {
        for (int i = 0; i < hearts.Length; i++)
            hearts[i].sprite = i < player.Hearts ? heartFull : heartEmpty;

        UpdateHealMeter();
        bossHealthFill.fillAmount = (float)boss.Health / boss.MaxHealth;

        // Unscaled time, so the popup still animates during the parry hit-stop.
        if (popupTimeLeft > 0f)
        {
            popupTimeLeft -= Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(popupTimeLeft / popupDuration);
            popupText.enabled = popupTimeLeft > 0f;
            popupText.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.4f, t);
            Color c = popupText.color;
            c.a = t;
            popupText.color = c;
        }
    }

    private void UpdateHealMeter()
    {
        energyFill.fillAmount = (float)player.MeterCharge / player.ChargesToFill;
        energyLabel.enabled = player.IsMeterFull;

        if (player.CanCastShadowBall)
        {
            // Full meter: show both ways to spend it. Pulse so it is hard to miss.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            energyFill.color = Color.Lerp(energyReady, Color.white, pulse * 0.6f);
            energyLabel.text = player.CanHeal
                ? "FULL:  [H] HEAL  or  [L] SHADOW BALL"
                : "FULL:  [L] SHADOW BALL   (hearts full)";
            energyLabel.color = player.CanHeal ? energyReady : shadowBallColor;
        }
        else
        {
            energyFill.color = player.IsMeterFull ? energyReady : energyCharging;
            energyLabel.text = "METER FULL"; // only seen once the fight has ended
            energyLabel.color = new Color(0.7f, 0.75f, 0.8f);
        }
    }

    private void ShowParry() => ShowPopup("PARRY!", parryPopupColor);
    private void ShowHeal() => ShowPopup("+1 HEART", healPopupColor);
    private void ShowShadowBall() => ShowPopup("SHADOW BALL!", shadowBallColor);

    private void ShowSwingResult(SwingResult result)
    {
        if (result == SwingResult.RearHit) ShowPopup("REAR HIT!", rearHitPopupColor);
        else if (result == SwingResult.BossParried) ShowPopup("BOSS PARRY!", bossParryPopupColor);
        else if (result == SwingResult.Blocked) ShowPopup("BLOCKED", new Color(0.7f, 0.72f, 0.8f));
    }

    private void ShowPopup(string text, Color color)
    {
        popupText.text = text;
        popupText.color = color;
        popupText.enabled = true;
        popupTimeLeft = popupDuration;
    }

    public void ShowEndScreen(bool playerWon)
    {
        endPanel.SetActive(true);
        endTitle.text = playerWon ? "VICTORY" : "DEFEAT";
        endTitle.color = playerWon ? new Color(1f, 0.85f, 0.35f) : new Color(0.9f, 0.25f, 0.25f);
    }
}
