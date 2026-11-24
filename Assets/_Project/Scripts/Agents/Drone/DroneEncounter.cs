using System;
using UnityEngine;

/// <summary>Activates three drones, each with its own floor navigation and sensing.</summary>
public sealed class DroneEncounter : MonoBehaviour
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform playerEyes;
    [SerializeField] private NavGrid grid;
    [SerializeField] private ThreatMap threatMap;
    [SerializeField] private DroneAgentPilot[] drones = Array.Empty<DroneAgentPilot>();
    [SerializeField] private bool showStatus = true;
    private int floorFrame = -1;
    private float floorY;
    private Collider[] playerColliders;
    private Bounds playerBounds;
    private int boundsFrame = -1;
    public bool Activated { get; private set; }
    public Transform Player => player;
    public Transform PlayerEyes => playerEyes != null ? playerEyes : player;
    public NavGrid Grid => grid;
    public ThreatMap ThreatMap => threatMap;
    public event Action<SoundEvent> AlertEmitted;

    public void Configure(Transform body, Transform eyes, NavGrid navigation, ThreatMap threat, DroneAgentPilot[] agents)
    {
        player=body; playerEyes=eyes; grid=navigation; threatMap=threat; drones=agents;
        playerColliders = null;
        boundsFrame = -1;
    }

    private void Awake()
    {
        foreach (var drone in drones) if (drone != null) drone.gameObject.SetActive(false);
    }

    public bool IsPlayer(Collider collider) => player != null && collider != null &&
        (collider.transform == player || collider.transform.IsChildOf(player));

    // Other agents moving around the level (the medic companion, guards, dogs) must not count as walls when the
    // floor grids are built: a medic standing beside a drone's start would otherwise block the whole encounter.
    Transform[] IgnoredRoots(bool includePlayer = true)
    {
        var roots = new System.Collections.Generic.List<Transform> { transform };
        if (includePlayer && player != null) roots.Add(player);
        foreach (var medic in FindObjectsByType<Overgrowth.Medic.MedicAgent>()) roots.Add(medic.transform);
        foreach (var guard in FindObjectsByType<GuardAI>()) roots.Add(guard.transform);
        foreach (var dog in FindObjectsByType<DogBody>()) roots.Add(dog.transform);
        return roots.ToArray();
    }

    public bool Activate()
    {
        if (Activated) return false;
        if (player == null || grid == null || threatMap == null || drones.Length != 3 ||
            Array.Exists(drones, d => d == null))
        { Debug.LogError("Drone encounter needs the player, maps and exactly three assigned drones.",this); return false; }
        foreach (var drone in drones)
        {
            NavGrid sector = drone.Sector;
            if (sector == null || drone.Sight == null)
            {
                Debug.LogError("Missing floor assignment on " + drone.name, this);
                return false;
            }
            sector.SetIgnoredRoots(IgnoredRoots());
            sector.Rebuild();
            drone.Sight.SetIgnoredRoots(IgnoredRoots(false));
            drone.Sight.RefreshMap();
            if (!sector.Walkable(sector.ToCell(drone.transform.position)))
            {
                Debug.LogError("Blocked floor patrol start on " + drone.name, this);
                return false;
            }
        }
        Activated = true;
        foreach (var drone in drones)
        {
            drone.Initialise(this);
            drone.gameObject.SetActive(true);
        }
        Debug.Log("Encounter activated: three drones at three separate start markers.",this);
        return true;
    }

    public void Broadcast(Vector3 position)
    {
        var sound=new SoundEvent { Position=position,Loudness=1,Time=Time.time,Kind=SoundKind.Alert,Source=Team.Security };
        AlertEmitted?.Invoke(sound);
        // The guard branch currently exposes SoundBus.EmitSound(Vector3,float).
        // Bind once in an optional bridge when that branch joins dev; do not duplicate its bus here.
    }

    public bool PlayerInSector(DroneAgentPilot pilot)
    {
        if (floorFrame != Time.frameCount)
        {
            floorFrame = Time.frameCount;
            floorY = Physics.Raycast(player.position + Vector3.up * .2f, Vector3.down, out var hit,
                12, LayerMask.GetMask("Ground"), QueryTriggerInteraction.Ignore) ? hit.point.y : float.NaN;
        }
        NavGrid sector = pilot.Sector;
        return sector.InBounds(sector.ToCell(player.position)) && Mathf.Abs(floorY - sector.transform.position.y) < .65f;
    }

    public bool FlightCellAvailable(DroneAgentPilot self, Vector2Int cell)
    {
        NavGrid grid = self.Sector;
        // Keep the occupied start cell usable so a drone can plan its way out.
        if (cell == grid.ToCell(self.transform.position)) return true;
        Vector3 point = grid.ToWorld(cell);
        if (boundsFrame != Time.frameCount)
        {
            playerColliders ??= player.GetComponentsInChildren<Collider>();
            playerBounds = new Bounds(player.position, Vector3.zero);
            foreach (Collider collider in playerColliders)
                if (collider != null && collider.enabled && !collider.isTrigger)
                    playerBounds.Encapsulate(collider.bounds);
            boundsFrame = Time.frameCount;
        }
        Vector3 flightPoint = self.FlightPoint(point);
        float playerClearance = self.BodyRadius + grid.CellSize * .71f + .05f;
        if ((flightPoint - playerBounds.ClosestPoint(flightPoint)).sqrMagnitude < playerClearance * playerClearance)
            return false;
        foreach (DroneAgentPilot other in drones)
        {
            if (other == null || other == self || !other.gameObject.activeInHierarchy) continue;
            Vector3 offset = flightPoint - other.transform.position;
            // Include half a cell diagonal so routes leave room between cell centres.
            float clearance = self.BodyRadius + other.BodyRadius + grid.CellSize * .71f + .05f;
            if (offset.sqrMagnitude < clearance * clearance) return false;
        }
        return true;
    }

    private void OnGUI()
    {
        if(!showStatus)return;
        Matrix4x4 previous=GUI.matrix;
        float scale=Mathf.Max(.5f,Mathf.Min(Screen.width/960f,Screen.height/540f));
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        GUILayout.BeginArea(new Rect(12,12,520,150),GUI.skin.box);
        GUILayout.Label(Activated ? "Three-drone encounter active" : "Waiting for player at the airlock");
        foreach(var drone in drones) if(drone!=null)
            GUILayout.Label(drone.name+": "+(Activated ? drone.Status : "waiting at start"));
        GUILayout.EndArea();
        GUI.matrix=previous;
    }
}
