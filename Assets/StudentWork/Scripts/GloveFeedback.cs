using UnityEngine;

/// <summary>
/// Gives the glove button the same feedback SPACE gets from the template,
/// without changing the template scripts.
///
/// The template only shows "active" feedback for SPACE. While the glove is lit, this script:
/// - switches the hand to the active material
/// - plays the template's activate / deactivate sounds when the button is pressed / released
/// - shows "Prop: ACTIVE" on the template HUD
///
/// It runs in LateUpdate, after the template scripts have finished for the frame,
/// so its changes are the ones that appear on screen.
/// </summary>
public class GloveFeedback : MonoBehaviour
{
    [Header("References")]

    // The visible hand (Player_TrackedProp / TrackedProp_Debug).
    public TrackedPropController trackedProp;

    // The template HUD, used to update the prop state text. Optional.
    public UIManager uiManager;

    // If empty, the shared GloveTrackingSensor instance is used.
    public GloveTrackingSensor gloveSensor;

    // The hand's MeshRenderer, used to change its material.
    private MeshRenderer meshRenderer;

    // The glove's lit state last frame, used to play sounds only on press and release.
    private bool wasLitLastFrame;

    // Finds the sensor and the hand's renderer.
    void Start()
    {
        if (gloveSensor == null)
        {
            gloveSensor = GloveTrackingSensor.instance;
        }

        if (trackedProp != null)
        {
            meshRenderer = trackedProp.GetComponent<MeshRenderer>();
        }
    }

    // Applies glove feedback after the template has updated the hand and HUD.
    void LateUpdate()
    {
        if (gloveSensor == null || trackedProp == null)
        {
            return;
        }

        bool roundRunning = GameManager.instance == null || GameManager.instance.gameRunning;
        bool gloveLit = gloveSensor.IsGloveLit() && roundRunning;

        // If SPACE is already active, the template is handling feedback.
        bool spaceActive = trackedProp.IsActive();

        PlayPressReleaseSound(gloveLit, spaceActive);

        if (gloveLit && !spaceActive)
        {
            if (meshRenderer != null && trackedProp.mocapActiveMaterial != null)
            {
                meshRenderer.material = trackedProp.mocapActiveMaterial;
            }

            if (uiManager != null && uiManager.propStateText != null)
            {
                uiManager.propStateText.text = "Prop: ACTIVE";
            }
        }

        wasLitLastFrame = gloveLit;
    }

    /// <summary>
    /// Plays the template activate / deactivate sound when the glove turns on or off.
    /// Skipped while SPACE is held, since the template already plays those sounds then.
    /// </summary>
    private void PlayPressReleaseSound(bool gloveLit, bool spaceActive)
    {
        if (gloveLit == wasLitLastFrame || spaceActive || AudioManager.instance == null)
        {
            return;
        }

        if (gloveLit)
        {
            AudioManager.instance.PlayPropActivateSound();
        }
        else
        {
            AudioManager.instance.PlayPropDeactivateSound();
        }
    }
}
