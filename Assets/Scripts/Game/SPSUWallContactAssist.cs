// Shared collision math for the player and AI controllers. Each controller owns its own helper instance.
// It does not attach to a GameObject, create colliders, or move network replicas on its own.
// The callers supply the Rigidbody and their own tuning values.
using System.Collections.Generic;
using UnityEngine;

// Runtime helper owned by a controller; no prefab component or GONet changes required.
public sealed class SPSUWallContactAssist
{
    // Remember one horizontal contact normal and the last physics time for each bumper collider. A short grace period keeps
    // recovery from flickering when crossing the seams between neighboring wall pieces.
    struct Contact { public Vector3 normal; public float time; }
    readonly Dictionary<Collider, Contact> contacts = new Dictionary<Collider, Contact>();
    readonly List<Collider> expired = new List<Collider>();
    const float Grace = 0.10f;
    float lastImpact = -100f;

    // Recognize our generated collision groups by their exact hierarchy names. This keeps the assist from changing ordinary
    // collisions with other racers, scenery, or the ground. Trigger and disabled colliders are excluded.
    public static bool IsBumper(Collider c)
    {
        if (!c || c.isTrigger || !c.enabled) return false;
        bool inWalls = false;
        for (Transform t = c.transform; t; t = t.parent)
        {
            if (t.name == "Smooth_Invisible_Walls") inWalls = true;
            if (inWalls && (t.name == "SPSU_ROAD_EDGE_BUMPERS" ||
                t.name == "SPSU_FULL_TRACK_BUMPERS" || t.name == "SPSU_NEW_TRACK_BORDERS")) return true;
        }
        return false;
    }

    // Discard all remembered contacts and reset the impact cooldown when the controller stops driving or loses authority.
    public void Clear() { contacts.Clear(); lastImpact = -100f; }
    // Remove contacts that have expired or belong to objects which are no longer usable. The temporary list avoids modifying
    // the dictionary while it is being enumerated.
    void Prune()
    {
        expired.Clear();
        foreach (var pair in contacts)
            if (!pair.Key || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy ||
                Time.fixedTime - pair.Value.time > Grace) expired.Add(pair.Key);
        foreach (var c in expired) contacts.Remove(c);
    }
    // Read contact normals from the physics collision. Ignore mostly vertical contacts, combine the horizontal normals,
    // and remember the result for later movement steps.
    public bool Observe(Collision collision, Rigidbody body, bool entering, float retention, float maxRebound)
    {
        if (!IsBumper(collision.collider)) return false;
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 n = collision.GetContact(i).normal;
            if (Mathf.Abs(n.y) > .60f) continue; // Ignore top/bottom contacts.
            n.y = 0;
            if (n.sqrMagnitude > .001f) sum += n.normalized;
        }
        if (sum.sqrMagnitude < .01f) return false;
        Vector3 normal = sum.normalized;
        Prune();
        contacts[collision.collider] = new Contact { normal = normal, time = Time.fixedTime };
        // Only limit impact rebound on new, meaningful impacts, not deliberate steering away.
        // For a meaningful new impact, split horizontal velocity into along-wall and outward components. Keep a portion of the
        // along-wall speed and cap rebound. The cooldown avoids repeated impact penalties across neighboring wall segments.
        if (entering && collision.relativeVelocity.magnitude > 2f && Time.fixedTime - lastImpact > .20f)
        {
            Vector3 v = body.velocity;
            Vector3 h = new Vector3(v.x, 0f, v.z);
            float outward = Vector3.Dot(h, normal);
            Vector3 tangent = h - normal * outward;
            h = tangent * Mathf.Clamp01(retention) + normal * Mathf.Clamp(outward, 0f, Mathf.Max(0f, maxRebound));
            body.velocity = h + Vector3.up * v.y;
            lastImpact = Time.fixedTime;
        }
        return true;
    }

    // Choose the active wall normal that most opposes the requested motion. At a corner there may be more than one contact.
    public bool TryNormal(Vector3 preferred, out Vector3 normal)
    {
        Prune(); normal = Vector3.zero;
        float best = float.PositiveInfinity;
        foreach (var p in contacts)
        {
            float d = Vector3.Dot(preferred, p.Value.normal);
            if (d < best) { best = d; normal = p.Value.normal; }
        }
        return normal.sqrMagnitude > .01f;
    }

    // A direction pointing into the wall is projected onto its tangent instead. For a nearly head-on impact, use the fallback
    // to decide which tangent to take. A small outward bias helps separate the kart from the barrier.
    public Vector3 Guide(Vector3 desired, Vector3 fallback, Vector3 normal, float outwardBias)
    {
        if (desired.sqrMagnitude < .001f) return desired;
        float d = Vector3.Dot(desired, normal);
        if (d >= 0f) return desired.normalized; // Already steering away or parallel.
        Vector3 tangent = desired - normal * d;
        if (tangent.sqrMagnitude < .015f)
        {
            tangent = Vector3.Cross(Vector3.up, normal);
            Vector3 f = fallback - normal * Vector3.Dot(fallback, normal);
            if (Vector3.Dot(tangent, f) < 0f) tangent = -tangent;
        }
        return (tangent.normalized + normal * Mathf.Clamp(outwardBias, 0f, .5f)).normalized;
    }

    // Preserve vertical motion and remove inward velocity at each recent wall contact.
    // Project away inward velocity for each recent contact. Repeat a few times because correcting one wall at a corner can
    // introduce motion into another wall. Vertical velocity is preserved because these normals are horizontal.
    public void RemoveInwardVelocity(Rigidbody body)
    {
        Prune();
        Vector3 v = body.velocity;
        for (int pass = 0; pass < 3; pass++)
            foreach (var p in contacts)
            {
                Vector3 n = p.Value.normal;
                float d = Vector3.Dot(v, n);
                if (d < 0f) v -= n * d;
            }
        body.velocity = v;
    }
}
