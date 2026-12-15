using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's inventory (place it on the rig root, next to <see cref="ClimbingLocomotion"/>).
/// </summary>
/// <remarks>
/// Each HAND holds its own item (or NOTHING). Designed to be used WITHOUT LETTING GO OF THE HOLDS.
/// A hand that is gripping a hold cannot take an item, and a hand holding an item cannot grab holds.
/// <para>
/// VR (Touch controllers) — the grips (middle finger) stay dedicated to climbing:
/// <list type="bullet">
/// <item>PRESS A (right hand) or X (left hand): opens the menu next to that hand.
///   Same-hand stick up/down: choose a line (the first line is "nothing in hand").
///   PRESS A / X AGAIN: the hand takes the chosen item and the menu closes.
///   Pressing the other hand's button while a menu is open moves the menu to that hand.</item>
/// <item>INDEX trigger: use the item held by THAT hand.</item>
/// </list>
/// </para>
/// <para>
/// Desktop (keyboard + mouse) — a single item is used (the right hand's item):
/// <list type="bullet">
/// <item>Mouse wheel or keys 1..9: choose an item; 0: empty hand.</item>
/// <item>TAB (hold): show the inventory; E: use the item.</item>
/// </list>
/// </para>
/// Items are child GameObjects (instantiated at startup from "Starting Items", or picked up via <see cref="ItemPickup"/>).
/// </remarks>
public class PlayerInventory : MonoBehaviour
{
    [Header("References (found automatically if empty)")]
    [SerializeField] private ClimbingLocomotion locomotion;
    [SerializeField] private DesktopClimbSimulator desktop;
    [Tooltip("The camera (CenterEyeAnchor).")]
    [SerializeField] private Transform head;
    [SerializeField] private ClimbHand leftHand;
    [SerializeField] private ClimbHand rightHand;

    [Header("Starting items (prefabs)")]
    [SerializeField] private Item[] startingItems;
    [Tooltip("At startup, the right hand holds the first item (otherwise: empty hand).")]
    [SerializeField] private bool equipFirstItem = false;

    [Header("Desktop controls")]
    [SerializeField] private InputAction useAction = new InputAction("Use Item", InputActionType.Button, "<Keyboard>/e");
    [SerializeField] private InputAction scrollAction = new InputAction("Scroll Items", InputActionType.Value, "<Mouse>/scroll/y");
    [SerializeField] private InputAction showAction = new InputAction("Show Inventory", InputActionType.Button, "<Keyboard>/tab");

    [Header("VR controls")]
    [Tooltip("The stick must exceed this value to move to another line in the menu.")]
    [SerializeField, Range(0.3f, 1f)] private float stickThreshold = 0.5f;
    [Tooltip("Aim correction (°). The OVR controller anchor already points along the controller (+Z forward),\n" +
             "so 0 = throw straight where the controller points. Only adjust if items fly off at an angle.")]
    [SerializeField] private Vector3 aimOffsetEuler = Vector3.zero;

    [Header("Debug")]
    [Tooltip("Logs every item use to the console.")]
    [SerializeField] private bool logUses = true;

    // ---- State ----
    private readonly List<Item> items = new List<Item>();
    private Item leftItem, rightItem;      // null = empty hand
    private ClimbHand menuHand;            // hand whose menu is open (null = closed)
    private int menuIndex;                 // highlighted line: 0 = "nothing", 1.. = items[i - 1]
    private bool stickWasPushed;
    private bool rightMenuWasHeld, leftMenuWasHeld;
    private bool useWasPressed;
    private readonly bool[] digitWasDown = new bool[10];
    private Transform itemsRoot;
    private PlayerHealth health;
    private float lastChangeTime = -100f;

    /// <summary>Raised when the item list, a held item or the menu state changes (used by the display).</summary>
    public event Action Changed;

    /// <summary>All owned items, in display order.</summary>
    public IReadOnlyList<Item> Items => items;
    /// <summary>True when the desktop (keyboard + mouse) simulator is active.</summary>
    public bool IsDesktop => desktop != null && desktop.IsDesktopActive;
    /// <summary>The left climbing hand.</summary>
    public ClimbHand LeftHand => leftHand;
    /// <summary>The right climbing hand.</summary>
    public ClimbHand RightHand => rightHand;
    /// <summary>The head / camera transform.</summary>
    public Transform Head => head;
    /// <summary>The player's locomotion component.</summary>
    public ClimbingLocomotion Locomotion => locomotion;

    /// <summary>The right hand's item (also the one used on desktop). Null = nothing.</summary>
    public Item SelectedItem => rightItem;
    /// <summary>Index of the right hand's item in <see cref="Items"/> (-1 = empty hand).</summary>
    public int SelectedIndex => rightItem != null ? items.IndexOf(rightItem) : -1;

    /// <summary>Hand whose VR menu is open (null = closed).</summary>
    public ClimbHand MenuHand => menuHand;
    /// <summary>Highlighted menu line: 0 = "nothing", n = <c>Items[n - 1]</c>.</summary>
    public int MenuIndex => menuIndex;

    /// <summary>The left hand's menu uses the left stick: locomotion must not walk at the same time.</summary>
    public bool BlocksLeftStick => menuHand != null && menuHand == leftHand;

    /// <summary>Desktop: the inventory bar is shown (TAB held, or within 2 s after a change).</summary>
    public bool ShowDesktopBar => showAction.IsPressed() || Time.time - lastChangeTime < 2f;

    /// <summary>The item held by this hand (null = nothing).</summary>
    /// <param name="hand">Left or right hand.</param>
    public Item ItemIn(ClimbHand hand) => hand == null ? null : hand == leftHand ? leftItem : rightItem;

    /// <summary>The hand holding this item (null = none).</summary>
    /// <param name="item">Item to look up.</param>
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

        // Hands: find the left/right ClimbHand among the children.
        foreach (ClimbHand h in GetComponentsInChildren<ClimbHand>(true))
        {
            if (h.HandSide == ClimbHand.Side.Left) { if (leftHand == null) leftHand = h; }
            else if (rightHand == null) rightHand = h;
        }

        itemsRoot = new GameObject("Items").transform;
        itemsRoot.SetParent(transform, false);

        // Items already placed as children in the scene.
        foreach (Item it in GetComponentsInChildren<Item>(true)) Register(it);
        // Starting items.
        if (startingItems != null)
            foreach (Item prefab in startingItems) if (prefab != null) AddItem(prefab, 0);

        if (equipFirstItem && items.Count > 0) rightItem = items[0];
    }

    private void OnEnable()  { useAction.Enable(); scrollAction.Enable(); showAction.Enable(); }
    private void OnDisable() { useAction.Disable(); scrollAction.Disable(); showAction.Disable(); }

    private void Update()
    {
        if (health != null && health.IsDead) { menuHand = null; return; } // no items while dead
        if (IsDesktop) ReadDesktopInput();
        else ReadVRInput();
    }

    // ------------------------------------------------------------------
    //  Desktop input
    // ------------------------------------------------------------------

    private void ReadDesktopInput()
    {
        menuHand = null;

        // Wheel: up = previous item, down = next. "Nothing" is part of the cycle.
        float scroll = scrollAction.ReadValue<float>();
        if (scroll > 0.1f) Select(SelectedIndex - 1);
        else if (scroll < -0.1f) Select(SelectedIndex + 1);

        // Keys 0..9 (physical position: on AZERTY these are the à, &, é, "... keys).
        // Edge detection is done manually (was released, is now pressed).
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            for (int i = 0; i < 10; i++)
            {
                bool down = kb[i == 0 ? Key.Digit0 : Key.Digit1 + (i - 1)].isPressed;
                if (down && !digitWasDown[i]) Select(i - 1, wrap: false); // 0 -> -1 = nothing
                digitWasDown[i] = down;
            }
        }

        bool usePressed = useAction.IsPressed();
        bool useJustPressed = usePressed && !useWasPressed;
        useWasPressed = usePressed;
        if (useJustPressed)
        {
            // On desktop the item acts from the camera; the hand reported is a free hand if possible.
            ClimbHand hand = rightHand != null && !rightHand.IsGrabbing ? rightHand
                           : leftHand != null && !leftHand.IsGrabbing ? leftHand : rightHand;
            UseSelected(hand, head.position, head.forward);
        }
    }

    // ------------------------------------------------------------------
    //  VR input
    // ------------------------------------------------------------------

    private void ReadVRInput()
    {
        // Stop the short haptic pulse started by Buzz() once its time is up.
        if (Time.time >= hapticStopTime && hapticStopTime > 0f)
        {
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
            OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
            hapticStopTime = 0f;
        }

        // A (right) / X (left): Button.One on each controller. Press detection is done manually (rising edge).
        bool rightHeld = OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch);
        bool leftHeld  = OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LTouch);
        bool rightPressed = rightHeld && !rightMenuWasHeld;
        bool leftPressed  = leftHeld && !leftMenuWasHeld;
        rightMenuWasHeld = rightHeld;
        leftMenuWasHeld = leftHeld;

        // 1st press: opens that hand's menu. 2nd press (same hand): takes the item and closes.
        // Pressing the other hand's button while the menu is open moves the menu to that hand.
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
            // Same-hand stick: one flick up/down = one line (the stick must return to center in between).
            float y = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, Controller(menuHand)).y;
            bool pushed = Mathf.Abs(y) > stickThreshold;
            if (pushed && !stickWasPushed) MoveMenu(y > 0f ? -1 : 1); // up = line above
            stickWasPushed = pushed;
        }

        // Index trigger: use THAT hand's item (the middle-finger grip stays free for climbing).
        if (leftHand != null && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.LTouch))
            UseSelected(leftHand, leftHand.transform.position, AimDirection(leftHand));
        if (rightHand != null && OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch))
            UseSelected(rightHand, rightHand.transform.position, AimDirection(rightHand));
    }

    /// <summary>
    /// Direction the controller POINTS at (VR), corrected for the grip angle via <c>aimOffsetEuler</c>.
    /// Desktop (or null hand): the view direction.
    /// </summary>
    /// <param name="hand">The aiming hand.</param>
    /// <returns>World-space aim direction.</returns>
    public Vector3 AimDirection(ClimbHand hand)
    {
        if (IsDesktop || hand == null) return head != null ? head.forward : transform.forward;
        return hand.transform.rotation * Quaternion.Euler(aimOffsetEuler) * Vector3.forward;
    }

    // ------------------------------------------------------------------
    //  Hand menu (VR)
    // ------------------------------------------------------------------

    /// <summary>Opens the menu on this hand; the highlighted line starts on the item it already holds.</summary>
    /// <param name="hand">Hand to attach the menu to.</param>
    public void OpenMenu(ClimbHand hand)
    {
        menuHand = hand;
        Item current = ItemIn(hand);
        menuIndex = current != null ? items.IndexOf(current) + 1 : 0;
        stickWasPushed = true; // the stick must be released first
        if (logUses) Debug.Log($"[Inventaire] Menu ouvert : main {(hand == leftHand ? "gauche" : "droite")}");
        Buzz(hand);
        Changed?.Invoke();
    }

    /// <summary>Moves the highlight up (-1) or down (+1) by one line, wrapping around. Line 0 = "nothing".</summary>
    /// <param name="delta">-1 = up, +1 = down.</param>
    public void MoveMenu(int delta)
    {
        if (menuHand == null) return;
        int count = items.Count + 1;
        menuIndex = ((menuIndex + delta) % count + count) % count;
        Buzz(menuHand);
        Changed?.Invoke();
    }

    /// <summary>Closes the menu.</summary>
    /// <param name="confirm">If true, the menu hand takes the highlighted item (see <see cref="Equip"/>).</param>
    public void CloseMenu(bool confirm)
    {
        if (menuHand == null) return;
        ClimbHand hand = menuHand;
        menuHand = null;
        if (confirm) Equip(hand, menuIndex > 0 && menuIndex <= items.Count ? items[menuIndex - 1] : null);
        Changed?.Invoke();
    }

    /// <summary>
    /// Puts this item (null = nothing) in this hand. An item can only be in ONE hand:
    /// if it was in the other hand, that hand becomes empty.
    /// </summary>
    /// <param name="hand">Target hand (null is treated as the right hand).</param>
    /// <param name="item">Item to equip, or null to empty the hand.</param>
    /// <returns>
    /// False (and does nothing) when giving an item to a hand that is currently gripping a hold; true otherwise.
    /// </returns>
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

    // Time.time at which the current haptic pulse must be stopped (0 = no pulse running).
    private float hapticStopTime;

    /// <summary>Short haptic tick on the given hand's controller (VR only).</summary>
    private void Buzz(ClimbHand hand)
    {
        if (IsDesktop || hand == null) return;
        OVRInput.SetControllerVibration(1f, 0.25f, Controller(hand));
        hapticStopTime = Time.time + 0.06f;
    }

    /// <summary>Maps a hand to its OVR Touch controller.</summary>
    private OVRInput.Controller Controller(ClimbHand hand) =>
        hand == leftHand ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

    // ------------------------------------------------------------------
    //  Use / selection
    // ------------------------------------------------------------------

    /// <summary>
    /// Uses the item held by this hand (desktop: the selected right-hand item, whatever the hand).
    /// Ignored while a menu is open.
    /// </summary>
    /// <param name="hand">The using hand (passed to the item in the context).</param>
    /// <param name="origin">World-space origin of the action.</param>
    /// <param name="direction">Direction of the action (normalized here).</param>
    /// <returns>True if the use succeeded; false if the hand is empty, a menu is open, or the item refused.</returns>
    public bool UseSelected(ClimbHand hand, Vector3 origin, Vector3 direction)
    {
        if (menuHand != null) return false; // the player is choosing an item: no action
        Item item = IsDesktop || hand == null ? rightItem : ItemIn(hand);
        var ctx = new ItemUseContext
        {
            Inventory = this, Locomotion = locomotion, Head = head,
            Hand = hand, Origin = origin, Direction = direction.normalized,
        };
        if (item == null)
        {
            // Empty hand: an item away from the player may answer (e.g. recalling the thrown bar into this hand).
            foreach (Item it in items)
            {
                if (!it.OnEmptyHandUse(ctx)) continue;
                if (logUses) Debug.Log($"[Inventaire] {it.DisplayName} : rappelé (main vide)");
                Changed?.Invoke();
                return true;
            }
            return false;
        }
        bool used = item.TryUse(ctx);
        if (logUses) Debug.Log($"[Inventaire] {item.DisplayName} : {(used ? "utilisé" : "impossible maintenant")}");
        Changed?.Invoke();
        return used;
    }

    /// <summary>
    /// Desktop: equips item number <paramref name="index"/> in the right hand (-1 = empty hand).
    /// </summary>
    /// <param name="index">Item index in <see cref="Items"/>, or -1 for nothing.</param>
    /// <param name="wrap">If true, wraps around (going through "nothing"); if false, out-of-range indices are ignored.</param>
    public void Select(int index, bool wrap = true)
    {
        int count = items.Count + 1; // + "nothing"
        if (wrap) index = ((index + 1) % count + count) % count - 1;
        else if (index < -1 || index >= items.Count) return;
        Item item = index >= 0 ? items[index] : null;
        if (item == rightItem) return;
        Equip(rightHand, item);
    }

    // ------------------------------------------------------------------
    //  Adding / removing
    // ------------------------------------------------------------------

    /// <summary>
    /// Adds an item from a prefab. If an item with the same id already exists, charges are added
    /// to it instead.
    /// </summary>
    /// <param name="prefab">Item prefab to instantiate.</param>
    /// <param name="extraCharges">Charges to add when stacking; 0 = the prefab's charges (at least 1).</param>
    /// <returns>The new or existing item instance.</returns>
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

    /// <summary>Finds an item by its id.</summary>
    /// <param name="id">Item id (see <see cref="Item.Id"/>).</param>
    /// <returns>The item, or null if absent.</returns>
    public Item Find(string id)
    {
        foreach (Item it in items) if (it.Id == id) return it;
        return null;
    }

    /// <summary>Removes an item from the inventory and destroys it (the hand holding it becomes empty).</summary>
    /// <param name="item">Item to remove; ignored if not owned.</param>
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

    /// <summary>Adds an existing item instance to the list and sets this inventory as its owner.</summary>
    private void Register(Item item)
    {
        if (items.Contains(item)) return;
        items.Add(item);
        item.SetOwner(this);
        lastChangeTime = Time.time;
        Changed?.Invoke();
    }
}
