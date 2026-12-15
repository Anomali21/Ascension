using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MARTEAU : frappe tout ce qui peut prendre des coups (IDamageable : monstres...)
/// dans une petite zone devant la caméra (PC) ou devant la main (VR).
/// </summary>
public class HammerItem : Item
{
    [Header("Marteau")]
    [SerializeField] private int damage = 1;
    [Tooltip("Force de la poussée donnée à la cible.")]
    [SerializeField] private float pushForce = 6f;

    [Header("PC : cône devant la caméra")]
    [Tooltip("Portée de la frappe en PC (m, depuis la caméra).")]
    [SerializeField] private float desktopReach = 2f;
    [Tooltip("Demi-angle du cône de frappe en PC (°) : pas besoin de viser au pixel près.")]
    [SerializeField] private float coneAngleDesktop = 40f;

    [Header("VR : boule devant la main")]
    [Tooltip("Distance du centre de la frappe (VR : depuis la main).")]
    [SerializeField] private float reachVR = 0.35f;
    [Tooltip("Rayon de la zone de frappe (VR).")]
    [SerializeField] private float hitRadius = 0.6f;
    [SerializeField] private Color hammerColor = new Color(0.45f, 0.3f, 0.2f);

    [Header("Modèle tenu en main")]
    [Tooltip("Le modèle 3D du marteau (Assets/blender/Martal.fbx). Vide = ancien cube éclair.")]
    [SerializeField] private GameObject model;
    [Tooltip("Longueur du marteau en main (m) : le modèle est mis à l'échelle pour faire cette taille.")]
    [SerializeField] private float modelLength = 0.45f;
    [Tooltip("PC : position du marteau par rapport à la caméra (droite, bas, devant).")]
    [SerializeField] private Vector3 desktopOffset = new Vector3(0.3f, -0.4f, 0.5f);
    [Tooltip("PC : inclinaison au repos (°).")]
    [SerializeField] private Vector3 desktopRestEuler = new Vector3(-15f, -10f, 0f);

    [Tooltip("VR : inclinaison au repos (°), par rapport à la manette.\n" +
             "(-60, 0, 0) = manche vertical dans le poing, tête en haut, face vers l'avant quand on pointe devant soi\n" +
             "(avec OpenXR, l'ancre de la manette suit la poignée, inclinée de 60°).")]
    [SerializeField] private Vector3 vrRestEuler = new Vector3(-60f, 0f, 0f);
    [Tooltip("VR : décalage du poignet par rapport à la manette (m).")]
    [SerializeField] private Vector3 vrOffset = Vector3.zero;
    [Tooltip("Rotation du modèle Blender pour que le manche soit sur +Y et la face de frappe vers +Z.")]
    [SerializeField] private Vector3 modelEuler = new Vector3(0f, 90f, 0f);
    [Tooltip("Où la main tient le manche : 0 = tout en bas, 1 = sous la tête.")]
    [SerializeField, Range(0f, 1f)] private float gripPoint = 0.15f;

    [Header("Swing")]
    [Tooltip("Durée de la descente (s).")]
    [SerializeField] private float swingDownTime = 0.09f;
    [Tooltip("Durée du retour (s).")]
    [SerializeField] private float swingBackTime = 0.22f;
    [Tooltip("Angle du coup en PC (°).")]
    [SerializeField] private float swingAngleDesktop = 85f;
    [Tooltip("Angle du coup en VR (°) : plus petit, c'est le bras du joueur qui fait le vrai geste.")]
    [SerializeField] private float swingAngleVR = 45f;

    private readonly Collider[] buffer = new Collider[64];

    /// <summary>Nombre de cibles touchées au dernier coup (pratique pour tester).</summary>
    public int LastHitCount { get; private set; }

    protected override bool OnUse(ItemUseContext ctx)
    {
        bool desktop = ctx.Inventory != null && ctx.Inventory.IsDesktop;
        // PC : on ramasse tout dans la portée, puis on garde ce qui est dans le cône du regard.
        // VR : petite boule devant la main (c'est le geste qui vise).
        Vector3 center = desktop ? ctx.Origin : ctx.Origin + ctx.Direction * reachVR;
        float radius = desktop ? desktopReach : hitRadius;

        // On cherche aussi les triggers (les monstres en ont un).
        int count = Physics.OverlapSphereNonAlloc(center, radius, buffer, ~0, QueryTriggerInteraction.Collide);
        var alreadyHit = new HashSet<IDamageable>(); // un monstre avec plusieurs colliders = 1 seul coup
        for (int i = 0; i < count; i++)
        {
            IDamageable target = buffer[i].GetComponentInParent<IDamageable>();
            if (target == null || alreadyHit.Contains(target)) continue;
            if (desktop && !InCone(buffer[i], ctx.Origin, ctx.Direction)) continue;
            alreadyHit.Add(target);
            Vector3 push = (buffer[i].transform.position - ctx.Origin).normalized * pushForce;
            target.TakeDamage(damage, push);
        }
        LastHitCount = alreadyHit.Count;

        if (model != null) swingStart = Time.time;
        else ShowSwing(desktop ? ctx.Origin + ctx.Direction * 1.1f : center, ctx.Direction);
        return true; // on peut frapper dans le vide
    }

    /// <summary>Le point du collider le plus proche de l'axe du regard est-il dans le cône ?</summary>
    private bool InCone(Collider col, Vector3 origin, Vector3 dir)
    {
        Vector3 onAxis = origin + dir * Mathf.Min(desktopReach, Vector3.Distance(origin, col.bounds.center));
        Vector3 closest = col.ClosestPoint(onAxis);
        Vector3 to = closest - origin;
        if (to.sqrMagnitude < 0.0001f) return true; // collé à la tête
        return Vector3.Angle(dir, to) <= coneAngleDesktop;
    }

    // ------------------------------------------------------------------
    //  Modèle en main + swing
    // ------------------------------------------------------------------

    private Transform pivot;          // point de prise (le poignet) : c'est lui qui tourne
    private ClimbHand holdingHand;    // VR : main qui tient le marteau

    public override GameObject PreviewModel => model;

    /// <inheritdoc />
    public override bool HasOwnHeldModel => true;
    private float swingStart = -10f;

    /// <summary>Le marteau est-il en train de frapper ? (pratique pour tester)</summary>
    public bool IsSwinging => Time.time - swingStart < swingDownTime + swingBackTime;

    private void LateUpdate()
    {
        if (model == null || Owner == null) return;
        if (pivot == null) BuildHeldModel();

        bool desktop = Owner.IsDesktop;
        holdingHand = Owner.HandHolding(this); // null = le marteau n'est dans aucune main
        Transform parent = desktop ? Owner.Head : holdingHand != null ? holdingHand.transform : null;

        // Visible seulement s'il est en main (et, en VR, si cette main ne tient pas une prise).
        bool show = parent != null && holdingHand != null
                    && (desktop || !holdingHand.IsGrabbing);
        pivot.gameObject.SetActive(show);
        if (!show) return;

        if (pivot.parent != parent) pivot.SetParent(parent, false);

        // Repos : PC = en bas à droite de l'écran, manche vers le haut ;
        //         VR = tenu comme un vrai marteau : manche dans le poing, tête en haut, face vers l'avant.
        PlaceModel(); // (refait à chaque frame : on peut régler les valeurs en Play mode)
        Quaternion rest = Quaternion.Euler(desktop ? desktopRestEuler : vrRestEuler);
        pivot.localPosition = desktop ? desktopOffset : vrOffset;
        float angle = SwingCurve() * (desktop ? swingAngleDesktop : swingAngleVR);
        pivot.localRotation = rest * Quaternion.Euler(angle, 0f, 0f); // rotation autour du poignet
    }

    /// <summary>0 = repos, 1 = coup porté. Descente rapide, retour plus doux.</summary>
    private float SwingCurve()
    {
        float t = Time.time - swingStart;
        if (t < 0f) return 0f;
        if (t < swingDownTime) { float k = t / swingDownTime; return k * k; } // accélère vers l'impact
        t -= swingDownTime;
        if (t < swingBackTime) return 1f - Mathf.SmoothStep(0f, 1f, t / swingBackTime);
        return 0f;
    }

    /// <summary>
    /// Crée le marteau en main. Convention du pivot : manche le long de +Y, face de frappe vers +Z,
    /// prise près du bas du manche. Le swing tourne autour de l'axe X du pivot.
    /// </summary>
    private void BuildHeldModel()
    {
        pivot = new GameObject("HammerHeld").transform;
        heldModel = ModelUtil.Spawn(model, pivot, "HammerModel").transform;
        modelBounds = ModelUtil.LocalBounds(heldModel.gameObject); // mesuré dans le repère du modèle
        PlaceModel();
    }

    private Transform heldModel;
    private Bounds modelBounds;

    /// <summary>Taille, rotation et point de prise du modèle dans le pivot (le pivot = le poignet).</summary>
    private void PlaceModel()
    {
        if (heldModel == null) return;
        Bounds b = modelBounds;
        float scale = b.size.y > 0.0001f ? modelLength / b.size.y : 1f;

        // Modèle Blender : manche sur Y, face de frappe vers -X → +90° autour de Y pour la mettre vers +Z.
        heldModel.localRotation = Quaternion.Euler(modelEuler);
        heldModel.localScale = Vector3.one * scale;
        // La main tient le manche à "gripPoint" de sa hauteur.
        Vector3 grip = new Vector3(0f, b.min.y + b.size.y * gripPoint, 0f);
        heldModel.localPosition = -(heldModel.localRotation * (grip * scale));
    }

    private void OnDestroy()
    {
        if (pivot != null) Destroy(pivot.gameObject);
    }

    /// <summary>Affiche une tête de marteau pendant un court instant.</summary>
    private void ShowSwing(Vector3 position, Vector3 direction)
    {
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(head.GetComponent<Collider>());
        head.name = "HammerSwing";
        head.transform.SetPositionAndRotation(position, Quaternion.LookRotation(direction));
        head.transform.localScale = new Vector3(0.25f, 0.15f, 0.15f);
        head.GetComponent<Renderer>().material.color = hammerColor;
        Destroy(head, 0.12f);
    }

    public override string Status => CooldownRemaining > 0f ? "..." : "";
}
