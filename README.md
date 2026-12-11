# Parry Master

A small 2D boss fight made in Unity. You face a hooded boss with sword attacks, a lunge, fireball volleys and a floor-shaking Sword Slam. A well-timed parry is your main defence, and shadow-dashing behind the boss opens its back to your sword.

**Play in your browser:** https://rohansamanta666.github.io/Parry_Master_Game/

The first visit downloads about 44 MB. Select **Play Fullscreen** to load the game. After exiting fullscreen, press **F** or click the fullscreen button in the top-right corner to return.

![Gameplay: the hero faces the Ashen Warden as it casts a fireball](Docs/Gameplay-Web.png)

## Unity version

**Unity 6000.7.0f1** (Unity 6.7), 2D with the Universal Render Pipeline and the Input System package.

## Open the project and play Arena

1. Clone the repository.
2. In Unity Hub, choose **Add → Add project from disk** and select the cloned folder. Open it with Unity 6000.7.0f1. The first import takes a few minutes.
3. Open `Assets/Scenes/Arena.unity`, the only scene, and press **Play**.

## Controls

| Key | Action |
|---|---|
| A / D or ← / → | Move |
| Space | Jump (hold for a higher jump) |
| J | Parry: face the attack and press just before it lands |
| K | Sword swing (0.40 s cooldown) |
| Left Shift | Shadow dash: brief protection while moving |
| H | Heal 1 heart (needs a full meter) |
| L | Shadow Ball (needs a full meter) |
| R | Restart the fight |

## How the fight works

**Your health:** you have 5 hearts. The boss has 60 HP.

**The boss's attacks:** each has a coloured visor tell.

| Visor | Attack |
|---|---|
| Yellow | Quick slash |
| Red | Lunge |
| Violet | Volley of 3–4 fireballs |
| Cyan | Sword Slam: a shockwave along the floor. You can't parry it, so jump it |

**Parrying:**
- A parried sword deals 10 damage.
- Each parried fireball flies back for 3 damage.
- Parries only work while you face the attack.

**The rear opening:** shadow-dash through the boss from the front and its back stays open for 0.65 s. Each rear hit with K deals 5 damage, and swinging into its front gets you countered.

**The meter:** two rear hits fill it. Spend it with H to heal one heart, or with L to fire a 20-damage Shadow Ball.

**Pursuit:** the boss chases you, chooses its attack by distance, and occasionally steps back to vary its close-range attacks.

## Project layout

| Path | What it holds |
|---|---|
| `Assets/Scripts/` | Game code. `BossController` holds the boss's state machine, `PlayerCombat` handles parry, hearts and the meter, and `PlayerWeapon` the K swing. `BossAnimator` and `PlayerAnimator` choose the animation frames. |
| `Assets/Editor/` | Tools that redraw the pixel art (`Tools → Build Character Frames`, `Tools → Build Effect Sprites`) and make the Web build (`Tools → Build Web Release`) |
| `Assets/Tests/PlayMode/` | Play-mode tests for the fight; run them from Window → General → Test Runner |
| `Docs/` | Design notes and previews for each development step |

## Web build

`Tools → Build Web Release` makes a release Web build in `Builds/Web`. It starts in Arena and uses Gzip compression with Decompression Fallback for static hosting. The Web template fits the 16:9 arena to the browser window. Select **Play Fullscreen** to start in fullscreen where the browser supports it. The published build is on the `gh-pages` branch.
