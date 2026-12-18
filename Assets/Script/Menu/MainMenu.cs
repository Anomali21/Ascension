using UnityEngine;

/// <summary>
/// Main menu, usable on PC and in VR (same rig as the other scenes: OVRCameraRig).
/// </summary>
/// <remarks>
/// <para>
/// The menu is a panel placed IN THE WORLD, in front of the eyes. When the player turns their head,
/// it smoothly comes back in front of their gaze (more comfortable in VR than a head-locked menu).
/// </para>
/// <para>
/// Controls: see <see cref="MenuInput"/> (PC: mouse wheel / Z-S + Enter or click; VR: thumbstick + trigger).
/// Entries are configured in the Inspector (label + action + scene). The panel is built at runtime from
/// TextMesh objects and a quad.
/// </para>
/// </remarks>
public class MainMenu : MonoBehaviour
{
    /// <summary>What a menu entry does when confirmed.</summary>
    public enum Action { LoadScene, NewCampaign, Quit }

    /// <summary>A menu entry as configured in the Inspector.</summary>
    [System.Serializable]
    public class Entry
    {
        /// <summary>Text displayed in the menu.</summary>
        public string label;
        /// <summary>Action performed when the entry is confirmed.</summary>
        public Action action;
        /// <summary>Scene asset path, used only by <see cref="Action.LoadScene"/>.</summary>
        [Tooltip("For LoadScene: scene path (e.g. Assets/Scenes/ClimbingTower.unity).")]
        public string scenePath;
    }

    [SerializeField] private string title = "ASCENSION";
    [SerializeField] private Entry[] entries =
    {
        new Entry { label = "Campaign",            action = Action.NewCampaign },
        new Entry { label = "Test map (tower)",    action = Action.LoadScene, scenePath = "Assets/Scenes/ClimbingTower.unity" },
        new Entry { label = "Training area",       action = Action.LoadScene, scenePath = "Assets/Scenes/TestArena.unity" },
        new Entry { label = "Quit",                action = Action.Quit },
    };

    [Header("Placement")]
    [Tooltip("The camera (CenterEyeAnchor). If empty: Camera.main.")]
    [SerializeField] private Transform head;
    [SerializeField] private float distance = 1.6f;
    [Tooltip("Angle (degrees) between the gaze and the menu beyond which the menu comes back in front.")]
    [SerializeField] private float followAngle = 35f;
    [SerializeField] private float followSpeed = 3f;

    [Header("Appearance")]
    [SerializeField] private float textSize = 0.013f;
    [SerializeField] private Color titleColor = new Color(0.95f, 0.75f, 0.3f);
    [SerializeField] private Color optionColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.95f, 0.8f);
    [SerializeField] private Color panelColor = new Color(0.05f, 0.05f, 0.07f);

    [Tooltip("Delay before input is accepted (prevents confirming with a click carried over from the previous scene).")]
    [SerializeField] private float inputDelay = 0.5f;
    [Tooltip("The player cannot move while in the menu (Z/S are used for selection). Looking around remains possible.")]
    [SerializeField] private bool lockPlayer = true;

    private ClimbingLocomotion player;
    private Vector3 playerStart;

    private readonly MenuInput input = new MenuInput();
    private Transform menuRoot;
    private TextMesh[] optionTexts;
    private int selected;
    private bool following = true; // at start-up, place the menu directly in front
    private bool chosen;

    /// <summary>Index of the currently highlighted entry.</summary>
    public int Selected => selected;

    private void Start()
    {
        if (head == null && Camera.main != null) head = Camera.main.transform;
        player = FindFirstObjectByType<ClimbingLocomotion>();
        if (player != null)
        {
            playerStart = player.transform.position;
            // No gameplay UI in the menu (inventory, stamina, PC help).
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
        // Put the rig back in place (the CharacterController must be disabled to be teleported).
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

        // Keep priming during the start-up delay so held keys/buttons do not fire once it ends.
        if (chosen || Time.timeSinceLevelLoad < inputDelay) { input.Prime(); return; }
        input.Read(out bool up, out bool down, out bool confirm);
        if (up) Select(selected - 1);
        if (down) Select(selected + 1);
        if (confirm) Choose(selected);
    }

    // ------------------------------------------------------------------
    //  Selection
    // ------------------------------------------------------------------

    // Highlights an entry, wrapping around at both ends.
    private void Select(int index)
    {
        selected = (index % entries.Length + entries.Length) % entries.Length;
        Refresh();
    }

    /// <summary>Executes entry number <paramref name="index"/> (load a scene, start a new campaign, or quit).</summary>
    /// <param name="index">Index into the configured entries (not range-checked).</param>
    public void Choose(int index)
    {
        Entry e = entries[index];
        Debug.Log($"[MainMenu] Selected: {e.label}");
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
        chosen = false; // if loading failed, the menu stays usable
    }

    // ------------------------------------------------------------------
    //  Placement (smoothly follows the gaze)
    // ------------------------------------------------------------------

    private void FollowHead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up); // looking straight up/down
        forward.Normalize();
        Vector3 target = head.position + forward * distance;

        Vector3 toMenu = Vector3.ProjectOnPlane(menuRoot.position - head.position, Vector3.up);
        if (Vector3.Angle(forward, toMenu) > followAngle) following = true;

        if (following)
        {
            // The panel is created at the origin: the very first placement snaps instead of lerping.
            bool snap = menuRoot.position == Vector3.zero;
            menuRoot.position = snap ? target : Vector3.Lerp(menuRoot.position, target, followSpeed * Time.deltaTime);
            if (Vector3.Distance(menuRoot.position, target) < 0.02f) following = false;
        }
        else
        {
            // Keep the right height (the player may stand up / sit down in VR).
            Vector3 p = menuRoot.position;
            p.y = Mathf.Lerp(p.y, head.position.y, followSpeed * Time.deltaTime);
            menuRoot.position = p;
        }
        menuRoot.rotation = Quaternion.LookRotation(menuRoot.position - head.position, Vector3.up);
    }

    // ------------------------------------------------------------------
    //  Display
    // ------------------------------------------------------------------

    private void BuildMenu()
    {
        menuRoot = new GameObject("Menu_Principal_Panneau").transform;
        menuRoot.position = Vector3.zero;

        // Dark background.
        var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name = "Fond";
        Destroy(panel.GetComponent<Collider>());
        panel.transform.SetParent(menuRoot, false);
        panel.transform.localPosition = new Vector3(0f, -0.08f, 0.02f);
        panel.transform.localScale = new Vector3(1.5f, 1.05f, 1f);
        var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        var panelMat = new Material(shader);
        // Set both URP (_BaseColor) and legacy (_Color) colour properties, whichever shader was found.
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
            "PC: mouse wheel or Z / S, then Enter or click\nVR: stick up / down, then trigger";
        Refresh();
    }

    // Creates a centred TextMesh child of the panel; a large fontSize with a small characterSize keeps text crisp.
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

    // Updates entry texts/colours to reflect the current selection.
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
