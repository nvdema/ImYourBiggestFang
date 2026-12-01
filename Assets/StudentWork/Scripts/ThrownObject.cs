using System;
using UnityEngine;

/// <summary>
/// An object thrown by the audience toward the player.
///
/// Good objects (flowers / vegetables) add points when caught.
/// Bad objects (garlic) remove points when caught.
///
/// The object flies from wherever it was spawned toward a target point,
/// with an optional arc so it looks thrown. A catch only counts while the
/// player is catching: SPACE is held, or the glove LEDs are lit (button held).
///
/// This script does not care where it spawns. Jake's spawn points and the
/// spawner (Checkpoint 3) will decide that.
/// </summary>
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
public class ThrownObject : MonoBehaviour
{
    /// <summary>
    /// The two kinds of thrown objects.
    /// </summary>
    public enum ObjectType
    {
        Good,
        Bad
    }

    // Other scripts (UI feedback, effects, audio) can listen for these
    // without this script needing to know about them.
    // Example: ThrownObject.OnObjectCaught += HandleCaught;
    public static event Action<ThrownObject> OnObjectCaught;
    public static event Action<ThrownObject> OnObjectMissed;

    [Header("Object Type")]

    // Good = +points when caught. Bad = -points when caught.
    public ObjectType objectType = ObjectType.Good;

    // How many points this object is worth.
    // Good objects add this, Bad objects subtract it.
    public int pointValue = 1;

    [Header("Movement")]

    // Where the object flies toward. Usually the player's center point.
    // If this is empty, Fallback Target Point is used instead.
    public Transform target;

    // World position used when no target Transform is assigned.
    public Vector3 fallbackTargetPoint = new Vector3(0f, 1f, 0f);

    // Travel speed in units per second.
    public float speed = 4f;

    // How high the throw arcs above a straight line at its midpoint.
    // Set to 0 for a straight throw.
    public float arcHeight = 1.5f;

    // How far past the target the object keeps flying before it counts as missed.
    // This gives the player a little extra room to catch it.
    public float overshootDistance = 1.5f;

    // Spins the object while it flies, purely for looks.
    public Vector3 spinSpeed = new Vector3(0f, 180f, 90f);

    [Header("Feedback (optional)")]

    // Optional effect spawned where the object is caught (particles, popup, etc.).
    public GameObject catchEffectPrefab;

    // Where the throw started.
    private Vector3 startPosition;

    // Where the throw ends, including the overshoot past the target.
    private Vector3 endPosition;

    // Total travel distance from start to end.
    private float travelDistance;

    // Progress along the throw, from 0 (start) to 1 (end).
    private float progress;

    // Prevents the object from being scored twice.
    private bool resolved;

    // Sets up the collider and Rigidbody so trigger catches work without physics pushing anything.
    void Awake()
    {
        Collider col = GetComponent<Collider>();
        col.isTrigger = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    // Records the throw path when the object appears.
    void Start()
    {
        BeginThrow();
    }

    /// <summary>
    /// Calculates the throw path from the current position to the target.
    /// The spawner can call this again after changing the target or speed.
    /// </summary>
    public void BeginThrow()
    {
        startPosition = transform.position;

        Vector3 targetPoint = target != null ? target.position : fallbackTargetPoint;
        Vector3 direction = (targetPoint - startPosition).normalized;

        endPosition = targetPoint + direction * overshootDistance;
        travelDistance = Mathf.Max(Vector3.Distance(startPosition, endPosition), 0.01f);
        progress = 0f;
    }

    // Moves the object along its arc each frame and removes it when the throw ends.
    void Update()
    {
        if (resolved)
        {
            return;
        }

        // Clear leftover objects once the round is over.
        if (GameManager.instance != null && !GameManager.instance.gameRunning)
        {
            Destroy(gameObject);
            return;
        }

        progress += (speed * Time.deltaTime) / travelDistance;

        if (progress >= 1f)
        {
            Miss();
            return;
        }

        // Straight line from start to end, plus a curve that peaks at the midpoint.
        Vector3 straightPosition = Vector3.Lerp(startPosition, endPosition, progress);
        float arcOffset = arcHeight * 4f * progress * (1f - progress);

        transform.position = straightPosition + Vector3.up * arcOffset;
        transform.Rotate(spinSpeed * Time.deltaTime, Space.Self);
    }

    // Catches the object if the active glove touches it.
    // Stay is used so pressing the button while already touching still counts.
    private void OnTriggerStay(Collider other)
    {
        if (resolved)
        {
            return;
        }

        TrackedPropController prop = other.GetComponentInParent<TrackedPropController>();

        if (prop == null || !IsCatchActive(prop))
        {
            return;
        }

        Catch();
    }

    /// <summary>
    /// Returns true if the player is currently trying to catch.
    /// SPACE (through the template prop state) or the lit glove both count,
    /// so the template InputManager does not need to be changed.
    /// </summary>
    private bool IsCatchActive(TrackedPropController prop)
    {
        if (prop.IsActive())
        {
            return true;
        }

        return GloveTrackingSensor.instance != null && GloveTrackingSensor.instance.IsGloveLit();
    }

    /// <summary>
    /// Applies the score and sound for a catch, then removes the object.
    /// </summary>
    private void Catch()
    {
        resolved = true;

        int scoreChange = objectType == ObjectType.Good ? pointValue : -pointValue;

        if (GameManager.instance != null)
        {
            GameManager.instance.AddScore(scoreChange);
        }

        if (AudioManager.instance != null)
        {
            if (objectType == ObjectType.Good)
            {
                AudioManager.instance.PlayScoreSound();
            }
            else
            {
                AudioManager.instance.PlayDangerSound();
            }
        }

        if (catchEffectPrefab != null)
        {
            Instantiate(catchEffectPrefab, transform.position, Quaternion.identity);
        }

        OnObjectCaught?.Invoke(this);

        Destroy(gameObject);
    }

    /// <summary>
    /// Removes the object when it flies past the player without being caught.
    /// Missing has no score penalty. Dodging garlic is the correct play.
    /// </summary>
    private void Miss()
    {
        resolved = true;

        OnObjectMissed?.Invoke(this);

        Destroy(gameObject);
    }

    // Draws the throw path in the Scene view so it is easy to check trajectories.
    void OnDrawGizmosSelected()
    {
        Vector3 from = Application.isPlaying ? startPosition : transform.position;
        Vector3 to = target != null ? target.position : fallbackTargetPoint;

        Gizmos.color = objectType == ObjectType.Good ? Color.green : Color.red;

        Vector3 previous = from;

        for (int i = 1; i <= 20; i++)
        {
            float t = i / 20f;
            Vector3 point = Vector3.Lerp(from, to, t) + Vector3.up * (arcHeight * 4f * t * (1f - t));

            Gizmos.DrawLine(previous, point);
            previous = point;
        }

        Gizmos.DrawWireSphere(to, 0.2f);
    }
}
