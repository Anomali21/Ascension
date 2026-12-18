using UnityEngine;

/// <summary>
/// Piton: gets driven into the aimed surface (wall, ceiling, floor...) and becomes a climbable hold
/// (<see cref="ClimbHold"/>). Each piton placed consumes one charge; nothing happens (and no charge is used)
/// if no solid surface lies within <c>range</c>.
/// </summary>
public class PitonItem : Item
{
    [Header("Piton")]
    [Tooltip("Maximum distance to place the piton (meters).")]
    [SerializeField] private float range = 1.6f;

    [Tooltip("Optional: your own piton prefab (it must have a ClimbHold + a trigger collider).\n" +
             "Empty = a simple piton is built automatically.")]
    [SerializeField] private GameObject pitonPrefab;

    [Tooltip("Optional: the piton's 3D model (Assets/blender/Pyton.fbx).\n" +
             "Convention: tip down (-Y), ring on top. Empty = grey shaft + ball.")]
    [SerializeField] private GameObject pitonModel;
    [Tooltip("Height of the placed piton (m): the model is scaled to this size.")]
    [SerializeField] private float pitonHeight = 0.18f;
    [Tooltip("Length of the tip embedded in the wall (m).")]
    [SerializeField] private float embedDepth = 0.03f;

    [SerializeField] private Color pitonColor = new Color(0.75f, 0.75f, 0.8f);

    /// <inheritdoc />
    public override GameObject PreviewModel => pitonModel;

    /// <inheritdoc />
    protected override bool OnUse(ItemUseContext ctx)
    {
        // From slightly behind the hand: in VR the controller is often pushed into the wall when placing a piton.
        if (!RaycastFromHand(ctx, ctx.Origin, ctx.Direction, range, out RaycastHit hit)) return false;

        // The piton "sticks out" of the surface: its up axis follows the surface normal.
        // On a wall, its forward (+Z, ring side) points downward so the ring hangs.
        Vector3 hang = Vector3.ProjectOnPlane(Vector3.down, hit.normal);
        if (hang.sqrMagnitude < 0.01f) hang = Vector3.ProjectOnPlane(ctx.Direction, hit.normal); // floor / ceiling
        Quaternion rot = hang.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(hang, hit.normal)
            : Quaternion.FromToRotation(Vector3.up, hit.normal);
        GameObject piton = pitonPrefab != null ? Instantiate(pitonPrefab, hit.point, rot) : BuildPiton(hit.point, rot);
        piton.name = "Piton (placed)";

        // The hand that planted it is free again (ready to grab the piton); the rest stay in the inventory.
        if (Owner != null)
        {
            ClimbHand holder = Owner.HandHolding(this);
            if (holder != null) Owner.Equip(holder, null);
        }
        return true;
    }

    /// <summary>
    /// Builds a piton at runtime: the Blender model if assigned (scaled, tip slightly embedded, grab trigger around it),
    /// otherwise simple primitives (a shaft + a ring). Always adds a trigger and a <see cref="ClimbHold"/>.
    /// </summary>
    private GameObject BuildPiton(Vector3 position, Quaternion rotation)
    {
        var root = new GameObject("Piton");
        root.transform.SetPositionAndRotation(position, rotation);

        if (pitonModel != null)
        {
            GameObject m = ModelUtil.Spawn(pitonModel, root.transform, "PitonModel");
            Bounds b = ModelUtil.LocalBounds(m);
            float scale = b.size.y > 0.0001f ? pitonHeight / b.size.y : 1f;
            m.transform.localScale = Vector3.one * scale;
            m.transform.localPosition = new Vector3(0f, -b.min.y * scale - embedDepth, 0f); // the tip sinks slightly into the wall

            // Grabbable zone around the protruding part (the ring).
            var grab = root.AddComponent<SphereCollider>();
            grab.isTrigger = true;
            grab.center = m.transform.localPosition + b.center * scale;
            grab.radius = Mathf.Max(0.08f, 0.5f * Mathf.Max(b.size.x, b.size.y, b.size.z) * scale);

            ClimbHold.AddFixed(root); // keeps its orientation (a random-look hold would re-orient itself)
            return root;
        }

        AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.025f, 0.06f, 0.025f));
        AddPart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.13f, 0f), new Vector3(0.07f, 0.03f, 0.07f));

        // Grabbable zone: a trigger sphere at the end of the piton (the player's body passes through it).
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.12f, 0f);
        trigger.radius = 0.08f;

        ClimbHold.AddFixed(root); // keeps its orientation (a random-look hold would re-orient itself)
        return root;
    }

    /// <summary>Adds a collider-less colored primitive as a visual part of the piton.</summary>
    private void AddPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        DestroyImmediate(part.GetComponent<Collider>()); // immediately: otherwise it still exists for one frame
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().material.color = pitonColor;
    }
}
