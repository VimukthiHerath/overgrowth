using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Overgrowth.Medic
{
    // Isolated demonstration; never automatically injected into the team's world.
    public sealed class MedicDemo : MonoBehaviour
    {
        public MedicAgent medicPrefab;
        public GameObject dronePrefab;
        readonly GameObject[] supportDrones = new GameObject[3];
        MedicAgent medic;
        MedicHealth ally;
        GameObject threat;
        Material floorMaterial, allyMaterial, threatMaterial;

        void Start()
        {
            floorMaterial = MakeMaterial(new Color(0.15f, 0.2f, 0.18f));
            allyMaterial = MakeMaterial(new Color(0.2f, 0.55f, 1f));
            threatMaterial = MakeMaterial(new Color(0.9f, 0.15f, 0.12f));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Demo floor";
            floor.transform.SetParent(transform);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.transform.localScale = new Vector3(40, 1, 30);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            var surface = floor.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            ally = CreateActor("Player ally (blue)", new Vector3(6, 0, 0), allyMaterial).AddComponent<MedicHealth>();
            ally.Damage(65f);
            medic = Instantiate(medicPrefab, new Vector3(-5, 0, 0), Quaternion.identity, transform);
            medic.followTarget = ally.transform;
            threat = CreateActor("Enemy danger source (red)", new Vector3(-4, 0, 2), threatMaterial);
            threat.AddComponent<MedicThreat>();
            threat.SetActive(false);
        }

        public static GameObject CreateActor(string actorName, Vector3 position, Material material)
        {
            var root = new GameObject(actorName);
            root.transform.position = position;
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = Vector3.up;
            body.layer = 2; // Actor bodies must not block treatment visibility.
            body.GetComponent<Renderer>().sharedMaterial = material;
            return root;
        }

        static Material MakeMaterial(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            return material;
        }

        void OnGUI()
        {
            if (medic == null || ally == null) return;
            GUILayout.BeginArea(new Rect(15, 15, 440, 440), GUI.skin.box);
            GUILayout.Label("MEDIC / UTILITY AI - Play mode demonstration");
            GUILayout.Label($"Action: {medic.CurrentAction}    Navigation: {medic.NavigationStatus}");
            GUILayout.Label($"Ally HP: {ally.Current:0}/{ally.Maximum:0}    Medic HP: {medic.GetComponent<MedicHealth>().Current:0}");
            GUILayout.Label($"Heal {medic.HealScore:F2} | Follow {medic.FollowScore:F2} | Retreat {medic.RetreatScore:F2}");
            GUILayout.Label($"Danger: {medic.Danger:F2} | Treatments: {medic.TreatmentsGiven}");
            if (GUILayout.Button(medic.playerSupport ? "Return to general triage" : "Try player support with three drones"))
            {
                medic.playerSupport = !medic.playerSupport;
                SetSupportDrones(medic.playerSupport);
                threat.SetActive(false);
                if (medic.playerSupport && ally.Current > 20f)
                    ally.Damage(ally.Current - 20f);
            }
            if (medic.playerSupport)
                GUILayout.Label($"Nearby drones: {medic.NearbyDrones} | Support shots: {medic.SupportShots} | Heal cap: 75%");

            if (GUILayout.Button("Damage ally by 30")) ally.Damage(30f);
            if (GUILayout.Button("Restore ally (does not revive)")) ally.Heal(100f);
            if (GUILayout.Button("Move ally to the other side"))
                ally.transform.position = ally.transform.position.x > 0 ? new Vector3(-12, 0, 0) : new Vector3(12, 0, 0);
            if (GUILayout.Button(threat.activeSelf ? "Remove threat" : "Place threat beside medic"))
            {
                threat.transform.position = medic.transform.position + Vector3.forward * 2f;
                threat.SetActive(!threat.activeSelf);
            }
            if (GUILayout.Button("Damage medic by 25")) medic.GetComponent<MedicHealth>().Damage(25f);
            GUILayout.Label("Blue = ally, uniformed model = medic, red = threat.\nRestart Play mode to reset deaths. No enemy attacks are simulated.");
            GUILayout.EndArea();
        }

        void SetSupportDrones(bool visible)
        {
            for (int i = 0; i < supportDrones.Length; i++)
            {
                if (visible && supportDrones[i] == null)
                {
                    var position = ally.transform.position + new Vector3(i * 2f - 2f, 2.6f, 4f);
                    if (dronePrefab != null)
                        supportDrones[i] = Instantiate(dronePrefab, position, Quaternion.identity, transform);
                    else
                    {
                        var drone = CreateActor("Demo drone", position, threatMaterial);
                        drone.transform.SetParent(transform);
                        drone.AddComponent<MedicHealth>();
                        drone.AddComponent<MedicDroneTarget>();
                        supportDrones[i] = drone;
                    }
                }

                if (supportDrones[i] != null)
                    supportDrones[i].SetActive(visible);
            }
        }

        void OnDestroy()
        {
            if (ally != null) Destroy(ally.gameObject);
            if (threat != null) Destroy(threat);
            if (floorMaterial != null) Destroy(floorMaterial);
            if (allyMaterial != null) Destroy(allyMaterial);
            if (threatMaterial != null) Destroy(threatMaterial);
        }
    }
}
