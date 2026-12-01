using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Controls the start and end of a round for I'm Your Biggest Fang.
///
/// Flow:
///   Waiting   -> start screen is shown, nothing spawns, timer is paused
///   Countdown -> 3, 2, 1 so the player can get ready
///   Playing   -> GameManager timer runs, objects spawn, catches score
///   Ended     -> end screen shows the final score
///
/// This script uses the template GameManager's existing timer and score.
/// It only pauses the game at the start and reacts when the timer runs out.
///
/// Start / restart input:
/// - Hold the glove button (LEDs lit) for Hold To Start Time, or
/// - Press SPACE or ENTER on the keyboard.
/// R still resets the scene at any time (handled by GameManager).
/// </summary>
public class GameFlowManager : MonoBehaviour
{
    /// <summary>
    /// The stages of one round.
    /// </summary>
    public enum FlowState
    {
        Waiting,
        Countdown,
        Playing,
        Ended
    }

    // Other scripts (UI, audio, effects) can listen for these.
    public static event Action OnRoundStarted;
    public static event Action<int> OnRoundEnded;

    [Header("Current State (read only)")]

    // Shown in the Inspector for debugging.
    public FlowState currentState = FlowState.Waiting;

    [Header("Start Input")]

    // Optional. If assigned, holding the glove button starts the round.
    public GloveTrackingSensor gloveSensor;

    // How long the glove must stay lit to start, so a bump does not start the round.
    public float holdToStartTime = 0.5f;

    [Header("Countdown")]

    // Seconds counted down before play begins. Set to 0 to skip.
    public int countdownSeconds = 3;

    [Header("End Screen")]

    // Wait after the round ends before a restart input is accepted,
    // so the player's last catch does not instantly restart the game.
    public float restartLockoutTime = 2f;

    [Header("UI (optional, from 2D UI)")]

    // Shown while waiting to start.
    public GameObject startPanel;

    // Displays 3, 2, 1, GO. Hidden when not counting down.
    public TextMeshProUGUI countdownText;

    // Shown when the round is over.
    public GameObject endPanel;

    // Displays the final score on the end screen.
    public TextMeshProUGUI finalScoreText;

    [Header("Audio (optional, from Audio)")]

    // Plays start / end cues. If empty, the AudioSource on this object is used.
    public AudioSource audioSource;
    public AudioClip countdownTickClip;
    public AudioClip roundStartClip;
    public AudioClip roundEndClip;

    [Range(0f, 1f)]
    public float cueVolume = 0.8f;

    // How long the glove has been lit while waiting.
    private float gloveHoldTimer;

    // Time left in the countdown.
    private float countdownTimer;

    // The last whole number shown in the countdown, used to play one tick per number.
    private int lastCountdownNumber;

    // Time since the round ended.
    private float endedTimer;

    // True once a restart has been requested, so nothing else runs while the scene reloads.
    private bool restarting;

    // Pauses the template GameManager so the round waits for the player.
    void Start()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
        }

        if (GameManager.instance != null)
        {
            GameManager.instance.gameRunning = false;
        }

        EnterWaiting();
    }

    // Runs the current stage of the round.
    void Update()
    {
        if (restarting)
        {
            return;
        }

        switch (currentState)
        {
            case FlowState.Waiting:
                UpdateWaiting();
                break;

            case FlowState.Countdown:
                UpdateCountdown();
                break;

            case FlowState.Playing:
                UpdatePlaying();
                break;

            case FlowState.Ended:
                UpdateEnded();
                break;
        }
    }

    /// <summary>
    /// Shows the start screen and waits for the player.
    /// </summary>
    private void EnterWaiting()
    {
        currentState = FlowState.Waiting;
        gloveHoldTimer = 0f;

        SetActiveSafe(startPanel, true);
        SetActiveSafe(endPanel, false);
        SetTextSafe(countdownText, "");

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }
    }

    // Waits for a start input, then begins the countdown.
    private void UpdateWaiting()
    {
        if (StartInputPressed())
        {
            EnterCountdown();
        }
    }

    /// <summary>
    /// Hides the start screen and begins counting down.
    /// </summary>
    private void EnterCountdown()
    {
        SetActiveSafe(startPanel, false);

        if (countdownSeconds <= 0)
        {
            EnterPlaying();
            return;
        }

        currentState = FlowState.Countdown;
        countdownTimer = countdownSeconds;
        lastCountdownNumber = -1;

        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(true);
        }
    }

    // Shows 3, 2, 1 and starts the round when it reaches 0.
    private void UpdateCountdown()
    {
        countdownTimer -= Time.deltaTime;

        int number = Mathf.CeilToInt(countdownTimer);

        if (number != lastCountdownNumber && number > 0)
        {
            lastCountdownNumber = number;
            SetTextSafe(countdownText, number.ToString());
            PlayCue(countdownTickClip);
        }

        if (countdownTimer <= 0f)
        {
            EnterPlaying();
        }
    }

    /// <summary>
    /// Unpauses the GameManager so the timer, spawning, and scoring begin.
    /// </summary>
    private void EnterPlaying()
    {
        currentState = FlowState.Playing;

        SetTextSafe(countdownText, "GO!");
        Invoke(nameof(HideCountdownText), 0.75f);

        if (GameManager.instance != null)
        {
            GameManager.instance.gameRunning = true;
        }

        PlayCue(roundStartClip);
        OnRoundStarted?.Invoke();
    }

    // Watches for the GameManager timer to run out.
    private void UpdatePlaying()
    {
        if (GameManager.instance != null && !GameManager.instance.gameRunning)
        {
            EnterEnded();
        }
    }

    /// <summary>
    /// Shows the end screen with the final score.
    /// </summary>
    private void EnterEnded()
    {
        currentState = FlowState.Ended;
        endedTimer = 0f;
        gloveHoldTimer = 0f;

        int finalScore = GameManager.instance != null ? GameManager.instance.score : 0;

        SetActiveSafe(endPanel, true);
        SetTextSafe(finalScoreText, "Final Score: " + finalScore);

        PlayCue(roundEndClip);
        OnRoundEnded?.Invoke(finalScore);

        Debug.Log("Round over. Final score: " + finalScore);
    }

    // After a short lockout, a start input restarts the game.
    private void UpdateEnded()
    {
        endedTimer += Time.deltaTime;

        if (endedTimer < restartLockoutTime)
        {
            gloveHoldTimer = 0f;
            return;
        }

        if (StartInputPressed() && GameManager.instance != null)
        {
            // Prevent this from firing again while the reset sound plays.
            restarting = true;
            GameManager.instance.ResetGame();
        }
    }

    /// <summary>
    /// Returns true when the player presses SPACE / ENTER,
    /// or has held the glove button long enough.
    /// </summary>
    private bool StartInputPressed()
    {
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            return true;
        }

        if (gloveSensor != null && gloveSensor.IsGloveLit())
        {
            gloveHoldTimer += Time.deltaTime;

            if (gloveHoldTimer >= holdToStartTime)
            {
                gloveHoldTimer = 0f;
                return true;
            }
        }
        else
        {
            gloveHoldTimer = 0f;
        }

        return false;
    }

    // Hides the countdown text after GO! is shown.
    private void HideCountdownText()
    {
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(false);
        }
    }

    // Plays one start / end cue if a clip and AudioSource are available.
    private void PlayCue(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip, cueVolume);
        }
    }

    // Turns a UI object on or off only if it is assigned.
    private void SetActiveSafe(GameObject target, bool active)
    {
        if (target != null)
        {
            target.SetActive(active);
        }
    }

    // Sets UI text only if it is assigned.
    private void SetTextSafe(TextMeshProUGUI target, string value)
    {
        if (target != null)
        {
            target.text = value;
        }
    }
}
