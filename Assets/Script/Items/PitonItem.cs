using UnityEngine;

/// <summary>
/// PITON : se plante dans la surface visée (mur, plafond, sol...) et devient une prise (ClimbHold).
/// Chaque piton planté consomme une charge.
/// </summary>
public class PitonItem : Item
{
    [Header("Piton")]
    [Tooltip("Distance maximum pour planter le piton (mètres).")]
    [SerializeField] private float range = 1.6f;

    [Tooltip("Optionnel : ton propre modèle de piton (il doit avoir un ClimbHold + un collider trigger).\n" +
             "Vide = un piton simple est fabriqué automatiquement.")]
    [SerializeField] private GameObject pitonPrefab;

    [Tooltip("Optionnel : le modèle 3D du piton (Assets/blender/Pyton.fbx).\n" +
             "Convention : pointe en bas (-Y), anneau en haut. Vide = tige + boule grises.")]
    [SerializeField] private GameObject pitonModel;
    [Tooltip("Hauteur du piton planté (m) : le modèle est mis à cette taille.")]
    [SerializeField] private float pitonHeight = 0.18f;
    [Tooltip("Partie de la pointe enfoncée dans le mur (m).")]
    [SerializeField] private float embedDepth = 0.03f;

    [SerializeField] private Color pitonColor = new Color(0.75f, 0.75f, 0.8f);

    public override GameObject PreviewModel => pitonModel;

    protected override bool OnUse(ItemUseContext ctx)
    {
        if (!RaycastSolid(ctx, ctx.Origin, ctx.Direction, range, out RaycastHit hit)) return false;

        // Le piton "sort" de la surface : son axe vertical (up) suit la normale de la surface.
        // Sur un mur, son avant (+Z, côté anneau) pointe vers le bas : l'anneau pend.
        Vector3 hang = Vector3.ProjectOnPlane(Vector3.down, hit.normal);
        if (hang.sqrMagnitude < 0.01f) hang = Vector3.ProjectOnPlane(ctx.Direction, hit.normal); // sol / plafond
        Quaternion rot = hang.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(hang, hit.normal)
            : Quaternion.FromToRotation(Vector3.up, hit.normal);
        GameObject piton = pitonPrefab != null ? Instantiate(pitonPrefab, hit.point, rot) : BuildPiton(hit.point, rot);
        piton.name = "Piton (planté)";
        return true;
    }

    /// <summary>Fabrique un piton avec des formes simples : une tige + un anneau.</summary>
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
            m.transform.localPosition = new Vector3(0f, -b.min.y * scale - embedDepth, 0f); // la pointe entre un peu dans le mur

            // Zone attrapable autour de la partie qui dépasse (l'anneau).
            var grab = root.AddComponent<SphereCollider>();
            grab.isTrigger = true;
            grab.center = m.transform.localPosition + b.center * scale;
            grab.radius = Mathf.Max(0.08f, 0.5f * Mathf.Max(b.size.x, b.size.y, b.size.z) * scale);

            root.AddComponent<ClimbHold>();
            return root;
        }

        AddPart(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.025f, 0.06f, 0.025f));
        AddPart(root.transform, PrimitiveType.Sphere, new Vector3(0f, 0.13f, 0f), new Vector3(0.07f, 0.03f, 0.07f));

        // La zone attrapable : une sphère trigger au bout du piton (le corps passe à travers).
        var trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 0.12f, 0f);
        trigger.radius = 0.08f;

        root.AddComponent<ClimbHold>();
        return root;
    }

    private void AddPart(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        DestroyImmediate(part.GetComponent<Collider>()); // tout de suite : sinon il existe encore pendant 1 frame
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPos;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().material.color = pitonColor;
    }
}
