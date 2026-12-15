using UnityEngine;

/// <summary>
/// BARRE DE MÉTAL : 1re utilisation = on la LANCE (elle se plante et devient une prise),
/// 2e utilisation = on la RAPPELLE (elle revient vers le joueur). Une seule barre à la fois.
///
/// Attention : si on est accroché à la barre quand on la rappelle, on la lâche !
/// </summary>
public class GrappleBarItem : Item
{
    [Header("Barre")]
    [SerializeField] private float throwSpeed = 25f;
    [Tooltip("Longueur de la barre (m).")]
    [SerializeField] private float barLength = 1f;
    [SerializeField] private Color barColor = new Color(0.55f, 0.6f, 0.65f);

    [Tooltip("Optionnel : ton propre modèle (Rigidbody + collider + ThrownBar + ClimbHold).\n" +
             "Vide = une barre simple est fabriquée automatiquement.")]
    [SerializeField] private ThrownBar barPrefab;

    [Tooltip("Optionnel : le modèle 3D de la barre (Assets/blender/Metal_Bar.fbx).\n" +
             "Il est couché et mis à la longueur de la barre automatiquement. Vide = cylindre gris.")]
    [SerializeField] private GameObject barModel;

    private ThrownBar bar; // la barre lancée (null = dans l'inventaire)

    public override GameObject PreviewModel => barModel;

    /// <summary>Où la barre revient : un peu sous la tête du joueur.</summary>
    public Vector3 ReturnPoint => Owner != null && Owner.Head != null
        ? Owner.Head.position - Vector3.up * 0.3f
        : transform.position;

    protected override bool OnUse(ItemUseContext ctx)
    {
        if (bar != null) { bar.Recall(); return true; }

        bar = barPrefab != null ? Instantiate(barPrefab) : BuildBar();
        bar.name = "Barre (lancée)";
        Collider body = ctx.Locomotion != null ? ctx.Locomotion.GetComponent<CharacterController>() : null;

        // Mur tout proche : on plante la barre directement (sinon elle apparaîtrait DANS le mur).
        float spawnDistance = 0.6f;
        if (RaycastSolid(ctx, ctx.Origin, ctx.Direction, spawnDistance + barLength, out RaycastHit hit))
        {
            bar.Launch(this, ctx.Direction * throwSpeed, barLength / 2f, body);
            bar.StickAt(hit.point, ctx.Direction);
            return true;
        }

        bar.transform.position = ctx.Origin + ctx.Direction * (spawnDistance + barLength / 2f);
        bar.Launch(this, ctx.Direction * throwSpeed, barLength / 2f, body);
        return true;
    }

    /// <summary>Appelé par la barre quand elle est revenue.</summary>
    public void OnBarReturned(ThrownBar returned)
    {
        if (returned == bar) bar = null;
    }

    public override string Status => bar == null ? "prête"
        : bar.CurrentState == ThrownBar.State.Stuck ? "plantée (E = rappel)"
        : bar.CurrentState == ThrownBar.State.Flying ? "en vol" : "revient";

    private void OnDestroy()
    {
        if (bar != null) Destroy(bar.gameObject);
        if (aimLine != null) Destroy(aimLine.gameObject);
    }

    // ------------------------------------------------------------------
    //  Trait de visée (VR) : montre où la barre va partir
    // ------------------------------------------------------------------

    [Header("Visée (VR)")]
    [SerializeField] private bool showAimLine = true;
    [SerializeField] private float aimLineLength = 4f;
    [SerializeField] private Color aimLineColor = new Color(1f, 1f, 1f, 0.35f);

    private LineRenderer aimLine;

    private void LateUpdate()
    {
        ClimbHand hand = Owner != null ? Owner.HandHolding(this) : null;
        bool show = showAimLine && hand != null && !Owner.IsDesktop && !hand.IsGrabbing && bar == null;
        if (!show) { if (aimLine != null) aimLine.enabled = false; return; }

        if (aimLine == null) aimLine = CreateAimLine();
        aimLine.enabled = true;
        Vector3 from = hand.transform.position;
        Vector3 dir = Owner.AimDirection(hand);
        float length = aimLineLength;
        if (RaycastSolid(new ItemUseContext { Locomotion = Owner.Locomotion }, from, dir, aimLineLength, out RaycastHit hit))
            length = hit.distance; // s'arrête sur le mur visé
        aimLine.SetPosition(0, from);
        aimLine.SetPosition(1, from + dir * length);
    }

    private LineRenderer CreateAimLine()
    {
        var go = new GameObject("Barre_Visee");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.useWorldSpace = true;
        lr.widthMultiplier = 0.006f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        mat.SetFloat("_Surface", 1f); // transparent (URP)
        mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        mat.SetColor("_BaseColor", aimLineColor);
        mat.color = aimLineColor;
        lr.sharedMaterial = mat;
        lr.startColor = lr.endColor = aimLineColor;
        return lr;
    }

    /// <summary>Fabrique une barre avec un cylindre.</summary>
    private ThrownBar BuildBar()
    {
        var root = new GameObject("Barre");

        if (barModel != null) AddModel(root.transform);
        else
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(visual.GetComponent<Collider>()); // tout de suite : sinon il existe encore pendant 1 frame
            visual.transform.SetParent(root.transform, false);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);  // le cylindre est vertical : on le couche sur Z
            visual.transform.localScale = new Vector3(0.05f, barLength / 2f, 0.05f);
            visual.GetComponent<Renderer>().material.color = barColor;
        }

        // Collider solide (fin) : c'est lui qui touche les murs. Le corps du joueur l'ignore.
        var solid = root.AddComponent<CapsuleCollider>();
        solid.direction = 2; // axe Z
        solid.height = barLength;
        solid.radius = 0.03f;

        // Zone attrapable plus large (trigger) le long de la barre.
        var grabZone = new GameObject("GrabZone");
        grabZone.transform.SetParent(root.transform, false);
        var trigger = grabZone.AddComponent<CapsuleCollider>();
        trigger.isTrigger = true;
        trigger.direction = 2;
        trigger.height = barLength;
        trigger.radius = 0.1f;

        var rb = root.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        root.AddComponent<ClimbHold>();
        return root.AddComponent<ThrownBar>();
    }

    /// <summary>
    /// Pose le modèle Blender : son axe le plus long est couché sur Z (le sens du vol),
    /// il est centré et mis à la longueur "barLength".
    /// </summary>
    private void AddModel(Transform root)
    {
        GameObject m = ModelUtil.Spawn(barModel, root, "BarModel");
        Bounds b = ModelUtil.LocalBounds(m);
        Vector3 s = b.size;
        Vector3 longAxis = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
        float length = Vector3.Dot(s, longAxis);
        float scale = length > 0.0001f ? barLength / length : 1f;

        m.transform.localRotation = Quaternion.FromToRotation(longAxis, Vector3.forward);
        m.transform.localScale = Vector3.one * scale;
        m.transform.localPosition = -(m.transform.localRotation * (b.center * scale));
    }
}
