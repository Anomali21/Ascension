using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// INVENTAIRE DU JOUEUR (à mettre sur la racine du rig, à côté de ClimbingLocomotion).
///
/// Chaque MAIN tient son propre objet (ou RIEN). Pensé pour être utilisé SANS LÂCHER LES PRISES :
///
///   VR (manettes Touch) — les grips (majeur) restent pour grimper :
///     APPUYER sur A (main droite) ou X (main gauche) : ouvre le menu à côté de cette main
///        - stick de la même main haut/bas : choisir (la 1re ligne = "Rien en main")
///        - RE-APPUYER sur A / X : la main prend l'objet choisi et le menu se ferme
///     Gâchette INDEX : utiliser l'objet de CETTE main
///
///   PC (clavier + souris) — on joue avec un seul objet (celui de la main droite) :
///     Molette ou touches 1..9 : choisir l'objet      0 : rien en main
///     TAB (maintenir) : afficher l'inventaire          E : utiliser l'objet
///
/// Les objets sont des enfants (créés au démarrage depuis "Starting Items", ou ramassés avec ItemPickup).
/// </summary>
public class PlayerInventory : MonoBehaviour
{
    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private ClimbingLocomotion locomotion;
    [SerializeField] private DesktopClimbSimulator desktop;
    [Tooltip("La caméra (CenterEyeAnchor).")]
    [SerializeField] private Transform head;
    [SerializeField] private ClimbHand leftHand;
    [SerializeField] private ClimbHand rightHand;

    [Header("Objets de départ (prefabs)")]
    [SerializeField] private Item[] startingItems;
    [Tooltip("Au départ, la main droite tient le 1er objet (sinon : rien en main).")]
    [SerializeField] private bool equipFirstItem = false;

    [Header("Contrôles PC")]
    [SerializeField] private InputAction useAction = new InputAction("Use Item", InputActionType.Button, "<Keyboard>/e");
    [SerializeField] private InputAction scrollAction = new InputAction("Scroll Items", InputActionType.Value, "<Mouse>/scroll/y");
    [SerializeField] private InputAction showAction = new InputAction("Show Inventory", InputActionType.Button, "<Keyboard>/tab");

    [Header("Contrôles VR")]
    [Tooltip("Le stick doit dépasser cette valeur pour changer de ligne dans le menu.")]
    [SerializeField, Range(0.3f, 1f)] private float stickThreshold = 0.5f;
    [Tooltip("Correction de visée (°). Avec OpenXR, l'ancre de la manette suit la POIGNÉE, pas la direction où l'on pointe :\n" +
             "le SDK Meta corrige de -60° autour de X. Si les objets partent encore de travers, ajuster ici.")]
    [SerializeField] private Vector3 aimOffsetEuler = new Vector3(-60f, 0f, 0f);

    [Header("Debug")]
    [Tooltip("Écrit dans la console chaque utilisation d'objet.")]
    [SerializeField] private bool logUses = true;

    // ---- État ----
    private readonly List<Item> items = new List<Item>();
    private Item leftItem, rightItem;      // null = rien en main
    private ClimbHand menuHand;            // main dont le menu est ouvert (null = fermé)
    private int menuIndex;                 // ligne surlignée : 0 = "Rien", 1.. = items[i - 1]
    private bool stickWasPushed;
    private bool rightMenuWasHeld, leftMenuWasHeld;
    private bool useWasPressed;
    private readonly bool[] digitWasDown = new bool[10];
    private Transform itemsRoot;
    private PlayerHealth health;
    private float lastChangeTime = -100f;

    /// <summary>Appelé quand la liste ou un objet en main change (pour l'affichage).</summary>
    public event Action Changed;

    public IReadOnlyList<Item> Items => items;
    public bool IsDesktop => desktop != null && desktop.IsDesktopActive;
    public ClimbHand LeftHand => leftHand;
    public ClimbHand RightHand => rightHand;
    public Transform Head => head;
    public ClimbingLocomotion Locomotion => locomotion;

    /// <summary>L'objet de la main droite (c'est aussi celui utilisé en PC). null = rien.</summary>
    public Item SelectedItem => rightItem;
    /// <summary>Index de l'objet de la main droite (-1 = rien en main).</summary>
    public int SelectedIndex => rightItem != null ? items.IndexOf(rightItem) : -1;

    /// <summary>Menu ouvert : sur quelle main (null = fermé), et quelle ligne est surlignée.</summary>
    public ClimbHand MenuHand => menuHand;
    public int MenuIndex => menuIndex;

    /// <summary>Le menu de la main gauche utilise le stick gauche : il ne faut pas marcher en même temps.</summary>
    public bool BlocksLeftStick => menuHand != null && menuHand == leftHand;

    /// <summary>PC : l'inventaire est affiché (TAB maintenu, ou juste après un changement).</summary>
    public bool ShowDesktopBar => showAction.IsPressed() || Time.time - lastChangeTime < 2f;

    /// <summary>L'objet tenu par cette main (null = rien).</summary>
    public Item ItemIn(ClimbHand hand) => hand == null ? null : hand == leftHand ? leftItem : rightItem;

    /// <summary>La main qui tient cet objet (null = aucune).</summary>
    public ClimbHand HandHolding(Item item)
    {
        if (item == null) return null;
        if (item == rightItem) return rightHand;
        if (item == leftItem) return leftHand;
        return null;
    }

    private void Awake()
    {
        if (locomotion == null) locomotion = GetComponent<ClimbingLocomotion>();
        if (desktop == null) desktop = GetComponent<DesktopClimbSimulator>();
        health = GetComponent<PlayerHealth>();
        if (head == null && Camera.main != null) head = Camera.main.transform;

        // Mains : on cherche les ClimbHand gauche/droite dans les enfants.
        foreach (ClimbHand h in GetComponentsInChildren<ClimbHand>(true))
        {
            if (h.HandSide == ClimbHand.Side.Left) { if (leftHand == null) leftHand = h; }
            else if (rightHand == null) rightHand = h;
        }

        itemsRoot = new GameObject("Items").transform;
        itemsRoot.SetParent(transform, false);

        // Objets déjà placés en enfant dans la scène.
        foreach (Item it in GetComponentsInChildren<Item>(true)) Register(it);
        // Objets de départ.
        if (startingItems != null)
            foreach (Item prefab in startingItems) if (prefab != null) AddItem(prefab, 0);

        if (equipFirstItem && items.Count > 0) rightItem = items[0];
    }

    private void OnEnable()  { useAction.Enable(); scrollAction.Enable(); showAction.Enable(); }
    private void OnDisable() { useAction.Disable(); scrollAction.Disable(); showAction.Disable(); }

    private void Update()
    {
        if (health != null && health.IsDead) { menuHand = null; return; } // pas d'objets pendant la mort
        if (IsDesktop) ReadDesktopInput();
        else ReadVRInput();
    }

    // ------------------------------------------------------------------
    //  Entrées PC
    // ------------------------------------------------------------------

    private void ReadDesktopInput()
    {
        menuHand = null;

        // Molette : vers le haut = objet précédent, vers le bas = suivant. "Rien" fait partie du cycle.
        float scroll = scrollAction.ReadValue<float>();
        if (scroll > 0.1f) Select(SelectedIndex - 1);
        else if (scroll < -0.1f) Select(SelectedIndex + 1);

        // Touches 0..9 (position physique : sur un AZERTY, ce sont les touches à, &, é, "...).
        // On détecte nous-mêmes le moment où la touche s'enfonce (était relâchée, est appuyée).
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            for (int i = 0; i < 10; i++)
            {
                bool down = kb[i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1)].isPressed;
                if (down && !digitWasDown[i]) Select(i - 1, wrap: false); // 0 -> -1 = rien
                digitWasDown[i] = down;
            }
        }

        bool usePressed = useAction.IsPressed();
        bool useJustPressed = usePressed && !useWasPressed;
        useWasPressed = usePressed;
        if (useJustPressed)
        {
            // En PC, l'objet "part" de la caméra ; la main utilisée est une main libre si possible.
            ClimbHand hand = rightHand != null && !rightHand.IsGrabbing ? rightHand
                           : leftHand != null && !leftHand.IsGrabbing ? leftHand : rightHand;
            UseSelected(hand, head.position, head.forward);
        }
    }

    // ------------------------------------------------------------------
    //  Entrées VR
    // ------------------------------------------------------------------

    private void ReadVRInput()
    {
        if (Time.time >= hapticStopTime && hapticStopTime > 0f)
        {
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            hapticStopTime = 0f;
        }

        // A (droite) / X (gauche) : Button.One sur chaque manette. On détecte nous-mêmes l'appui (front montant).
        bool rightHeld = OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch);
        bool leftHeld  = OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LTouch);
        bool rightPressed = rightHeld && !rightMenuWasHeld;
        bool leftPressed  = leftHeld && !leftMenuWasHeld;
        rightMenuWasHeld = rightHeld;
        leftMenuWasHeld = leftHeld;

        // 1re pression : ouvre le menu de cette main. 2e pression (même main) : prend l'objet et ferme.
        // Pression sur l'autre main pendant que le menu est ouvert : le menu passe sur l'autre main.
        if (rightPressed && rightHand != null)
        {
            if (menuHand == rightHand) CloseMenu(confirm: true); else OpenMenu(rightHand);
        }
        else if (leftPressed && leftHand != null)
        {
            if (menuHand == leftHand) CloseMenu(confirm: true); else OpenMenu(leftHand);
        }

        if (menuHand != null)
        {
            // Stick de la même main : un coup en haut/bas = une ligne (il faut le relâcher entre deux).
            float y = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, Controller(menuHand)).y;
            bool pushed = Mathf.Abs(y) > stickThreshold;
            if (pushed && !stickWasPushed) MoveMenu(y > 0f ? -1 : 1); // haut = ligne du dessus
            stickWasPushed = pushed;
        }

        // Gâchette index : utiliser l'objet de CETTE main (le grip du majeur reste libre pour grimper).
        if (leftHand != null && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch))
            UseSelected(leftHand, leftHand.transform.position, AimDirection(leftHand));
        if (rightHand != null && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch))
            UseSelected(rightHand, rightHand.transform.position, AimDirection(rightHand));
    }

    /// <summary>Direction où la manette POINTE (VR), corrigée de l'angle de la poignée. PC : le regard.</summary>
    public Vector3 AimDirection(ClimbHand hand)
    {
        if (IsDesktop || hand == null) return head != null ? head.forward : transform.forward;
        return hand.transform.rotation * Quaternion.Euler(aimOffsetEuler) * Vector3.forward;
    }

    // ------------------------------------------------------------------
    //  Menu de main (VR)
    // ------------------------------------------------------------------

    /// <summary>Ouvre le menu sur cette main ; la ligne surlignée = l'objet qu'elle tient déjà.</summary>
    public void OpenMenu(ClimbHand hand)
    {
        menuHand = hand;
        Item current = ItemIn(hand);
        menuIndex = current != null ? items.IndexOf(current) + 1 : 0;
        stickWasPushed = true; // il faut d'abord relâcher le stick
        if (logUses) Debug.Log($"[Inventaire] Menu ouvert : main {(hand == leftHand ? "gauche" : "droite")}");
        Buzz(hand);
        Changed?.Invoke();
    }

    /// <summary>Monte (-1) ou descend (+1) d'une ligne, en bouclant. Ligne 0 = "Rien".</summary>
    public void MoveMenu(int delta)
    {
        if (menuHand == null) return;
        int count = items.Count + 1;
        menuIndex = ((menuIndex + delta) % count + count) % count;
        Buzz(menuHand);
        Changed?.Invoke();
    }

    /// <summary>Ferme le menu ; confirm = la main prend l'objet surligné.</summary>
    public void CloseMenu(bool confirm)
    {
        if (menuHand == null) return;
        ClimbHand hand = menuHand;
        menuHand = null;
        if (confirm) Equip(hand, menuIndex > 0 && menuIndex <= items.Count ? items[menuIndex - 1] : null);
        Changed?.Invoke();
    }

    /// <summary>
    /// Met cet objet (null = rien) dans cette main. Un objet ne peut être que dans UNE main :
    /// s'il était dans l'autre, l'autre main se retrouve vide.
    /// Returns false (and does nothing) when giving an item to a hand that is currently gripping a hold.
    /// </summary>
    public bool Equip(ClimbHand hand, Item item)
    {
        // A hand hanging on a hold cannot take an item (an item-holding hand cannot climb).
        if (item != null && hand != null && hand.IsGrabbing)
        {
            if (logUses) Debug.Log($"[Inventaire] Main {(hand == leftHand ? "gauche" : "droite")} accrochée : impossible de prendre {item.DisplayName}");
            Buzz(hand);
            return false;
        }
        bool left = hand != null && hand == leftHand;
        if (item != null)
        {
            if (left && rightItem == item) rightItem = null;
            if (!left && leftItem == item) leftItem = null;
        }
        if (left) leftItem = item; else rightItem = item;

        lastChangeTime = Time.time;
        if (logUses) Debug.Log($"[Inventaire] Main {(left ? "gauche" : "droite")} : {(item != null ? item.DisplayName : "rien")}");
        Changed?.Invoke();
        return true;
    }

    private float hapticStopTime;

    private void Buzz(ClimbHand hand)
    {
        if (IsDesktop || hand == null) return;
        OVRInput.SetControllerVibration(1f, 0.25f, Controller(hand));
        hapticStopTime = Time.time + 0.06f;
    }

    private OVRInput.Controller Controller(ClimbHand hand) =>
        hand == leftHand ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

    // ------------------------------------------------------------------
    //  Utilisation / sélection
    // ------------------------------------------------------------------

    /// <summary>
    /// Utilise l'objet de cette main (PC : l'objet choisi, quelle que soit la main).
    /// Renvoie true si ça a marché ; false si la main est vide.
    /// </summary>
    public bool UseSelected(ClimbHand hand, Vector3 origin, Vector3 direction)
    {
        if (menuHand != null) return false; // on est en train de choisir : pas d'action
        Item item = IsDesktop || hand == null ? rightItem : ItemIn(hand);
        if (item == null) return false;
        var ctx = new ItemUseContext
        {
            Inventory = this, Locomotion = locomotion, Head = head,
            Hand = hand, Origin = origin, Direction = direction.normalized,
        };
        bool used = item.TryUse(ctx);
        if (logUses) Debug.Log($"[Inventaire] {item.DisplayName} : {(used ? "utilisé" : "impossible maintenant")}");
        Changed?.Invoke();
        return used;
    }

    /// <summary>
    /// PC : choisit l'objet n° index pour la main droite (-1 = rien en main).
    /// wrap = boucler (en passant par "rien").
    /// </summary>
    public void Select(int index, bool wrap = true)
    {
        int count = items.Count + 1; // + "rien"
        if (wrap) index = ((index + 1) % count + count) % count - 1;
        else if (index < -1 || index >= items.Count) return;
        Item item = index >= 0 ? items[index] : null;
        if (item == rightItem) return;
        Equip(rightHand, item);
    }

    // ------------------------------------------------------------------
    //  Ajout / retrait
    // ------------------------------------------------------------------

    /// <summary>
    /// Ajoute un objet depuis un prefab. S'il y en a déjà un avec le même id, on ajoute
    /// des charges à la place (extraCharges = nombre de charges ajoutées ; 0 = celles du prefab).
    /// </summary>
    public Item AddItem(Item prefab, int extraCharges)
    {
        Item existing = Find(prefab.Id);
        if (existing != null)
        {
            existing.AddCharges(extraCharges > 0 ? extraCharges : Mathf.Max(1, prefab.Charges));
            Changed?.Invoke();
            return existing;
        }

        Item item = Instantiate(prefab, itemsRoot);
        item.name = prefab.name;
        Register(item);
        return item;
    }

    /// <summary>Cherche un objet par son id (null si absent).</summary>
    public Item Find(string id)
    {
        foreach (Item it in items) if (it.Id == id) return it;
        return null;
    }

    /// <summary>Retire un objet de l'inventaire et le détruit (la main qui le tenait devient vide).</summary>
    public void RemoveItem(Item item)
    {
        int index = items.IndexOf(item);
        if (index < 0) return;
        items.RemoveAt(index);
        if (leftItem == item) leftItem = null;
        if (rightItem == item) rightItem = null;
        if (menuHand != null) menuIndex = Mathf.Clamp(menuIndex, 0, items.Count);
        Destroy(item.gameObject);
        Changed?.Invoke();
    }

    private void Register(Item item)
    {
        if (items.Contains(item)) return;
        items.Add(item);
        item.SetOwner(this);
        lastChangeTime = Time.time;
        Changed?.Invoke();
    }
}
