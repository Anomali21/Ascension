using UnityEngine;

/// <summary>
/// PRISE D'ESCALADE (attrapable).
///
/// À mettre sur n'importe quel objet qu'on veut pouvoir attraper.
/// Les mains (ClimbHand) cherchent les colliders autour d'elles, et si elles trouvent
/// un ClimbHold, elles savent qu'elles peuvent s'y accrocher.
///
/// Look (optionnel, "Apparence aléatoire") : au lancement, la prise choisit au hasard une FORME
/// (liste "Shapes", créées par le menu Escalade > Créer les formes de prises) et une COULEUR,
/// se plaque contre le mur le plus proche (son axe Z local pointe dans le mur) et brille un peu
/// pour attirer l'œil. Sa taille = son Scale (X largeur, Y hauteur, Z épaisseur).
///
/// Besoins :
///  - un Collider (Sphere, Box, Mesh convexe...). Conseil : cocher "Is Trigger"
///    pour que le corps du joueur passe à travers les petites prises au lieu de s'y cogner.
///  - un Renderer (optionnel) pour la surbrillance quand une main est assez proche.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ClimbHold : MonoBehaviour
{
    [Header("Surbrillance")]
    [Tooltip("Couleur affichée quand une main est assez proche pour attraper la prise.")]
    [SerializeField] private Color hoverColor = new Color(1f, 0.85f, 0.3f);

    [Tooltip("Couleur affichée quand une main tient la prise.")]
    [SerializeField] private Color grabbedColor = new Color(0.4f, 1f, 0.4f);

    [Header("Endurance")]
    [Tooltip("Multiplie la fatigue des mains sur cette prise. 1 = normal, 0.3 = prise reposante, 2 = prise difficile.")]
    [SerializeField] private float staminaDrainMultiplier = 1f;
    public float StaminaDrainMultiplier => staminaDrainMultiplier;

    [Header("Apparence aléatoire")]
    [Tooltip("Au lancement : forme + couleur au hasard, et la prise se plaque contre le mur.")]
    [SerializeField] private bool randomLook = true;
    [Tooltip("Formes possibles (une est tirée au hasard).")]
    [SerializeField] private Mesh[] shapes;
    [Tooltip("Couleurs possibles (évite le jaune et le vert : ce sont les couleurs de survol / prise tenue).")]
    [SerializeField] private Color[] colors =
    {
        new Color(1f, 0.42f, 0.1f),   // orange
        new Color(0.15f, 0.55f, 1f),  // bleu
        new Color(1f, 0.2f, 0.6f),    // rose
        new Color(0.6f, 0.3f, 1f),    // violet
        new Color(0.95f, 0.15f, 0.15f), // rouge
        new Color(0.1f, 0.85f, 0.9f), // cyan
    };
    [Tooltip("Intensité de la lueur (émission). 0 = pas de lueur.")]
    [SerializeField, Range(0f, 2f)] private float glow = 0.35f;
    [Tooltip("Rotation aléatoire max autour de l'axe du mur (degrés).")]
    [SerializeField] private float maxRoll = 35f;

    // Le Renderer (l'objet visible) dont on change la couleur. Peut être sur un enfant.
    private Renderer rend;
    private Color baseColor;

    // Combien de mains survolent / tiennent cette prise (il y a 2 mains, donc ça peut valoir 0, 1 ou 2).
    private int hoverCount;
    private int grabCount;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    /// <summary>Vrai si au moins une main tient la prise.</summary>
    public bool IsGrabbed => grabCount > 0;

    private void Awake()
    {
        rend = GetComponentInChildren<Renderer>();
        if (randomLook) RandomizeLook();
        // "rend.material" crée une COPIE du matériau pour cet objet uniquement :
        // changer sa couleur ne colore donc pas toutes les autres prises.
        if (rend != null) baseColor = rend.material.color;
        RefreshColor();
    }

    private void RandomizeLook()
    {
        // Forme
        var mf = GetComponent<MeshFilter>();
        if (mf != null && shapes != null && shapes.Length > 0)
        {
            Mesh m = shapes[Random.Range(0, shapes.Length)];
            if (m != null) mf.sharedMesh = m;
        }

        // Couleur
        if (rend != null && colors != null && colors.Length > 0)
        {
            Color c = colors[Random.Range(0, colors.Length)];
            c *= Random.Range(0.85f, 1.05f);
            c.a = 1f;
            rend.material.color = c;
        }
    }

    // Orientation dans Start (et pas Awake) : les bouts de map générés sont déplacés à leur place
    // juste après leur création ; à Start, le mur est au bon endroit.
    private void Start()
    {
        if (randomLook) StickToWall();
    }

    private void StickToWall()
    {
        // Le dos de la prise (Z+) contre la surface la plus proche.
        if (FindWall(out Vector3 normal))
        {
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(transform.up, normal); // sol ou plafond
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);
            Quaternion rot = Quaternion.AngleAxis(Random.Range(-maxRoll, maxRoll), normal) * Quaternion.LookRotation(-normal, up);
            transform.rotation = rot;
        }
    }

    /// <summary>Cherche la surface solide la plus proche (6 directions) pour s'y plaquer.</summary>
    private bool FindWall(out Vector3 normal)
    {
        normal = Vector3.zero;
        float best = float.MaxValue;
        Vector3 p = transform.position;
        float reach = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y, transform.lossyScale.z) + 0.3f;
        foreach (Vector3 d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
        {
            // Départ un peu en arrière : si le centre de la prise est déjà dans le mur, on le trouve quand même.
            Vector3 from = p - d * 0.15f;
            foreach (RaycastHit h in Physics.RaycastAll(from, d, reach + 0.15f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<ClimbHold>() != null) continue;
                if (h.collider.GetComponentInParent<ClimbingLocomotion>() != null) continue; // le joueur
                if (h.collider.attachedRigidbody != null && !h.collider.attachedRigidbody.isKinematic) continue; // objets qui bougent
                if (h.distance < best && h.distance > 0f) { best = h.distance; normal = h.normal; }
            }
        }
        return best < float.MaxValue;
    }

    // ---- Appelées par ClimbHand ----

    public void AddHover(int amount) { hoverCount = Mathf.Max(0, hoverCount + amount); RefreshColor(); }
    public void AddGrab(int amount)  { grabCount  = Mathf.Max(0, grabCount  + amount); RefreshColor(); }

    private void RefreshColor()
    {
        if (rend == null) return;
        Color c = grabCount > 0 ? grabbedColor : hoverCount > 0 ? hoverColor : baseColor;
        Material m = rend.material;
        m.color = c;
        if (m.HasProperty(EmissionId))
            m.SetColor(EmissionId, c * (grabCount + hoverCount > 0 ? glow * 2.5f : glow)); // plus lumineuse au survol
    }
}
