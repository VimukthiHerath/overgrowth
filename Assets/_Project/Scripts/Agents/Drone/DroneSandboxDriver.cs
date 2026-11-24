using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Member C's test harness. Presents actions/alerts; does not implement Member D's motor.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class DroneSandboxDriver : MonoBehaviour
{
    [SerializeField] private NavGrid grid;
    [SerializeField] private ThreatMap threatMap;
    [SerializeField] private Transform patrolRoot;
    [SerializeField] private DroneSettings tuning = new DroneSettings { WatchDistance = 6 };
    [SerializeField, Range(0, 1)] private float health = 1;
    [SerializeField, Min(0.1f)] private float sightRange = 20;
    [SerializeField] private bool forceLostSight = false;
    [SerializeField] private bool playAlertBeep = true;
    [SerializeField] private bool showHud = true;
    private static WatchPointClaims sessionClaims = new WatchPointClaims();
    private DroneBrain brain;
    private AgentAction lastAction;
    private float nextThink, lastSeenTime = float.NegativeInfinity;
    private Vector3 lastKnownPosition;
    private AudioClip beep;
    public AgentAction LastAction => lastAction;
    public int AlertCount { get; private set; }
    public bool CanSeePlayer { get; private set; }
    public event Action<SoundEvent> AlertEmitted;
    public event Action<AgentAction> ActionDecided;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => sessionClaims = new WatchPointClaims();

    public void Configure(NavGrid map, ThreatMap threat, Transform route)
    {
        grid = map; threatMap = threat; patrolRoot = route;
        PreviewDecision();
    }

    private List<Vector3> PatrolRoute()
    {
        var points = new List<Vector3>();
        if (patrolRoot != null)
            foreach (Transform point in patrolRoot) points.Add(point.position);
        return points;
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        Initialise();
    }

    private void Initialise()
    {
        brain?.Dispose();
        brain = null;
        AlertCount = 0;
        nextThink = 0;
        lastSeenTime = float.NegativeInfinity;
        if (grid == null || threatMap == null || threatMap.Observer == null) return;
        grid.Rebuild();
        threatMap.RefreshMap();
        brain = new DroneBrain(new DroneGridView(grid, threatMap), grid.Width, grid.Depth,
            grid.CellSize, PatrolRoute(), sessionClaims, tuning);
    }

    private void Update()
    {
        if (Time.time < nextThink) return;
        nextThink = Time.time + 0.25f;
        if (brain == null) Initialise();
        if (brain == null) return;
        if (!threatMap.IsReady) threatMap.RefreshMap();
        Percept percept = Sense(Time.time);
        lastAction = brain.Decide(percept);
        ActionDecided?.Invoke(lastAction);
        if (lastAction.Broadcast && percept.CanSeePlayer)
        {
            var sound = new SoundEvent { Position = percept.PlayerPosition, Loudness = 1,
                Time = Time.time, Kind = SoundKind.Alert, Source = Team.Security };
            AlertCount++;
            AlertEmitted?.Invoke(sound);
            if (playAlertBeep) PlayBeep();
            Debug.Log($"Drone alert #{AlertCount} at t={Time.time:F2}: player position {sound.Position}. Sandbox event; SoundBus integration pending.", this);
        }
    }

    private Percept Sense(float now)
    {
        Transform player = threatMap.Observer;
        CanSeePlayer = player != null && !forceLostSight && threatMap.CanSeePlayerFrom(transform.position, sightRange);
        if (CanSeePlayer) { lastKnownPosition = player.position; lastSeenTime = now; }
        return new Percept
        {
            SelfPosition = transform.position, SelfHealth01 = health, CanSeePlayer = CanSeePlayer,
            PlayerPosition = CanSeePlayer ? player.position : Vector3.zero,
            PlayerForward = CanSeePlayer ? player.forward : Vector3.zero,
            LastKnownPlayerPos = lastKnownPosition, TimeSinceSeen = now - lastSeenTime, TimeNow = now
        };
    }

    public void PreviewDecision()
    {
        if (Application.isPlaying || grid == null || threatMap == null || threatMap.Observer == null) return;
        grid.Rebuild();
        threatMap.RefreshMap();
        lastSeenTime = float.NegativeInfinity;
        using (var previewBrain = new DroneBrain(new DroneGridView(grid, threatMap), grid.Width, grid.Depth,
            grid.CellSize, PatrolRoute(), new WatchPointClaims(), tuning))
            lastAction = previewBrain.Decide(Sense(0));
        // Preview does not emit sounds/events or reserve a runtime watch point.
    }

    private void PlayBeep()
    {
        if (beep == null)
        {
            const int sampleRate = 22050, samples = 3307;
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
                data[i] = (float)(Math.Sin(i * 2 * Math.PI * 880 / sampleRate) * 0.2 * (1 - (double)i / samples));
            beep = AudioClip.Create("DroneAlert", samples, 1, sampleRate, false);
            beep.SetData(data, 0);
        }
        GetComponent<AudioSource>().PlayOneShot(beep);
    }

    private void OnDisable()
    {
        brain?.Dispose(); brain = null;
        if (beep != null) { Destroy(beep); beep = null; }
    }

    private void OnGUI()
    {
        if (!showHud) return;
        Matrix4x4 previousMatrix = GUI.matrix;
        float scale = Mathf.Max(0.5f, Mathf.Min(Screen.width / 960f, Screen.height / 540f));
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
        GUILayout.BeginArea(new Rect(12, 12, 490, 135), GUI.skin.box);
        GUILayout.Label("Member C: drone decisions");
        GUILayout.Label(lastAction.Reason ?? "Waiting for grid and player reference");
        GUILayout.Label($"Player visible: {CanSeePlayer} | Health: {health:P0} | Alerts: {AlertCount}");
        GUILayout.Label($"Planned path: {lastAction.Path?.Length ?? 0} points (magenta in Scene view)");
        GUILayout.Label("Sandbox decisions only; shared movement and guard sound connection pending.");
        GUILayout.EndArea();
        GUI.matrix = previousMatrix;
    }

    private void OnDrawGizmos()
    {
        if (lastAction.Path == null || lastAction.Path.Length == 0) return;
        float hover = threatMap == null ? 3.5f : threatMap.DroneHeight;
        Gizmos.color = Color.magenta;
        for (int i = 1; i < lastAction.Path.Length; i++)
            Gizmos.DrawLine(lastAction.Path[i - 1] + Vector3.up * hover, lastAction.Path[i] + Vector3.up * hover);
        Gizmos.DrawWireSphere(lastAction.Target + Vector3.up * hover, 0.35f);
    }
}
