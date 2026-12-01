using UnityEngine;

/// <summary>
/// A steady copy of the glove's tracked position for the template InputManager to follow.
///
/// When the glove button is released, the LEDs turn off and OptiTrack loses the glove.
/// The raw OptiTrack object may then jump or drift. This script only copies the raw
/// pose on frames where the glove is actually tracked, so the virtual hand holds its
/// last good position instead.
///
/// Setup: put this on an empty object, then drag that object into
/// InputManager's Live Mocap Source slot in place of Source_OptiTrackRigidBody_DO_NOT_EDIT.
/// The template InputManager and the OptiTrack source object are not changed.
/// </summary>
[DefaultExecutionOrder(-40)]
public class GloveFilteredSource : MonoBehaviour
{
    [Header("Sources")]

    // The raw OptiTrack object (Source_OptiTrackRigidBody_DO_NOT_EDIT). Read only.
    public Transform rawGloveSource;

    // Reports whether the glove is tracked this frame.
    // If empty, the shared GloveTrackingSensor instance is used.
    public GloveTrackingSensor gloveSensor;

    // Finds the sensor if it was not assigned and starts at the raw source's pose.
    void Start()
    {
        if (gloveSensor == null)
        {
            gloveSensor = GloveTrackingSensor.instance;
        }

        if (rawGloveSource != null)
        {
            transform.SetPositionAndRotation(rawGloveSource.position, rawGloveSource.rotation);
        }
    }

    // Copies the raw pose only while the glove is tracked. Runs before InputManager reads it.
    void Update()
    {
        if (rawGloveSource == null)
        {
            return;
        }

        bool canTrustPose = gloveSensor == null || gloveSensor.IsTrackedThisFrame();

        if (canTrustPose)
        {
            transform.SetPositionAndRotation(rawGloveSource.position, rawGloveSource.rotation);
        }
    }
}
