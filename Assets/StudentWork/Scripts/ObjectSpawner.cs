using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Spawns good objects and garlic from the audience and throws them at the player.
///
/// Spawn locations:
/// - If Spawn Points has entries (Jake's level), objects spawn from those.
/// - If Spawn Points is empty, a temporary ring of points is generated around
///   the player so the game can be tested before the level exists.
///
/// Difficulty ramps over the round: objects spawn faster and fly faster
/// as the timer runs down.
/// </summary>
public class ObjectSpawner : MonoBehaviour
{
    [Header("Prefabs")]

    // Prefabs with ThrownObject set to Good (onion, potato, bell pepper, etc.).
    // One is picked at random for each good throw.
    public List<ThrownObject> goodPrefabs = new List<ThrownObject>();

    // Prefabs with ThrownObject set to Bad (garlic).
    // One is picked at random for each garlic throw.
    public List<ThrownObject> badPrefabs = new List<ThrownObject>();

    [Header("Target")]

    // Where every object flies toward. Usually the player's center point.
    public Transform playerTarget;

    [Header("Spawn Points (from Level Design)")]

    // Drag Jake's spawn point Transforms here once the level is built.
    // Audience members (skeletons) can be dragged in directly as spawn points.
    // Leave empty to use the temporary ring below.
    public List<Transform> spawnPoints = new List<Transform>();

    // Height added to each assigned spawn point, so objects leave from an audience
    // member's hands instead of their feet. Does not affect the temporary ring.
    public float spawnHeightOffset = 1.5f;

    [Header("Temporary Ring (used only if Spawn Points is empty)")]

    // How many temporary spawn points to create.
    public int ringPointCount = 8;

    // Distance from the player to the temporary spawn points.
    public float ringRadius = 8f;

    // Height of the temporary spawn points.
    public float ringHeight = 1.5f;

    // How much of a circle the audience covers, in degrees.
    // 360 = all the way around the player, 180 = only in front.
    [Range(10f, 360f)]
    public float ringArcDegrees = 180f;

    // Which way the center of the arc faces, in degrees around the Y axis.
    // 0 = +Z (forward in the scene).
    public float ringFacingDegrees = 0f;

    [Header("Spawn Timing")]

    // Wait range between spawns at the start of the round, in seconds.
    public float minSpawnInterval = 1.2f;
    public float maxSpawnInterval = 2.0f;

    // At the end of the round, intervals are multiplied by this value.
    // 0.5 = objects spawn twice as often by the end.
    [Range(0.1f, 1f)]
    public float intervalMultiplierAtEnd = 0.5f;

    // Upper limit on how many objects can be in the air at once.
    public int maxActiveObjects = 6;

    [Header("Object Mix")]

    // Chance that a spawned object is garlic, from 0 to 1.
    [Range(0f, 1f)]
    public float garlicChance = 0.35f;

    // Prevents more than this many garlic spawns in a row, so it stays fair.
    public int maxGarlicInARow = 2;

    [Header("Throw Settings")]

    // Speed range at the start of the round.
    public float minThrowSpeed = 3f;
    public float maxThrowSpeed = 4.5f;

    // At the end of the round, speeds are multiplied by this value.
    public float speedMultiplierAtEnd = 1.5f;

    // Arc height range for each throw.
    public float minArcHeight = 0.75f;
    public float maxArcHeight = 2f;

    [Header("Organization")]

    // Spawned objects are parented here to keep the Hierarchy clean.
    // If empty, one is created automatically.
    public Transform spawnedObjectsParent;

    // Objects currently in the air.
    private readonly List<ThrownObject> activeObjects = new List<ThrownObject>();

    // Spawn points actually used this round (Jake's or the temporary ring).
    private readonly List<Transform> activeSpawnPoints = new List<Transform>();

    // Counts down to the next spawn.
    private float spawnTimer;

    // Round length when the scene started, used to measure round progress.
    private float startingRoundTime;

    // Last spawn point used, so the same one is not picked twice in a row.
    private int lastSpawnIndex = -1;

    // How many garlic have spawned in a row.
    private int garlicStreak;

    // Prevents the missing-setup warning from repeating every frame.
    private bool hasWarnedAboutSetup;

    // Builds the spawn point list and records the starting round length.
    void Start()
    {
        if (spawnedObjectsParent == null)
        {
            spawnedObjectsParent = new GameObject("--- SPAWNED OBJECTS ---").transform;
        }

        BuildSpawnPoints();

        if (GameManager.instance != null)
        {
            startingRoundTime = Mathf.Max(GameManager.instance.roundTime, 0.01f);
        }

        spawnTimer = GetNextInterval();
    }

    // Counts down and spawns objects while the round is running.
    void Update()
    {
        if (GameManager.instance == null || !GameManager.instance.gameRunning)
        {
            return;
        }

        if (!IsSetUpCorrectly())
        {
            return;
        }

        // Forget objects that were caught or missed.
        activeObjects.RemoveAll(obj => obj == null);

        spawnTimer -= Time.deltaTime;

        if (spawnTimer > 0f)
        {
            return;
        }

        if (activeObjects.Count < maxActiveObjects)
        {
            SpawnObject();
        }

        spawnTimer = GetNextInterval();
    }

    /// <summary>
    /// Uses Jake's spawn points if any are assigned.
    /// Otherwise creates a temporary ring of points around the player for testing.
    /// </summary>
    private void BuildSpawnPoints()
    {
        activeSpawnPoints.Clear();

        foreach (Transform point in spawnPoints)
        {
            if (point != null)
            {
                activeSpawnPoints.Add(point);
            }
        }

        if (activeSpawnPoints.Count > 0)
        {
            return;
        }

        Vector3 center = playerTarget != null ? playerTarget.position : Vector3.zero;
        Transform ringParent = new GameObject("TEMP_SpawnRing (replace with Level Design)").transform;
        ringParent.SetParent(transform);

        for (int i = 0; i < ringPointCount; i++)
        {
            Transform point = new GameObject("TEMP_SpawnPoint_" + i).transform;
            point.SetParent(ringParent);
            point.position = GetRingPosition(center, i);

            activeSpawnPoints.Add(point);
        }

        Debug.Log("ObjectSpawner: no spawn points assigned, using a temporary ring of " + ringPointCount + ".");
    }

    /// <summary>
    /// Returns the world position of one temporary ring point.
    /// Points are spread evenly across the arc, centered on Ring Facing Degrees.
    /// </summary>
    private Vector3 GetRingPosition(Vector3 center, int index)
    {
        float step;
        float startAngle;

        if (ringArcDegrees >= 360f)
        {
            step = 360f / Mathf.Max(ringPointCount, 1);
            startAngle = ringFacingDegrees;
        }
        else
        {
            step = ringPointCount > 1 ? ringArcDegrees / (ringPointCount - 1) : 0f;
            startAngle = ringFacingDegrees - ringArcDegrees * 0.5f;
        }

        float angle = (startAngle + step * index) * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * ringRadius;

        return new Vector3(center.x + offset.x, ringHeight, center.z + offset.z);
    }

    /// <summary>
    /// Picks a type and spawn point, creates the object, and sets up its throw.
    /// </summary>
    private void SpawnObject()
    {
        if (activeSpawnPoints.Count == 0)
        {
            return;
        }

        bool spawnGarlic = Random.value < garlicChance && garlicStreak < maxGarlicInARow;
        garlicStreak = spawnGarlic ? garlicStreak + 1 : 0;

        ThrownObject prefab = PickRandom(spawnGarlic ? badPrefabs : goodPrefabs);

        if (prefab == null)
        {
            return;
        }

        Transform spawnPoint = activeSpawnPoints[GetSpawnIndex()];
        Vector3 spawnPosition = spawnPoint.position + Vector3.up * GetHeightOffset(spawnPoint);

        ThrownObject thrown = Instantiate(prefab, spawnPosition, Random.rotation, spawnedObjectsParent);

        // These are set before the object's Start runs, so its throw uses them.
        float speedMultiplier = Mathf.Lerp(1f, speedMultiplierAtEnd, GetRoundProgress());

        thrown.target = playerTarget;
        thrown.speed = Random.Range(minThrowSpeed, maxThrowSpeed) * speedMultiplier;
        thrown.arcHeight = Random.Range(minArcHeight, maxArcHeight);

        activeObjects.Add(thrown);
    }

    /// <summary>
    /// Checks that the prefab lists and Player Target are filled in.
    /// Prints one warning listing anything missing, so empty slots are easy to spot.
    /// </summary>
    private bool IsSetUpCorrectly()
    {
        bool missingGood = goodPrefabs.Count == 0 || goodPrefabs.Contains(null);
        bool missingBad = badPrefabs.Count == 0 || badPrefabs.Contains(null);
        bool missingTarget = playerTarget == null;

        if (!missingGood && !missingBad && !missingTarget)
        {
            return true;
        }

        if (!hasWarnedAboutSetup)
        {
            hasWarnedAboutSetup = true;

            string problems = "";

            if (missingGood) problems += " Good Prefabs is empty or has an empty slot.";
            if (missingBad) problems += " Bad Prefabs is empty or has an empty slot.";
            if (missingTarget) problems += " Player Target is not assigned.";

            Debug.LogWarning("ObjectSpawner is not spawning:" + problems, this);
        }

        return false;
    }

    /// <summary>
    /// Returns a random prefab from a list, or null if the list is empty.
    /// </summary>
    private ThrownObject PickRandom(List<ThrownObject> prefabs)
    {
        if (prefabs.Count == 0)
        {
            return null;
        }

        return prefabs[Random.Range(0, prefabs.Count)];
    }

    /// <summary>
    /// Returns the height offset for a spawn point.
    /// Assigned points (audience members) get the offset; temporary ring points do not.
    /// </summary>
    private float GetHeightOffset(Transform spawnPoint)
    {
        return spawnPoints.Contains(spawnPoint) ? spawnHeightOffset : 0f;
    }

    /// <summary>
    /// Picks a random spawn point, avoiding the one used last time when possible.
    /// </summary>
    private int GetSpawnIndex()
    {
        if (activeSpawnPoints.Count == 1)
        {
            return 0;
        }

        int index = Random.Range(0, activeSpawnPoints.Count);

        if (index == lastSpawnIndex)
        {
            index = (index + 1) % activeSpawnPoints.Count;
        }

        lastSpawnIndex = index;

        return index;
    }

    /// <summary>
    /// Returns a random wait before the next spawn, shortened as the round goes on.
    /// </summary>
    private float GetNextInterval()
    {
        float multiplier = Mathf.Lerp(1f, intervalMultiplierAtEnd, GetRoundProgress());

        return Random.Range(minSpawnInterval, maxSpawnInterval) * multiplier;
    }

    /// <summary>
    /// Returns how far through the round we are, from 0 (start) to 1 (end).
    /// </summary>
    private float GetRoundProgress()
    {
        if (GameManager.instance == null || startingRoundTime <= 0f)
        {
            return 0f;
        }

        return Mathf.Clamp01(1f - GameManager.instance.roundTime / startingRoundTime);
    }

    // Draws spawn points and their lines to the player in the Scene view.
    void OnDrawGizmos()
    {
        Vector3 center = playerTarget != null ? playerTarget.position : Vector3.zero;

        Gizmos.color = Color.yellow;

        if (Application.isPlaying)
        {
            foreach (Transform point in activeSpawnPoints)
            {
                if (point != null)
                {
                    Vector3 position = point.position + Vector3.up * GetHeightOffset(point);

                    Gizmos.DrawWireSphere(position, 0.3f);
                    Gizmos.DrawLine(position, center);
                }
            }

            return;
        }

        bool hasAssignedPoints = false;

        foreach (Transform point in spawnPoints)
        {
            if (point != null)
            {
                hasAssignedPoints = true;

                Vector3 position = point.position + Vector3.up * spawnHeightOffset;

                Gizmos.DrawWireSphere(position, 0.3f);
                Gizmos.DrawLine(position, center);
            }
        }

        if (hasAssignedPoints)
        {
            return;
        }

        // Preview the temporary ring before pressing Play.
        Gizmos.color = new Color(1f, 0.6f, 0f);

        for (int i = 0; i < ringPointCount; i++)
        {
            Vector3 position = GetRingPosition(center, i);

            Gizmos.DrawWireSphere(position, 0.3f);
            Gizmos.DrawLine(position, center);
        }
    }
}
