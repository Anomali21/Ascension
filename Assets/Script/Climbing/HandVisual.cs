using UnityEngine;

/// <summary>
/// Procedural, low-poly hand model rendered on a <see cref="ClimbHand"/> anchor.
/// </summary>
/// <remarks>
/// <para>
/// Replaces the stamina sphere previously drawn by <see cref="HandStamina"/>. The hand is built at runtime
/// from box primitives (palm, four three-segment fingers, a three-segment thumb), so no external asset is needed.
/// </para>
/// <para><b>Responsibilities</b></para>
/// <list type="bullet">
/// <item><description>Finger pose: relaxed, half-closed while a hold is in reach, closed fist while gripping
/// a hold or holding an item. Poses are blended smoothly every frame.</description></item>
/// <item><description>Stamina feedback: the skin tint blends toward red as stamina drops, and blinks dark red
/// when the hand is exhausted.</description></item>
/// <item><description>Held item: shows the item currently equipped in this hand (its preview model, otherwise
/// a small colored cube) inside the fist. Items that render their own held model
/// (<see cref="Item.HasOwnHeldModel"/>) are skipped.</description></item>
/// </list>
/// <para><b>Coordinate frames</b></para>
/// <para>
/// The hand is modelled in a "hand frame" (right hand, palm down, fingers along +Z, thumb on -X, wrist at the origin).
/// It is mapped to the controller anchor (OVR convention: +Z points forward along the controller, +Y up;
/// fingers forward, thumb on top, right palm facing -X) by <see cref="GripFrameRotation"/>. The left hand is the mirror image (scale X = -1).
/// <see cref="positionOffset"/> / <see cref="rotationOffset"/> allow fine tuning in the Inspector.
/// </para>
/// <para>Added automatically by <see cref="ClimbHand"/> when missing.</para>
/// </remarks>
[DisallowMultipleComponent]
public class HandVisual : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Skin tint at full stamina.")]
    [SerializeField] private Color skinColor = new Color(0.86f, 0.68f, 0.58f);

    [Tooltip("Tint reached when stamina is empty.")]
    [SerializeField] private Color tiredColor = new Color(0.95f, 0.1f, 0.06f);

    [Tooltip("Tint used for the blink when the hand is exhausted.")]
    [SerializeField] private Color exhaustedBlinkColor = new Color(0.25f, 0.02f, 0.02f);

    [Tooltip("Uniform scale applied to the whole hand (1 = average adult hand).")]
    [SerializeField] private float handScale = 1f;

    [Header("Placement (grip frame)")]
    [Tooltip("Extra local offset of the hand relative to the controller anchor (meters).")]
    [SerializeField] private Vector3 positionOffset = Vector3.zero;

    [Tooltip("Extra local rotation of the hand relative to the controller anchor (degrees).")]
    [SerializeField] private Vector3 rotationOffset = Vector3.zero;

    [Header("Animation")]
    [Tooltip("How fast fingers blend toward the target pose (1/s).")]
    [SerializeField] private float poseSpeed = 14f;

    [Header("Held item")]
    [Tooltip("Longest dimension of an item model shown in the fist (meters).")]
    [SerializeField] private float heldItemSize = 0.18f;

    // ---- Pose presets: curl in degrees for [proximal, middle, distal] joints, plus thumb curl. ----
    private static readonly Vector4 RelaxedPose = new Vector4(12f, 14f, 8f, 12f);
    private static readonly Vector4 HoverPose = new Vector4(35f, 40f, 25f, 25f);
    private static readonly Vector4 FistPose = new Vector4(85f, 100f, 65f, 55f);

    // Hand frame -> controller anchor (OVR convention: +Z forward along the controller, +Y up):
    // fingers (+Z) point forward, back of the hand (+Y) to anchor +X, so the thumb (-X) is on top. Checked on Quest Pro.
    private static readonly Quaternion GripFrameRotation = Quaternion.LookRotation(Vector3.forward, Vector3.right);

    // Point (hand frame) where a held bar sits when the fist is closed; it is placed on the anchor origin.
    private static readonly Vector3 FistCenter = new Vector3(0f, -0.028f, 0.1f);

    // Forward tilt (degrees, around anchor X) of items held in the fist.
    private const float HeldTilt = 20f;

    private ClimbHand hand;
    private HandStamina stamina;
    private PlayerInventory inventory;

    private Transform root;            // mirror / placement node (child of the anchor)
    private Transform handFrame;       // the hand itself, in hand-frame coordinates
    private Transform[][] fingerJoints; // [finger][joint]
    private Transform[] thumbJoints;
    private Quaternion thumbBaseRotation;
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private Vector4 currentPose = RelaxedPose;

    private Transform heldSlot;        // parent of the held item visual (on the fist center)
    private Item shownItem;
    private GameObject shownVisual;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    /// <summary>Renderers making up the hand (used for tinting; exposed for tests and tools).</summary>
    public Renderer[] Renderers => renderers;

    /// <summary>Tint currently applied to the hand.</summary>
    public Color CurrentColor { get; private set; }

    /// <summary>Item whose visual is currently displayed in the fist (null if none).</summary>
    public Item ShownItem => shownItem;

    private void Awake()
    {
        hand = GetComponent<ClimbHand>();
        stamina = GetComponent<HandStamina>();
        inventory = GetComponentInParent<PlayerInventory>();
        block = new MaterialPropertyBlock();
        Build();
        if (stamina != null) stamina.DisableBuiltInVisual();
    }

    private void LateUpdate()
    {
        // After a script reload during Play mode, the non-serialized hierarchy references are lost: stay idle instead of throwing every frame.
        if (root == null || fingerJoints == null || thumbJoints == null) return;
        if (inventory == null) inventory = GetComponentInParent<PlayerInventory>();
        Item held = inventory != null && hand != null ? inventory.ItemIn(hand) : null;
        if (held != null && !held.IsInHand) held = null; // e.g. thrown bar: empty, open hand until it comes back

        UpdatePlacement();
        UpdatePose(held);
        UpdateTint();
        UpdateHeldItem(held);
    }

    // ------------------------------------------------------------------
    //  Per-frame updates
    // ------------------------------------------------------------------

    /// <summary>Applies scale (mirrored on X for the left hand) and the Inspector placement offsets.</summary>
    private void UpdatePlacement()
    {
        bool left = hand != null && hand.HandSide == ClimbHand.Side.Left;
        root.localScale = new Vector3(left ? -handScale : handScale, handScale, handScale);
        root.localPosition = positionOffset;
        root.localRotation = Quaternion.Euler(rotationOffset);
    }

    /// <summary>Blends the finger curl toward relaxed, hover or fist pose depending on the hand state.</summary>
    private void UpdatePose(Item held)
    {
        Vector4 target = RelaxedPose;
        if (hand != null)
        {
            if (hand.IsGrabbing || held != null) target = FistPose;
            else if (hand.HasHoverTarget) target = HoverPose;
        }

        float k = 1f - Mathf.Exp(-poseSpeed * Time.deltaTime);
        currentPose = Vector4.Lerp(currentPose, target, k);

        for (int f = 0; f < fingerJoints.Length; f++)
        {
            Transform[] j = fingerJoints[f];
            j[0].localRotation = Quaternion.Euler(currentPose.x, 0f, 0f);
            j[1].localRotation = Quaternion.Euler(currentPose.y, 0f, 0f);
            j[2].localRotation = Quaternion.Euler(currentPose.z, 0f, 0f);
        }

        // The thumb folds across the palm (yaw) and down (pitch).
        float t = currentPose.w;
        thumbJoints[0].localRotation = thumbBaseRotation * Quaternion.Euler(t * 0.4f, t * 0.6f, 0f);
        thumbJoints[1].localRotation = Quaternion.Euler(t * 0.5f, 0f, 0f);
        thumbJoints[2].localRotation = Quaternion.Euler(t * 0.6f, 0f, 0f);
    }

    /// <summary>Tints every hand renderer according to stamina (blinking when exhausted).</summary>
    private void UpdateTint()
    {
        Color c = skinColor;
        if (stamina != null)
        {
            // Ease-in so the hand only starts reddening noticeably once stamina is below ~70 %.
            float tired = 1f - Mathf.Clamp01(stamina.Value);
            c = Color.Lerp(skinColor, tiredColor, Mathf.SmoothStep(0f, 1f, tired));
            if (stamina.IsExhausted && Mathf.Repeat(Time.time * 4f, 1f) > 0.5f) c = exhaustedBlinkColor;
        }
        CurrentColor = c;

        foreach (Renderer r in renderers)
        {
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c); // URP
            block.SetColor(ColorId, c);     // Built-in / fallback shaders
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Rebuilds the in-fist item visual when the equipped item changes.</summary>
    private void UpdateHeldItem(Item held)
    {
        if (held != null && held.HasOwnHeldModel) held = null; // the item draws itself
        if (held == shownItem) return;

        if (shownVisual != null) Destroy(shownVisual);
        shownVisual = null;
        shownItem = held;
        if (held == null) return;

        shownVisual = CreateItemVisual(held);
    }

    // ------------------------------------------------------------------
    //  Construction
    // ------------------------------------------------------------------

    /// <summary>Creates the hand hierarchy (root, hand frame, palm, fingers, thumb, held-item slot) under the anchor.</summary>
    private void Build()
    {
        root = new GameObject("HandModel").transform;
        root.SetParent(transform, false);

        handFrame = new GameObject("HandFrame").transform;
        handFrame.SetParent(root, false);
        handFrame.localRotation = GripFrameRotation;
        handFrame.localPosition = -(GripFrameRotation * FistCenter);

        Material mat = Resources.Load<Material>("M_Hand");

        // Palm: 8.5 cm wide, 3 cm thick, 9.5 cm long (wrist at z = 0, knuckles at z = 0.095).
        Segment(handFrame, "Palm", new Vector3(0f, 0f, 0.0475f), new Vector3(0.085f, 0.03f, 0.095f), mat);

        // Fingers: x position on the knuckle line, and lengths of the three phalanges (index -> pinky).
        float[] xs = { -0.03f, -0.01f, 0.01f, 0.03f };
        float[,] len =
        {
            { 0.045f, 0.027f, 0.022f },
            { 0.05f,  0.031f, 0.024f },
            { 0.047f, 0.029f, 0.022f },
            { 0.037f, 0.022f, 0.019f },
        };
        string[] names = { "Index", "Middle", "Ring", "Pinky" };
        fingerJoints = new Transform[4][];
        for (int f = 0; f < 4; f++)
        {
            fingerJoints[f] = new Transform[3];
            Transform parent = handFrame;
            Vector3 jointPos = new Vector3(xs[f], 0f, 0.093f);
            for (int s = 0; s < 3; s++)
            {
                Transform joint = Joint(parent, $"{names[f]}_{s}", jointPos);
                float l = len[f, s];
                float w = 0.019f - s * 0.0015f;
                Segment(joint, "Bone", new Vector3(0f, 0f, l * 0.5f), new Vector3(w, w * 0.9f, l), mat);
                fingerJoints[f][s] = joint;
                parent = joint;
                jointPos = new Vector3(0f, 0f, l);
            }
        }

        // Thumb: starts at the side of the palm near the wrist, angled forward and toward the palm side.
        thumbJoints = new Transform[3];
        thumbBaseRotation = Quaternion.Euler(18f, -48f, 0f);
        float[] tl = { 0.042f, 0.03f, 0.025f };
        Transform tp = handFrame;
        Vector3 tpos = new Vector3(-0.04f, -0.006f, 0.022f);
        for (int s = 0; s < 3; s++)
        {
            Transform joint = Joint(tp, $"Thumb_{s}", tpos);
            float w = 0.022f - s * 0.002f;
            Segment(joint, "Bone", new Vector3(0f, 0f, tl[s] * 0.5f), new Vector3(w, w * 0.9f, tl[s]), mat);
            thumbJoints[s] = joint;
            tp = joint;
            tpos = new Vector3(0f, 0f, tl[s]);
        }
        thumbJoints[0].localRotation = thumbBaseRotation;

        // Held items are placed on the anchor origin (center of the fist), along the fist axis: anchor +Y (thumb side),
        // tilted 20° forward like a tool held naturally (same rest tilt as the hammer).
        heldSlot = new GameObject("HeldItem").transform;
        heldSlot.SetParent(root, false);
        heldSlot.localRotation = Quaternion.Euler(HeldTilt, 0f, 0f);

        renderers = root.GetComponentsInChildren<Renderer>();
    }

    /// <summary>Creates an empty joint transform at <paramref name="localPos"/> under <paramref name="parent"/>.</summary>
    private static Transform Joint(Transform parent, string name, Vector3 localPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = localPos;
        return t;
    }

    /// <summary>Creates a collider-less, non-shadow-casting box primitive used as a palm or phalanx.</summary>
    private static void Segment(Transform parent, string name, Vector3 center, Vector3 size, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        Destroy(g.GetComponent<Collider>()); // visual only: must not interfere with grab detection
        g.transform.SetParent(parent, false);
        g.transform.localPosition = center;
        g.transform.localScale = size;
        var r = g.GetComponent<Renderer>();
        if (mat != null) r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    /// <summary>Builds the in-fist visual for an item: its preview model, otherwise a small colored cube.</summary>
    private GameObject CreateItemVisual(Item item)
    {
        GameObject model = item.PreviewModel;
        if (model != null)
        {
            var pivot = new GameObject("Held_" + item.DisplayName);
            pivot.transform.SetParent(heldSlot, false);
            GameObject m = ModelUtil.Spawn(model, pivot.transform, "Model");
            Bounds b = ModelUtil.LocalBounds(m);
            float biggest = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float scale = biggest > 0.0001f ? heldItemSize / biggest : 1f;
            // Align the longest axis of the model with the fist axis (+Y) so it sticks out of the top of the fist.
            Quaternion align = b.size.y >= b.size.x && b.size.y >= b.size.z ? Quaternion.identity
                             : b.size.x >= b.size.z ? Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(-90f, 0f, 0f);
            m.transform.localRotation = align;
            m.transform.localScale = Vector3.one * scale;
            m.transform.localPosition = -(align * (b.center * scale));
            // Undo the mirror of the left hand so the model is not rendered inside-out.
            pivot.transform.localScale = new Vector3(Mathf.Sign(root.localScale.x), 1f, 1f);
            return pivot;
        }

        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cube.GetComponent<Collider>());
        cube.name = "Held_" + item.DisplayName;
        cube.transform.SetParent(heldSlot, false);
        cube.transform.localScale = new Vector3(0.045f, 0.09f, 0.045f);
        cube.GetComponent<Renderer>().material.color = item.Color;
        return cube;
    }

    // The model lives under the anchor, not under this component: clean it up explicitly.
    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
    }
}
