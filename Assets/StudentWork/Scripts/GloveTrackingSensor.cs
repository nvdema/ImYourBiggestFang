using UnityEngine;

/// <summary>
/// Reads whether the glove's IR LEDs are currently visible to OptiTrack.
///
/// On the Team Kiwi glove, pressing the arcade button turns the IR LEDs on.
/// When the LEDs are on, Motive can see the rigid body and reports it as tracked.
/// That means "glove is tracked" = "button is held" = "catching is active".
///
/// This script does not move anything or change score.
/// It only reports the glove's lit/unlit state so other Team Kiwi scripts
/// (ThrownObject, GloveFilteredSource, GloveFeedback, GameFlowManager) can use it.
/// The template InputManager is not changed.
/// </summary>
[DefaultExecutionOrder(-50)]
public class GloveTrackingSensor : MonoBehaviour
{
    // Shared instance so other scripts can find the sensor without an Inspector slot.
    // Example: GloveTrackingSensor.instance.IsGloveLit()
    public static GloveTrackingSensor instance;

    [Header("OptiTrack Source")]

    // The OptitrackRigidBody component on Source_OptiTrackRigidBody_DO_NOT_EDIT.
    // This script reads the Streaming Client and Rigid Body ID from it,
    // so the ID only has to be set in one place.
    public OptitrackRigidBody gloveRigidBody;

    [Header("Settings")]

    // How long (in seconds) the glove stays "lit" after tracking drops.
    // This covers brief occlusions, such as a hand blocking one LED for a frame,
    // so catching does not flicker on and off.
    public float releaseGraceTime = 0.1f;

    // Prints a message to the Console every time the glove turns on or off.
    public bool showDebugLogs = true;

    // The final lit state other scripts read, including the grace time.
    private bool isLit;

    // The raw tracked state from OptiTrack this frame, without grace time.
    private bool trackedThisFrame;

    // The last time OptiTrack reported the glove as tracked.
    private float lastSeenTime = -999f;

    // Stores this sensor as the shared instance.
    void Awake()
    {
        instance = this;
    }

    // Updates the lit state once per frame, before other scripts read it.
    void Update()
    {
        trackedThisFrame = ReadTrackedState();

        if (trackedThisFrame)
        {
            lastSeenTime = Time.time;
        }

        bool newLitState = trackedThisFrame || (Time.time - lastSeenTime) <= releaseGraceTime;

        if (showDebugLogs && newLitState != isLit)
        {
            Debug.Log(newLitState ? "Glove LEDs ON (catching)" : "Glove LEDs OFF");
        }

        isLit = newLitState;
    }

    /// <summary>
    /// Asks the OptiTrack streaming client whether the glove rigid body is tracked right now.
    /// Returns false if anything needed for live tracking is missing.
    /// </summary>
    private bool ReadTrackedState()
    {
        if (gloveRigidBody == null || gloveRigidBody.StreamingClient == null)
        {
            return false;
        }

        OptitrackRigidBodyState state = gloveRigidBody.StreamingClient.GetLatestRigidBodyState(
            gloveRigidBody.RigidBodyId,
            gloveRigidBody.NetworkCompensation);

        return state != null && state.IsTracked;
    }

    /// <summary>
    /// Returns true while the glove's LEDs are on (button held), including the grace time.
    /// Use this for catching.
    /// </summary>
    public bool IsGloveLit()
    {
        return isLit;
    }

    /// <summary>
    /// Returns true only on frames where OptiTrack actually sees the glove.
    /// Use this to decide whether the tracked position can be trusted.
    /// </summary>
    public bool IsTrackedThisFrame()
    {
        return trackedThisFrame;
    }
}
