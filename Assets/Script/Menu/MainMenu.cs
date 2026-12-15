using UnityEngine;

/// <summary>
/// MENU PRINCIPAL, utilisable en PC et en VR (même rig que les autres scènes : OVRCameraRig).
///
/// Le menu est un panneau posé DANS LE MONDE, devant les yeux. Si on tourne la tête,
/// il revient doucement devant le regard (plus confortable en VR qu'un menu collé au visage).
///
/// Contrôles : voir MenuInput (PC : molette / Z-S + Entrée ou clic ; VR : stick + gâchette).
/// Les entrées se règlent dans l'Inspector (texte + action + scène).
/// </summary>
public class MainMenu : MonoBehaviour
{
    public enum Action { LoadScene, NewCampaign, Quit }

    [System.Serializable]
    public class Entry
    {
        public string label;
        public Action action;
        [Tooltip("Pour LoadScene : chemin de la scène (ex : Assets/Scenes/ClimbingTower.unity).")]
        public string scenePath;
    }

    [SerializeField] private string title = "ESCALADE";
    [SerializeField] private Entry[] entries =
    {
        new Entry { label = "Campagne",            action = Action.NewCampaign },
        new Entry { label = "Map de test (tour)",  action = Action.LoadScene, scenePath = "Assets/Scenes/ClimbingTower.unity" },
        new Entry { label = "Aire d'essais",       action = Action.LoadScene, scenePath = "Assets/Scenes/TestArena.unity" },
        new Entry { label = "Quitter",             action = Action.Quit },
    };

    [Header("Placement")]
    [Tooltip("La caméra (CenterEyeAnchor). Si vide : Camera.main.")]
    [SerializeField] private Transform head;
    [SerializeField] private float distance = 1.6f;
    [Tooltip("Angle (°) entre le regard et le menu au-delà duquel le menu revient devant.")]
    [SerializeField] private float followAngle = 35f;
    [SerializeField] private float followSpeed = 3f;

    [Header("Apparence")]
    [SerializeField] private float textSize = 0.013f;
    [SerializeField] private Color titleColor = new Color(0.95f, 0.75f, 0.3f);
    [SerializeField] private Color optionColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.95f, 0.8f);
    [SerializeField] private Color panelColor = new Color(0.05f, 0.05f, 0.07f);

    [Tooltip("Délai avant d'accepter les entrées (évite de valider avec un clic venu de la scène précédente).")]
    [SerializeField] private float inputDelay = 0.5f;
    [Tooltip("Le joueur ne se déplace pas pendant le menu (Z/S servent à choisir). Regarder autour reste possible.")]
    [SerializeField] private bool lockPlayer = true;

    private ClimbingLocomotion player;
    private Vector3 playerStart;

    private readonly MenuInput input = new MenuInput();
    private Transform menuRoot;
    private TextMesh[] optionTexts;
    private int selected;
    private bool following = true; // au démarrage, on se place directement devant
    private bool chosen;

    public int Selected => selected;

    private void Start()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        player = FindFirstObjectByType<ClimbingLocomotion>();
        if (player != null)
        {
            playerStart = player.transform.position;
            // Pas d'interface de jeu dans le menu (inventaire, endurance, aide PC).
            var hud = player.GetComponent<InventoryDisplay>(); if (hud != null) hud.enabled = false;
            var inv = player.GetComponent<PlayerInventory>(); if (inv != null) inv.enabled = false;
            var desk = player.GetComponent<DesktopClimbSimulator>(); if (desk != null) desk.ShowHelp = false;
        }
        BuildMenu();
        input.Prime();
    }

    private void LateUpdate()
    {
        if (!lockPlayer || player == null) return;
        // On remet le rig à sa place (le CharacterController doit être coupé pour être téléporté).
        var cc = player.GetComponent<CharacterController>();
        bool ccOn = cc != null && cc.enabled;
        if (ccOn) cc.enabled = false;
        player.transform.position = playerStart;
        player.SetVelocity(Vector3.zero);
        if (ccOn) cc.enabled = true;
    }

    private void Update()
    {
        if (head == null || menuRoot == null) return;
        FollowHead();

        if (chosen || Time.timeSinceLevelLoad < inputDelay) { input.Prime(); return; }
        input.Read(out bool up, out bool down, out bool confirm);
        if (up) Select(selected - 1);
        if (down) Select(selected + 1);
        if (confirm) Choose(selected);
    }

    // ------------------------------------------------------------------
    //  Choix
    // ------------------------------------------------------------------

    private void Select(int index)
    {
        selected = (index % entries.Length + entries.Length) % entries.Length;
        Refresh();
    }

    /// <summary>Valide l'entrée n° index.</summary>
    public void Choose(int index)
    {
        Entry e = entries[index];
        Debug.Log($"[MainMenu] Choix : {e.label}");
        chosen = true;
        switch (e.action)
        {
            case Action.NewCampaign:
                GameSession.NewCampaignSeed();
                GameSession.LoadScene(GameSession.CampaignScene);
                break;
            case Action.LoadScene:
                GameSession.LoadScene(e.scenePath);
                break;
            default:
                GameSession.Quit();
                break;
        }
        chosen = false; // si le chargement a échoué, le menu reste utilisable
    }

    // ------------------------------------------------------------------
    //  Placement (suit le regard en douceur)
    // ------------------------------------------------------------------

    private void FollowHead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        forward.Normalize();
        Vector3 target = head.position + forward * distance;

        Vector3 toMenu = Vector3.ProjectOnPlane(menuRoot.position - head.position, Vector3.up);
        if (Vector3.Angle(forward, toMenu) > followAngle) following = true;

        if (following)
        {
            bool snap = menuRoot.position == Vector3.zero;
            menuRoot.position = snap ? target : Vector3.Lerp(menuRoot.position, target, followSpeed * Time.deltaTime);
            if (Vector3.Distance(menuRoot.position, target) < 0.02f) following = false;
        }
        else
        {
            // Garde la bonne hauteur et distance (le joueur peut se lever / s'asseoir en VR).
            Vector3 p = menuRoot.position;
            p.y = Mathf.Lerp(p.y, head.position.y, followSpeed * Time.deltaTime);
            menuRoot.position = p;
        }
        menuRoot.rotation = Quaternion.LookRotation(menuRoot.position - head.position, Vector3.up);
    }

    // ------------------------------------------------------------------
    //  Affichage
    // ------------------------------------------------------------------

    private void BuildMenu()
    {
        menuRoot = new GameObject("Menu_Principal_Panneau").transform;
        menuRoot.position = Vector3.zero;

        // Fond sombre.
        var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name = "Fond";
        Destroy(panel.GetComponent<Collider>());
        panel.transform.SetParent(menuRoot, false);
        panel.transform.localPosition = new Vector3(0f, -0.08f, 0.02f);
        panel.transform.localScale = new Vector3(1.5f, 1.05f, 1f);
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var panelMat = new Material(shader);
        panelMat.SetColor("_BaseColor", panelColor);
        panelMat.color = panelColor;
        panel.GetComponent<MeshRenderer>().sharedMaterial = panelMat;

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var title3D = CreateText("Titre", font, new Vector3(0f, 0.28f, 0f), 1.8f);
        title3D.text = title;
        title3D.color = titleColor;

        optionTexts = new TextMesh[entries.Length];
        for (int i = 0; i < entries.Length; i++)
            optionTexts[i] = CreateText("Option_" + i, font, new Vector3(0f, 0.08f - i * 0.13f, 0f), 1f);

        CreateText("Aide", font, new Vector3(0f, -0.5f, 0f), 0.75f).text =
            "PC : molette ou Z / S, puis Entrée ou clic\nVR : stick haut / bas, puis gâchette";
        Refresh();
    }

    private TextMesh CreateText(string name, Font font, Vector3 localPos, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(menuRoot, false);
        go.transform.localPosition = localPos;
        var tm = go.AddComponent<TextMesh>();
        tm.font = font;
        tm.fontSize = 64;
        tm.characterSize = textSize * scale;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = optionColor;
        go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return tm;
    }

    private void Refresh()
    {
        if (optionTexts == null) return;
        for (int i = 0; i < optionTexts.Length; i++)
        {
            bool sel = i == selected;
            optionTexts[i].text = sel ? $"> {entries[i].label} <" : entries[i].label;
            optionTexts[i].color = sel ? selectedColor : optionColor;
        }
    }
}
