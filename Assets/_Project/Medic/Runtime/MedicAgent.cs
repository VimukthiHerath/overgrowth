using UnityEngine;
using UnityEngine.AI;

namespace Overgrowth.Medic
{
    [RequireComponent(typeof(NavMeshAgent), typeof(MedicHealth))]
    public sealed class MedicAgent : MonoBehaviour
    {
        public Transform followTarget;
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
        readonly RaycastHit[] sightHits = new RaycastHit[32];
        bool CanNavigate => navigation != null && navigation.enabled && navigation.isOnNavMesh;

        void Awake()
        {
            navigation = GetComponent<NavMeshAgent>();
            health = GetComponent<MedicHealth>();
            scratch = new NavMeshPath();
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
            Decide();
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

        bool HasSight(Transform target)
        {
            if (target == transform) return true;
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            Vector3 delta = target.position + Vector3.up * 1.2f - origin;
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
            if (!navigation.CalculatePath(hit.position, scratch) || scratch.status != NavMeshPathStatus.PathComplete) return false;
            var corners = scratch.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            destination = hit.position;
            return true;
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

        void Move(Vector3 position, float stopDistance)
        {
            if (!PathTo(position, out var destination, out _))
            { Stop(); NavigationStatus = "No complete path"; return; }
            navigation.stoppingDistance = stopDistance;
            navigation.isStopped = false;
            navigation.SetDestination(destination);
            NavigationStatus = "Moving";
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
