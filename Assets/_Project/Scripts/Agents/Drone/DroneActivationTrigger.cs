using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class DroneActivationTrigger : MonoBehaviour
{
    [SerializeField] private DroneEncounter encounter;
    public void Configure(DroneEncounter value) => encounter=value;
    private void Reset() => GetComponent<BoxCollider>().isTrigger=true;
    private void OnTriggerEnter(Collider other)
    {
        if(encounter!=null && encounter.IsPlayer(other) && encounter.Activate())
            GetComponent<BoxCollider>().enabled=false;
    }
    private void OnDrawGizmos()
    {
        var box=GetComponent<BoxCollider>();if(box==null)return;
        Gizmos.color=new Color(1,.6f,0,.8f);
        Matrix4x4 previous=Gizmos.matrix;Gizmos.matrix=transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.center,box.size);Gizmos.matrix=previous;
    }
}
