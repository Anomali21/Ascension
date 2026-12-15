using UnityEngine;

/// <summary>
/// MENU DE RÉAPPARITION (à mettre sur le rig, à côté de PlayerHealth).
///
/// À la mort, une fois l'écran noir, un menu apparaît DEVANT LES YEUX (donc visible en PC et en VR) :
///   - Réapparaître au checkpoint
///   - Recommencer au début (recharge la scène : monstres, objets, pitons remis à zéro)
///   - Menu principal
///   - Quitter
///
/// Contrôles :
///   voir MenuInput (PC : molette / Z-S + Entrée ou clic ; VR : stick + gâchette)
///
/// Le texte est un TextMesh affiché par-dessus le fondu au noir de PlayerDamageEffects.
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class RespawnMenu : MonoBehaviour
{
    [Tooltip("Délai entre la mort et l'apparition du menu (le temps que l'écran devienne noir).")]
    [SerializeField] private float showDelay = 1.3f;
    [Tooltip("Distance du menu devant les yeux (m). Doit être plus proche que les effets (0,3 m).")]
    [SerializeField] private float distance = 0.25f;
    [SerializeField] private float textSize = 0.0022f;
    [SerializeField] private Color titleColor = new Color(0.75f, 0.05f, 0.05f);
    [SerializeField] private Color optionColor = new Color(0.6f, 0.6f, 0.6f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.7f);

    [Header("Textes")]
    [SerializeField] private string title = "TU ES MORT";
    // Nom "menuOptions" (et pas "options") : l'ancienne liste à 3 entrées enregistrée dans les scènes est ignorée.
    [SerializeField] private string[] menuOptions = { "Réapparaître au checkpoint", "Recommencer au début", "Menu principal", "Quitter" };
    private string[] options => menuOptions;

    private PlayerHealth health;
    private Transform head;
    private Transform menuRoot;
    private TextMesh titleText;
    private TextMesh[] optionTexts;
    private int selected;
    private float showAt = -1f;
    private bool visible;

    private readonly MenuInput input = new MenuInput();

    public bool IsVisible => visible;
    public int Selected => selected;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
        health.WaitForRespawnRequest = true; // c'est le menu qui décide quand réapparaître
        var inv = GetComponent<PlayerInventory>();
        head = inv != null && inv.Head != null ? inv.Head : (Camera.main != null ? Camera.main.transform : transform);
        BuildMenu();
        SetVisible(false);
    }

    private void OnEnable()  { health.Died += OnDied; }
    private void OnDisable() { health.Died -= OnDied; }

    private void OnDied()
    {
        selected = 0;
        showAt = Time.unscaledTime + showDelay;
    }

    private void Update()
    {
        if (!visible)
        {
            if (showAt > 0f && Time.unscaledTime >= showAt) { showAt = -1f; SetVisible(true); input.Prime(); }
            return;
        }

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
        selected = (index % options.Length + options.Length) % options.Length;
        Refresh();
    }

    /// <summary>Valide l'option n° index (0 = checkpoint, 1 = début, 2 = menu principal, 3 = quitter).</summary>
    public void Choose(int index)
    {
        SetVisible(false);
        Debug.Log($"[RespawnMenu] Choix : {options[index]}");
        switch (index)
        {
            case 0: health.RequestRespawn(); break;
            // Recharger la scène remet tout à zéro (en campagne : même graine = même map).
            case 1: GameSession.ReloadCurrentScene(); break;
            case 2: GameSession.LoadScene(GameSession.MainMenuScene); break;
            default: GameSession.Quit(); break;
        }
    }

    // ------------------------------------------------------------------
    //  Affichage
    // ------------------------------------------------------------------

    private void BuildMenu()
    {
        menuRoot = new GameObject("Menu_Reapparition").transform;
        menuRoot.SetParent(head, false);
        menuRoot.localPosition = new Vector3(0f, 0f, distance);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        // Copie du matériau de la police, affichée APRÈS le fondu au noir (file d'attente 4010).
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
