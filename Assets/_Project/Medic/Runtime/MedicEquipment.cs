using UnityEngine;

namespace Overgrowth.Medic
{
    public sealed class MedicEquipment : MonoBehaviour
    {
        [SerializeField] GameObject pistolModel;
        [SerializeField] Material medToolMaterial;
        [SerializeField] AudioClip pistolSound;

        Transform mount;
        GameObject pistol;
        GameObject medTool;
        LineRenderer pulse;
        Material pulseMaterial;
        AudioSource speaker;
        Transform target;
        float hideAt;
        Vector3 endOffset;

        void Awake()
        {
            mount = new GameObject("Medic equipment mount").transform;
            mount.SetParent(transform, false);
            mount.localPosition = new Vector3(0.28f, 1.17f, 0.38f);
            pistol = pistolModel != null ? Instantiate(pistolModel, mount, false) : BuildTool("Pistol stand-in", new Vector3(.09f, .08f, .27f));
            pistol.name = "Medic pistol";
            medTool = BuildTool("Medical applicator", new Vector3(.14f, .12f, .24f));
            medTool.GetComponent<Renderer>().sharedMaterial = medToolMaterial;
            var lamp = new GameObject("Treatment indicator", typeof(Light));
            lamp.transform.SetParent(medTool.transform, false);
            lamp.transform.localPosition = new Vector3(0f, 0f, .7f);
            var light = lamp.GetComponent<Light>();
            light.color = Color.green;
            light.range = 1.2f;
            light.intensity = 0.75f;

            pulse = new GameObject("Medic action pulse").AddComponent<LineRenderer>();
            pulse.transform.SetParent(transform, false);
            pulse.positionCount = 2;
            pulse.useWorldSpace = true;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                pulseMaterial = new Material(shader);
                pulse.sharedMaterial = pulseMaterial;
            }
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1f;
            speaker.maxDistance = 18f;
            Hide();
        }

        GameObject BuildTool(string objectName, Vector3 size)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = objectName;
            var collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            part.transform.SetParent(mount, false);
            part.transform.localScale = size;
            return part;
        }

        internal Vector3 WeaponOrigin => mount.position;

        public void FireAt(Transform enemy, Vector3 hitPoint)
        {
            Show(enemy, hitPoint - enemy.position, true, .35f, new Color(1f, .68f, .24f));
            if (pistolSound != null)
                speaker.PlayOneShot(pistolSound, .55f);
        }

        public void Treat(Transform patient)
        {
            Show(patient, Vector3.up * .25f, false, .7f, new Color(.23f, 1f, .5f));
        }

        void Show(Transform recipient, Vector3 offset, bool fire, float duration, Color color)
        {
            target = recipient;
            endOffset = offset;
            hideAt = Time.time + duration;
            pistol.SetActive(fire);
            medTool.SetActive(!fire);
            pulse.startColor = color;
            pulse.endColor = color;
            pulse.startWidth = fire ? .025f : .075f;
            pulse.endWidth = .015f;
            UpdateVisual();
        }

        void LateUpdate()
        {
            if (target == null || Time.time >= hideAt)
            {
                if (pistol.activeSelf || medTool.activeSelf)
                    Hide();
                return;
            }
            UpdateVisual();
        }

        void UpdateVisual()
        {
            Vector3 end = target.position + endOffset;
            Vector3 direction = end - mount.position;
            if (direction.sqrMagnitude > .0001f)
                mount.rotation = Quaternion.LookRotation(direction);

            pulse.enabled = pulseMaterial != null && (!pistol.activeSelf || Time.time < hideAt - .25f);
            pulse.SetPosition(0, mount.position + mount.forward * .14f);
            pulse.SetPosition(1, end);
        }

        void Hide()
        {
            pistol.SetActive(false);
            medTool.SetActive(false);
            pulse.enabled = false;
            target = null;
        }

        void OnDestroy()
        {
            if (pulseMaterial != null)
                Destroy(pulseMaterial);
        }
    }
}
