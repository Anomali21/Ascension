using UnityEngine;

/// <summary>
/// Respawn menu. Put on the rig, next to <see cref="PlayerHealth"/>.
/// </summary>
/// <remarks>
/// <para>
/// On death, once the screen is black, a menu appears IN FRONT OF THE EYES (so it is visible both on PC and in VR):
/// </para>
/// <list type="number">
/// <item>Respawn at the checkpoint</item>
/// <item>Restart from the beginning (reloads the scene: monsters, items, pitons reset)</item>
/// <item>Main menu</item>
/// <item>Quit</item>
/// </list>
/// <para>
/// Controls: see <c>MenuInput</c> (PC: mouse wheel / Z-S (W-S) + Enter or click; VR: stick + trigger).
/// </para>
/// <para>
/// The text is a <see cref="TextMesh"/> rendered on top of <see cref="PlayerDamageEffects"/>' fade to black.
/// Setting this component makes <see cref="PlayerHealth"/> wait for the player's choice before respawning.
/// </para>
/// </remarks>
[RequireComponent(typeof(PlayerHealth))]
public class RespawnMenu : MonoBehaviour
{
    [Tooltip("Delay between death and the menu appearing (time for the screen to fade to black).")]
    [SerializeField] private float showDelay = 1.3f;
    [Tooltip("Distance of the menu in front of the eyes (m). Must be closer than the effects (0.3 m).")]
    [SerializeField] private float distance = 0.25f;
    [SerializeField] private float textSize = 0.0022f;
    [SerializeField] private Color titleColor = new Color(0.75f, 0.05f, 0.05f);
    [SerializeField] private Color optionColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.7f);

    [Header("Texts")]
    [SerializeField] private string title = "TU ES MORT";
    // Named "menuOptions" (not "options") so the old 3-entry list serialized in scenes is ignored.
    // The order must match the switch in Choose().
    [SerializeField] private string[] menuOptions = { "Réapparaître au checkpoint", "Recommencer au début", "Menu principal", "Quitter" };
    private string[] options => menuOptions;

    private PlayerHealth health;
    private Transform head;
    private Transform menuRoot;
    private TextMesh titleText;
    private TextMesh[] optionTexts;
    private int selected;
    private float showAt = -1f;   // unscaled time at which to show the menu; -1 = not scheduled
    private bool visible;

    private readonly MenuInput input = new MenuInput();

    /// <summary>True while the menu is displayed.</summary>
    public bool IsVisible => visible;
    /// <summary>Index of the currently highlighted option.</summary>
    public int Selected => selected;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        health.WaitForRespawnRequest = true; // the menu decides when to respawn
        var inv = GetComponent<PlayerInventory>();
        head = inv != null && inv.Head != null ? inv.Head : (Camera.main != null ? Camera.main.transform : transform);
        BuildMenu();
        SetVisible(false);
    }

    private void OnEnable()  { health.Died += OnDied; }
    private void OnDisable() { health.Died -= OnDied; }

    /// <summary>Schedules the menu to appear after <c>showDelay</c>, with the first option selected.</summary>
    private void OnDied()
    {
        selected = 0;
        showAt = Time.unscaledTime + showDelay;
    }

    private void Update()
    {
        if (!visible)
        {
            // Prime the input so a button already held at show time is not taken as a confirmation.
            if (showAt > 0f && Time.unscaledTime >= showAt) { showAt = -1f; SetVisible(true); input.Prime(); }
            return;
        }

        input.Read(out bool up, out bool down, out bool confirm);
        if (up) Select(selected - 1);
        if (down) Select(selected + 1);
        if (confirm) Choose(selected);
    }

    // ------------------------------------------------------------------
    //  Choice
    // ------------------------------------------------------------------

    /// <summary>Highlights an option, wrapping around at both ends.</summary>
    private void Select(int index)
    {
        selected = (index % options.Length + options.Length) % options.Length;
        Refresh();
    }

    /// <summary>Confirms an option and hides the menu.</summary>
    /// <param name="index">0 = respawn at checkpoint, 1 = restart from the beginning, 2 = main menu, 3 (or any other) = quit.</param>
    public void Choose(int index)
    {
        SetVisible(false);
        Debug.Log($"[RespawnMenu] Choix : {options[index]}");
        switch (index)
        {
            case 0: health.RequestRespawn(); break;
            // Reloading the scene resets everything (in campaign mode: same seed = same map).
            case 1: GameSession.ReloadCurrentScene(); break;
            case 2: GameSession.LoadScene(GameSession.MainMenuScene); break;
            default: GameSession.Quit(); break;
        }
    }

    // ------------------------------------------------------------------
    //  Display
    // ------------------------------------------------------------------

    /// <summary>Creates the title, option and help TextMeshes as children of the head.</summary>
    private void BuildMenu()
    {
        menuRoot = new GameObject("Menu_Reapparition").transform;
        menuRoot.SetParent(head, false);
        menuRoot.localPosition = new Vector3(0f, 0f, distance);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // Copy of the font material, rendered AFTER the fade to black (render queue 4010).
        var mat = new Material(font.material) { renderQueue = 4010 };

        titleText = CreateText("Titre", font, mat, new Vector3(0f, 0.045f, 0f), 1.6f);
        titleText.text = title;
        titleText.color = titleColor;

        optionTexts = new TextMesh[options.Length];
        for (int i = 0; i < options.Length; i++)
            optionTexts[i] = CreateText("Option_" + i, font, mat, new Vector3(0f, -0.005f - i * 0.022f, 0f), 1f);

        CreateText("Aide", font, mat, new Vector3(0f, -0.105f, 0f), 0.8f).text =
            "PC : molette / Z-S puis Entrée ou clic     VR : stick puis gâchette";
        Refresh();
    }

    /// <summary>Creates a centered TextMesh under the menu root using the shared overlay material.</summary>
    /// <param name="scale">Relative character size (1 = option text size).</param>
    private TextMesh CreateText(string name, Font font, Material mat, Vector3 localPos, float scale)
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
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return tm;
    }

    /// <summary>Updates option texts and colors to reflect the current selection.</summary>
    private void Refresh()
    {
        if (optionTexts == null) return;
        for (int i = 0; i < optionTexts.Length; i++)
        {
            bool sel = i == selected;
            optionTexts[i].text = sel ? $"> {options[i]} <" : options[i];
            optionTexts[i].color = sel ? selectedColor : optionColor;
        }
    }

    private void SetVisible(bool on)
    {
        visible = on;
        if (menuRoot != null) menuRoot.gameObject.SetActive(on);
        if (on) Refresh();
    }
}
