using System;
using UnityEngine;

/// <summary>Unity sensing/action adapter for the existing plain-C# DroneBrain.</summary>
public sealed class DroneAgentPilot : MonoBehaviour
{
    [SerializeField] private Transform[] patrol = Array.Empty<Transform>();
    [SerializeField] private DroneSettings settings = new DroneSettings { WatchDistance=6 };
    [SerializeField,Range(0,1)] private float health=1;
    [SerializeField,Min(.1f)] private float speed=3;
    [SerializeField,Min(.1f)] private float bodyRadius=.70f;
    [SerializeField] private Transform visual;
    [SerializeField] private NavGrid sector;
    [SerializeField] private ThreatMap sight;
    // Lets the shared Health system tell the brain how hurt the drone is, so it can flee below DroneSettings.FleeHealth.
    public void SetHealth01(float value) => health = Mathf.Clamp01(value);
    public NavGrid Sector => sector;
    public ThreatMap Sight => sight;
    public Vector3 HalfExtents => new Vector3(bodyRadius, .25f, bodyRadius);

    private Vector3[] flightPoints;
    private bool[] flightPointReady;
    private int heightGridVersion = -1;
    private float sampledHover;

    public Vector3 FlightPoint(Vector3 ground)
    {
        if (flightPoints == null || heightGridVersion != sector.BuildVersion || sampledHover != sight.DroneHeight)
        {
            flightPoints = new Vector3[sector.Width * sector.Depth];
            flightPointReady = new bool[flightPoints.Length];
            heightGridVersion = sector.BuildVersion;
            sampledHover = sight.DroneHeight;
        }
        Vector2Int cell = sector.ToCell(ground);
        int index = cell.y * sector.Width + cell.x;
        if (sector.InBounds(cell) && flightPointReady[index]) return flightPoints[index];
        Vector3 half = HalfExtents + new Vector3(0, .10f, 0);
        float height = sight.DroneHeight;
        // Sweep the full footprint upward so nearby ceilings constrain the whole aircraft.
        RaycastHit[] ceilings = Physics.BoxCastAll(ground + Vector3.up * .5f, half, Vector3.up,
            Quaternion.identity, height, ~0, QueryTriggerInteraction.Ignore);
        foreach (var ceiling in ceilings)
        {
            if (ceiling.distance <= .001f || ceiling.normal.y > -.5f ||
                ceiling.transform.IsChildOf(transform.root) ||
                ceiling.transform.GetComponentInParent<PlayerMovement>() != null) continue;
            height = Mathf.Min(height, .5f + ceiling.distance - .05f);
        }
        Vector3 point = ground + Vector3.up * height;
        if (sector.InBounds(cell))
        {
            flightPoints[index] = point;
            flightPointReady[index] = true;
        }
        return point;
    }

    public bool Tracking { get; private set; }
    // Gameplay tuning applied after setup: slower than the player's walk, and a little farther away when it shadows you.
    public void SetFlightTuning(float metresPerSecond, float watchDistance)
    {
        speed = metresPerSecond;
        settings.WatchDistance = watchDistance;
    }

    public void AssignSector(NavGrid navigation, ThreatMap visibility, float watchDistance)
    {
        sector = navigation;
        sight = visibility;
        settings.WatchDistance = watchDistance;
        speed = 6.5f;
    }

    private DroneEncounter encounter;
    private DroneBrain brain;
    private DroneGunfire gunfire;
    private Vector2Int blockedFlightCell;
    private float avoidCellUntil;
    private AgentAction action;
    private Vector3[] path=Array.Empty<Vector3>();
    private int waypoint;
    private float nextThink, lastSeen=float.NegativeInfinity;
    private Vector3 lastKnown;
    private readonly RaycastHit[] hits=new RaycastHit[32];
    public string Status { get; private set; }="waiting";
    public int AlertCount { get; private set; }
    public float BodyRadius => bodyRadius;
    public float TravelledDistance { get; private set; }
    public Vector3 PlannedTarget => action.Target;
    public int RemainingWaypoints => Math.Max(0, path.Length - waypoint);
    public void Configure(Transform model,Transform[] route) { visual=model;patrol=route; }

    public void Initialise(DroneEncounter owner)
    {
        brain?.Dispose();encounter=owner;
        gunfire = GetComponent<DroneGunfire>();
        if (gunfire != null)
        {
            settings.MinimumWatchRange = gunfire.MinimumRange + .25f;
            settings.MaximumWatchRange = Mathf.Max(settings.MinimumWatchRange, gunfire.Range * .73f);
        }
        var points=new Vector3[patrol.Length];for(int i=0;i<points.Length;i++)points[i]=patrol[i].position;
        avoidCellUntil = 0f;
        brain=new DroneBrain(new DroneGridView(sector,sight,
            cell => (Time.time >= avoidCellUntil || cell != blockedFlightCell ||
                     cell == sector.ToCell(transform.position)) && owner.FlightCellAvailable(this, cell)),sector.Width,sector.Depth,
            sector.CellSize,points,null,settings);
        sight.SetFlightPointSampler(FlightPoint);
        sight.RefreshMap();
        nextThink=0;lastSeen=float.NegativeInfinity;AlertCount=0;path=Array.Empty<Vector3>();
    }

    private void Update()
    {
        if(brain==null)return;
        if(Time.time>=nextThink)
        {
            nextThink=Time.time+.25f;
            bool seen = encounter.PlayerInSector(this) && sight.CanSeePlayerFrom(transform.position, 25);
            if (seen && gunfire != null) seen = gunfire.HasLiveSight(encounter.Player);
            Tracking = seen;
            if(seen){lastSeen=Time.time;lastKnown=encounter.Player.position;}
            var percept=new Percept {SelfPosition=transform.position,SelfHealth01=health,CanSeePlayer=seen,
                PlayerPosition=seen?encounter.Player.position:Vector3.zero,
                PlayerForward=seen?encounter.PlayerEyes.forward:Vector3.zero,
                LastKnownPlayerPos=lastKnown,TimeSinceSeen=Time.time-lastSeen,TimeNow=Time.time};
            action=brain.Decide(percept);Status=action.Reason;
            if(!ReferenceEquals(path,action.Path))
            {
                path=action.Path??Array.Empty<Vector3>();waypoint=0;
                // A route begins at its current grid cell. Do not repeatedly backtrack to that centre.
                if(path.Length>1)waypoint=1;
            }
            if(action.Broadcast&&seen){AlertCount++;encounter.Broadcast(percept.PlayerPosition);}
            Animator animator=visual!=null?visual.GetComponent<Animator>():null;
            if(animator!=null)animator.SetBool("isAlive",health>0);
        }
        if(health<=0 || action.Type==ActionType.Idle || waypoint>=path.Length)return;
        float budget = speed * Time.deltaTime;
        while (budget > 0 && waypoint < path.Length)
        {
            Vector3 destination = FlightPoint(path[waypoint]);
            // Descend before passing beneath a lower ceiling.
            if (transform.position.y > destination.y + .05f)
                destination = new Vector3(transform.position.x, destination.y, transform.position.z);
            // Clear the ceiling edge with the entire aircraft before climbing into open space.
            else if (destination.y > transform.position.y + .05f &&
                     Vector3.ProjectOnPlane(destination - transform.position, Vector3.up).sqrMagnitude > .0001f)
                destination.y = transform.position.y;
            Vector3 delta=destination-transform.position;
            if(delta.sqrMagnitude < .0001f){waypoint++;continue;}
            float distance=Mathf.Min(budget,delta.magnitude);
            Vector3 direction=delta.normalized;
            int count=Physics.BoxCastNonAlloc(transform.position,HalfExtents,direction,hits,Quaternion.identity,distance+.03f,~0,QueryTriggerInteraction.Ignore);
            RaycastHit[] candidates=hits;
            if(count==hits.Length){candidates=Physics.BoxCastAll(transform.position,HalfExtents,direction,Quaternion.identity,distance+.03f,~0,QueryTriggerInteraction.Ignore);count=candidates.Length;}
            for(int i=0;i<count;i++)
            {
                Transform hit=candidates[i].transform;
                if(hit==transform||hit.IsChildOf(transform))continue;
                blockedFlightCell = sector.ToCell(path[waypoint]);
                avoidCellUntil = Time.time + 1.25f;
                nextThink = Mathf.Min(nextThink, Time.time + .1f);
                Status = "Rerouting around " + hit.name;
                return;
            }
            transform.position+=direction*distance;
            TravelledDistance += distance;
            budget -= distance;
            Vector3 flat=Vector3.ProjectOnPlane(direction,Vector3.up);
            if(flat.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(flat),120 * distance / speed);
        }
    }
    private void OnDisable(){brain?.Dispose();brain=null;if(sight!=null)sight.SetFlightPointSampler(null);}
    private void OnDrawGizmosSelected()
    {
        Gizmos.color=Color.magenta;
        for(int i=1;i<path.Length;i++)Gizmos.DrawLine(FlightPoint(path[i-1]),FlightPoint(path[i]));
        Gizmos.DrawWireCube(transform.position,HalfExtents*2);
    }
}
