using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

namespace Overgrowth.Medic
{
    [RequireComponent(typeof(NavMeshAgent), typeof(MedicHealth))]
    public sealed class MedicAgent : MonoBehaviour
    {
        public Transform followTarget;
        [Tooltip("Use the player escort policy instead of general ally triage.")]
        public bool playerSupport;
        [Min(0.5f)] public float minimumFollowRadius = 2f;
        [Min(0.5f)] public float maximumFollowRadius = 4f;
        [Range(0f, 1f)] public float healCap = 0.75f;
        [Range(0f, 1f)] public float criticalHealth = 0.35f;
        [FormerlySerializedAs("droneRadius"), Min(1f)] public float defenseRadius = 12f;
        [Min(0.1f)] public float suppressCooldown = 1.5f;
        public int SupportShots { get; private set; }
        float nextSuppress;
        float treatmentToolReadyAt;
        MedicEquipment equipment;
        NavMeshPath doorPath;

        [Min(0.1f)] public float decisionInterval = 0.25f;
        [Min(1f)] public float sensingRadius = 25f;
        [Min(0.5f)] public float followDistance = 3f;
        [Min(0.5f)] public float healRange = 2.5f;
        [Min(0.1f)] public float healAmount = 25f;
        [Min(0.1f)] public float healCooldown = 3f;
        [Min(1f)] public float retreatDistance = 8f;
        [Range(0f, 0.3f)] public float switchMargin = 0.06f;
        [Tooltip("World geometry only. Exclude character layers and triggers.")]
        public LayerMask obstructionMask = 1;
        public MedicAction CurrentAction { get; private set; }
        public MedicHealth HealTarget { get; private set; }
        public float HealScore { get; private set; }
        public float FollowScore { get; private set; }
        public float RetreatScore { get; private set; }
        public float Danger { get; private set; }
        public string NavigationStatus { get; private set; } = "Waiting";
        public int TreatmentsGiven { get; private set; }

        NavMeshAgent navigation;
        MedicHealth health;
        NavMeshPath scratch;
        float nextDecision;
        float nextHeal;
        Collider blockedBy;
        Vector3 detourGoal;
        float detourUntil;
        readonly RaycastHit[] movementHits = new RaycastHit[16];
        readonly RaycastHit[] sightHits = new RaycastHit[32];
        readonly Collider[] muzzleContacts = new Collider[8];
        bool CanNavigate => navigation != null && navigation.enabled && navigation.isOnNavMesh;

        void Awake()
        {
            navigation = GetComponent<NavMeshAgent>();
            health = GetComponent<MedicHealth>();
            scratch = new NavMeshPath();
            doorPath = new NavMeshPath();
            equipment = GetComponent<MedicEquipment>();
            // Apply the agent's proposed steps only after checking live geometry.
            navigation.updatePosition = false;
        }

        void OnEnable() => health.Changed += OnHealthChanged;

        void OnHealthChanged(float remaining)
        {
            if (remaining > 0f) return;
            Stop();
            CurrentAction = MedicAction.Idle;
            HealTarget = null;
        }

        void Update()
        {
            if (!health.IsAlive) { Stop(); CurrentAction = MedicAction.Idle; HealTarget = null; return; }
            if (Time.time < nextDecision) return;
            nextDecision = Time.time + Mathf.Max(0.1f, decisionInterval);
            if (playerSupport) DecidePlayerSupport();
            else Decide();
        }

        void LateUpdate()
        {
            if (!CanNavigate || !health.IsAlive)
                return;

            Vector3 next = navigation.nextPosition;
            Vector3 delta = next - transform.position;
            if (delta.sqrMagnitude < 0.000001f)
                return;

            if (!MovementBlocked(delta, out var blocker))
            {
                transform.position = next;
                return;
            }

            // Carving updates asynchronously. Never take a step into a solid
            // collider while waiting for the navigation system to reroute.
            navigation.nextPosition = transform.position;
            blockedBy = blocker;
            detourUntil = 0f;
            Stop();
            nextDecision = Mathf.Min(nextDecision, Time.time + .08f);
            NavigationStatus = "Checking a route around the obstacle";
        }

        bool MovementBlocked(Vector3 delta, out Collider blocker)
        {
            blocker = null;
            if (Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude < 0.000001f)
                return false;

            float radius = navigation.radius * 0.9f;
            Vector3 lower = transform.position + Vector3.up * (radius + 0.25f);
            Vector3 upper = transform.position + Vector3.up * Mathf.Max(radius + 0.25f, navigation.height - radius);
            int count = Physics.CapsuleCastNonAlloc(lower, upper, radius, delta.normalized, movementHits,
                delta.magnitude + 0.02f, obstructionMask, QueryTriggerInteraction.Ignore);

            if (count == movementHits.Length)
                return true;

            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = movementHits[i];
                if (!hit.transform.IsChildOf(transform) && hit.normal.y < 0.6f && hit.distance < closest)
                {
                    closest = hit.distance;
                    blocker = hit.collider;
                }
            }

            return blocker != null;
        }

        void OnDisable()
        {
            if (health != null) health.Changed -= OnHealthChanged;
            Stop(); CurrentAction = MedicAction.Idle; HealTarget = null;
        }

        float DangerAt(Vector3 position)
        {
            float survival = 1f;
            foreach (var threat in MedicThreat.Active)
                if (threat != null) survival *= 1f - threat.DangerAt(position, health.team);
            return 1f - survival;
        }

        bool HasSight(Transform target) => HasSight(transform.position, target, 1.2f);

        bool HasSight(Vector3 from, Transform target, float targetHeight)
        {
            if (target == transform) return true;
            return ClearSight(from + Vector3.up * 1.2f, target.position + Vector3.up * targetHeight, target);
        }

        bool ClearSight(Vector3 origin, Vector3 destination, Transform target)
        {
            Vector3 delta = destination - origin;
            int count = Physics.RaycastNonAlloc(origin, delta.normalized, sightHits, delta.magnitude,
                obstructionMask, QueryTriggerInteraction.Ignore);
            if (count == sightHits.Length) return false; // Saturation cannot establish clear visibility.
            for (int i = 0; i < count; i++)
            {
                Transform hit = sightHits[i].transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(target)) return false;
            }
            return true;
        }

        bool PathTo(Vector3 position, out Vector3 destination, out float length)
        {
            destination = position;
            length = 0f;
            if (!CanNavigate || !NavMesh.SamplePosition(position, out var hit, 2f, navigation.areaMask)) return false;
            // Do not mistake a different storey or a distant island for the target's location.
            if (Mathf.Abs(hit.position.y - position.y) > 1.5f) return false;
            if (!CalculateAgentPath(hit.position) || scratch.status != NavMeshPathStatus.PathComplete) return false;
            length = PathLength(scratch);
            destination = hit.position;
            return true;
        }

        bool CalculateAgentPath(Vector3 target)
        {
            if (scratch == null) scratch = new NavMeshPath();
            bool found;
            try { found = navigation.CalculatePath(target, scratch); }
            catch (System.NullReferenceException)
            {
                // Unity occasionally throws from inside the agent's own CalculatePath; fall back to the static query.
                found = NavMesh.CalculatePath(navigation.nextPosition, target, navigation.areaMask, scratch);
            }
            return found;
        }

        float ScorePatient(MedicHealth patient)
        {
            if (patient == null || !patient.isActiveAndEnabled || !patient.IsAlive || patient.team != health.team ||
                Vector3.Distance(transform.position, patient.transform.position) > sensingRadius) return 0f;
            float distance = 0f;
            if (patient != health && !PathTo(patient.transform.position, out _, out distance)) return 0f;
            return MedicUtility.Heal(patient.Fraction, distance, DangerAt(patient.transform.position), Time.time >= nextHeal);
        }

        void Decide()
        {
            Danger = DangerAt(transform.position);
            RetreatScore = MedicUtility.Retreat(Danger, health.Fraction);
            HealScore = 0f;
            MedicHealth bestPatient = null;
            foreach (var patient in MedicHealth.Active)
            {
                float score = ScorePatient(patient);
                if (score > HealScore) { HealScore = score; bestPatient = patient; }
            }
            FollowScore = 0f;
            if (followTarget != null && followTarget.gameObject.activeInHierarchy)
            {
                var leaderHealth = followTarget.GetComponent<MedicHealth>();
                if ((leaderHealth == null || leaderHealth.IsAlive) && PathTo(followTarget.position, out _, out float distance))
                    FollowScore = MedicUtility.Follow(distance, followDistance);
            }
            var action = MedicAction.Idle;
            float best = 0f;
            if (FollowScore > best) { best = FollowScore; action = MedicAction.Follow; }
            if (HealScore > best) { best = HealScore; action = MedicAction.Heal; }
            if (RetreatScore > best) { best = RetreatScore; action = MedicAction.Retreat; }

            float previous = CurrentAction == MedicAction.Heal ? ScorePatient(HealTarget) :
                CurrentAction == MedicAction.Follow ? FollowScore :
                CurrentAction == MedicAction.Retreat ? RetreatScore : 0f;
            bool sameChoice = action == CurrentAction && (action != MedicAction.Heal || bestPatient == HealTarget);
            if (!sameChoice && !MedicUtility.ShouldSwitch(best, previous, switchMargin))
            { action = CurrentAction; bestPatient = HealTarget; }
            CurrentAction = action;
            HealTarget = action == MedicAction.Heal ? bestPatient : null;

            switch (action)
            {
                case MedicAction.Heal: Treat(); break;
                case MedicAction.Follow: Move(followTarget.position, followDistance); break;
                case MedicAction.Retreat: Retreat(); break;
                default: Stop(); break;
            }
        }

        void DecidePlayerSupport()
        {
            if (followTarget == null)
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null)
                    followTarget = player.transform;
            }

            var patient = followTarget != null ? followTarget.GetComponent<IMedicVitality>() : null;
            if (patient == null || !followTarget.gameObject.activeInHierarchy || !patient.IsAlive)
            {
                CurrentAction = MedicAction.Idle;
                Stop();
                return;
            }

            float dose = MedicUtility.TreatmentAmount(patient.Current, patient.Maximum, healCap, healAmount);
            float distance = PlanarDistance(transform.position, followTarget.position);
            float maxRadius = Mathf.Max(minimumFollowRadius + 0.25f, maximumFollowRadius);
            float treatmentRadius = Mathf.Clamp(healRange, minimumFollowRadius + 0.15f, maxRadius);
            bool sameHeight = Mathf.Abs(transform.position.y - followTarget.position.y) <= 1.5f;
            bool inBand = distance >= minimumFollowRadius && distance <= maxRadius && sameHeight;
            bool canSeePlayer = HasSight(transform.position, followTarget, 0f);
            bool canTreat = inBand && distance <= treatmentRadius && canSeePlayer;

            // A nearby player can be on the opposite side of a closed door.
            // Check reachability before treating that proximity as a valid escort position.
            if (!canSeePlayer && !PathTo(followTarget.position, out _, out _) && TryReachPlayerDoor())
            {
                CurrentAction = MedicAction.Follow;
                return;
            }

            var enemy = inBand && canSeePlayer && MedicUtility.NeedsDefense(patient.Current / patient.Maximum, criticalHealth)
                ? FindThreatToPlayer() : null;
            bool defend = enemy != null;
            if (defend && Time.time >= nextSuppress && enemy.TakeSupportHit())
            {
                SupportShots++;
                nextSuppress = Time.time + suppressCooldown;
                if (equipment != null)
                {
                    equipment.FireAt(enemy.transform, enemy.AimPoint);
                    treatmentToolReadyAt = Time.time + 0.35f;
                }
            }

            if (dose > 0f && canTreat && Time.time >= nextHeal && Time.time >= treatmentToolReadyAt && patient.Heal(dose) > 0f)
            {
                TreatmentsGiven++;
                nextHeal = Time.time + healCooldown;
                equipment?.Treat(followTarget);
            }

            bool seekingTreatment = dose > 0f && Time.time >= nextHeal && !canTreat;
            if (!inBand || seekingTreatment || !canSeePlayer)
            {
                MoveWithinBand(seekingTreatment ? treatmentRadius - 0.12f : (minimumFollowRadius + maxRadius) * 0.5f,
                    maxRadius, seekingTreatment || !canSeePlayer);
                CurrentAction = defend ? MedicAction.DefendAndHeal : MedicAction.Follow;
            }
            else
            {
                Stop();
                CurrentAction = defend ? MedicAction.DefendAndHeal : dose > 0f ? MedicAction.Heal : MedicAction.Idle;
            }
        }

        MedicCombatTarget FindThreatToPlayer()
        {
            Vector3 muzzle = equipment != null ? equipment.WeaponOrigin : transform.position + Vector3.up * 1.2f;
            int count = Physics.OverlapSphereNonAlloc(muzzle, .035f, muzzleContacts, obstructionMask, QueryTriggerInteraction.Ignore);
            if (count == muzzleContacts.Length) return null;
            for (int i = 0; i < count; i++)
                if (!muzzleContacts[i].transform.IsChildOf(transform)) return null;

            MedicCombatTarget nearest = null;
            float closestToPlayer = defenseRadius * defenseRadius;
            foreach (var enemy in MedicCombatTarget.Active)
            {
                if (enemy == null || !enemy.CanTakeSupportDamage ||
                    (enemy.AimPoint - muzzle).sqrMagnitude > defenseRadius * defenseRadius)
                    continue;

                float distance = (enemy.AimPoint - followTarget.position).sqrMagnitude;
                if (distance < closestToPlayer && ClearSight(muzzle, enemy.AimPoint, enemy.transform))
                {
                    nearest = enemy;
                    closestToPlayer = distance;
                }
            }
            return nearest;
        }

        void MoveWithinBand(float radius, float maximum, bool needsSight)
        {
            Vector3 radial = Vector3.ProjectOnPlane(transform.position - followTarget.position, Vector3.up);
            radial = radial.sqrMagnitude > 0.01f ? radial.normalized : -followTarget.forward;
            Vector3 bestPoint = default;
            float bestLength = float.PositiveInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, i * 45f, 0f) * radial * radius;
                if (!PathTo(followTarget.position + offset, out var goal, out var routeLength))
                    continue;

                float separation = PlanarDistance(goal, followTarget.position);
                if (separation < minimumFollowRadius || separation > maximum ||
                    (needsSight && (!HasSight(goal, followTarget, 0f) || separation > radius + 0.2f)))
                    continue;

                if (routeLength < bestLength)
                {
                    bestLength = routeLength;
                    bestPoint = goal;
                }
            }

            if (float.IsPositiveInfinity(bestLength))
            {
                if (TryReachPlayerDoor() || MoveToReachableEdge())
                    return;
                Stop();
                NavigationStatus = "Retrying route to player";
                return;
            }
            Move(bestPoint, 0.1f);
        }

        bool TryReachPlayerDoor()
        {
            if (!CanNavigate)
                return false;

            var filter = new NavMeshQueryFilter { agentTypeID = navigation.agentTypeID, areaMask = navigation.areaMask };
            if (!NavMesh.SamplePosition(followTarget.position, out var playerFloor, 1.5f, filter))
                return false;

            IMedicDoor bestDoor = null;
            Vector3 bestApproach = default;
            float bestLength = float.PositiveInfinity;
            foreach (var door in MedicDoorways.Active)
            {
                Vector3 centre = door.DoorwayCenter;
                Vector3 normal = door.DoorwayNormal;
                if (Mathf.Abs(centre.y - playerFloor.position.y) > 1.5f ||
                    (centre - transform.position).sqrMagnitude > sensingRadius * sensingRadius)
                    continue;

                float medicSide = Vector3.Dot(transform.position - centre, normal);
                float playerSide = Vector3.Dot(playerFloor.position - centre, normal);
                if (Mathf.Abs(playerSide) < 0.15f || medicSide * playerSide >= 0f)
                    continue;

                Vector3 outward = normal * Mathf.Sign(medicSide);
                float standClear = Mathf.Max(1.15f, door.SwingReach + navigation.radius + .35f);
                if (!SampleDoorSide(centre, outward, standClear, filter, out var near) ||
                    !SampleDoorSide(centre, -outward, 1.15f, filter, out var far) ||
                    !CalculateAgentPath(near) || scratch.status != NavMeshPathStatus.PathComplete ||
                    !NavMesh.CalculatePath(far, playerFloor.position, filter, doorPath) ||
                    doorPath.status != NavMeshPathStatus.PathComplete)
                    continue;

                float length = PathLength(scratch) + PathLength(doorPath);
                if (length < bestLength)
                {
                    bestLength = length;
                    bestDoor = door;
                    bestApproach = near;
                }
            }

            if (bestDoor == null)
                return false;

            if (Vector3.Distance(transform.position, bestApproach) > 0.45f)
            {
                Move(bestApproach, 0.15f);
                NavigationStatus = "Approaching the player's door";
            }
            else
            {
                Stop();
                bestDoor.RequestOpen();
                NavigationStatus = "Waiting for the door to swing clear";
            }
            return true;
        }

        static bool SampleDoorSide(Vector3 centre, Vector3 direction, float offset, NavMeshQueryFilter filter, out Vector3 point)
        {
            point = default;
            if (!NavMesh.SamplePosition(centre + direction * offset, out var hit, 0.7f, filter) ||
                Vector3.Dot(hit.position - centre, direction) < offset - .25f)
                return false;

            point = hit.position;
            return true;
        }

        static float PathLength(NavMeshPath path)
        {
            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
                length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        static float PlanarDistance(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        void Treat()
        {
            if (HealTarget == null) { Stop(); return; }
            float distance = Vector3.Distance(transform.position, HealTarget.transform.position);
            if (distance <= healRange && HasSight(HealTarget.transform))
            {
                Stop();
                if (Time.time >= nextHeal && HealTarget.Heal(healAmount) > 0f)
                { nextHeal = Time.time + Mathf.Max(0.1f, healCooldown); TreatmentsGiven++; }
            }
            else Move(HealTarget.transform.position, HasSight(HealTarget.transform) ? healRange * 0.8f : 0.2f);
        }

        bool MoveToReachableEdge()
        {
            if (!CanNavigate || !NavMesh.SamplePosition(followTarget.position, out var hit, 1.5f, navigation.areaMask) ||
                !CalculateAgentPath(hit.position) || scratch.status != NavMeshPathStatus.PathPartial)
                return false;

            var corners = scratch.corners;
            if (corners.Length < 2 || Vector3.Distance(transform.position, corners[corners.Length - 1]) < .35f)
                return false;

            Move(corners[corners.Length - 1], .15f);
            return true;
        }

        void Move(Vector3 position, float stopDistance)
        {
            if (!CanNavigate)
            {
                Stop();
                return;
            }

            if (Time.time < detourUntil && Vector3.Distance(transform.position, detourGoal) > .26f)
            {
                SetDestination(detourGoal, .1f);
                NavigationStatus = "Moving around obstacle";
                return;
            }

            detourUntil = 0f;
            if (blockedBy != null)
            {
                Collider blocker = blockedBy;
                blockedBy = null;
                if (blocker.enabled && blocker.gameObject.activeInHierarchy &&
                    TryChooseDetour(blocker.bounds, position, out detourGoal))
                {
                    detourUntil = Time.time + 2.5f;
                    SetDestination(detourGoal, .1f);
                    NavigationStatus = "Moving around obstacle";
                    return;
                }
            }

            if (!PathTo(position, out var destination, out _))
            {
                Stop();
                NavigationStatus = "Retrying incomplete route";
                return;
            }

            SetDestination(destination, stopDistance);
            NavigationStatus = "Moving";
        }

        void SetDestination(Vector3 destination, float stopDistance)
        {
            navigation.stoppingDistance = stopDistance;
            navigation.isStopped = false;
            if ((!navigation.hasPath && !navigation.pathPending) ||
                (navigation.destination - destination).sqrMagnitude > .04f || navigation.isPathStale)
                navigation.SetDestination(destination);
        }

        bool TryChooseDetour(Bounds bounds, Vector3 goal, out Vector3 detour)
        {
            detour = default;
            float best = float.PositiveInfinity;
            float clearance = navigation.radius + .24f;
            Vector3 min = bounds.min - new Vector3(clearance, 0f, clearance);
            Vector3 max = bounds.max + new Vector3(clearance, 0f, clearance);
            int mask = navigation.areaMask;

            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? min.x : max.x, transform.position.y,
                    (i & 2) == 0 ? min.z : max.z);
                if (!NavMesh.SamplePosition(corner, out var hit, .4f, mask))
                    continue;

                Vector3 delta = hit.position - transform.position;
                if (delta.sqrMagnitude < .16f || MovementBlocked(delta, out _) ||
                    !CalculateAgentPath(hit.position) || scratch.status != NavMeshPathStatus.PathComplete)
                    continue;

                // Favor corners that get us closer to the intended escort point.
                float cost = PathLength(scratch) + Vector3.Distance(hit.position, goal);
                if (cost < best)
                {
                    best = cost;
                    detour = hit.position;
                }
            }

            return !float.IsPositiveInfinity(best);
        }

        void Retreat()
        {
            Vector3 safest = transform.position;
            float best = Danger;
            // Search reachable positions; distance alone must never send the medic through walls.
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6f;
                Vector3 point = transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * retreatDistance;
                if (!PathTo(point, out var destination, out float distance)) continue;
                float cost = DangerAt(destination) + 0.02f * distance / retreatDistance;
                if (cost < best) { best = cost; safest = destination; }
            }
            if ((safest - transform.position).sqrMagnitude < 0.1f)
            { Stop(); NavigationStatus = "No safer reachable position"; }
            else Move(safest, 0.5f);
        }

        void Stop()
        {
            if (CanNavigate) { navigation.ResetPath(); navigation.isStopped = true; }
            NavigationStatus = CanNavigate ? "Stopped" : "Not on NavMesh";
        }
    }
}
