using UnityEngine;

/// Optional test helper: drives the object in a circle so you can see the fire trail
/// without a real kart. Add to any GameObject that has the FireTrail prefab as a child.
public class FireTrailDemoMover : MonoBehaviour
{
    public float speed = 12f;      // units per second
    public float radius = 10f;

    Vector3 center;
    float angle;

    void Start() { center = transform.position - new Vector3(radius, 0f, 0f); }

    void Update()
    {
        angle += (speed / radius) * Time.deltaTime;
        transform.position = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
        // face along the direction of travel (+Z is the front of the kart)
        Vector3 fwd = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
    }
}
