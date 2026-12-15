using UnityEngine;

/// <summary>
/// Double jump: on the ground it performs a normal jump; in the air it performs an extra jump.
/// </summary>
/// <remarks>
/// Air jumps are restored when the player touches the ground or grabs a hold.
/// Cannot be used while hanging on a hold (the player must let go first).
/// </remarks>
public class DoubleJumpItem : Item
{
    [Header("Jump")]
    [Tooltip("Upward speed given by the jump (m/s). 6 ≈ 1.8 m high.")]
    [SerializeField] private float jumpSpeed = 6f;

    [Tooltip("Small forward push (along the look direction) in m/s.")]
    [SerializeField] private float forwardBoost = 1.5f;

    [Tooltip("Number of jumps available in the air before the player must land or grab a hold.")]
    [SerializeField] private int airJumps = 1;

    private int airJumpsLeft;
    private ClimbingLocomotion locomotion;

    private void Update()
    {
        if (locomotion == null && Owner != null) locomotion = Owner.Locomotion;
        // Grounded or hanging: air jumps are refilled.
        if (locomotion != null && (locomotion.IsGrounded || locomotion.IsClimbing)) airJumpsLeft = airJumps;
    }

    /// <inheritdoc />
    protected override bool OnUse(ItemUseContext ctx)
    {
        ClimbingLocomotion loco = ctx.Locomotion;
        if (loco == null || loco.IsClimbing) return false;

        if (!loco.IsGrounded)
        {
            if (airJumpsLeft <= 0) return false;
            airJumpsLeft--;
        }

        // Keep horizontal velocity, replace the vertical component, and add a small push along the look direction.
        Vector3 look = ctx.Head != null ? ctx.Head.forward : ctx.Direction;
        Vector3 forward = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        Vector3 v = loco.Velocity;
        v.y = jumpSpeed;
        v += forward * forwardBoost;
        loco.SetVelocity(v);
        return true;
    }

    /// <summary>In the air: "prêt" (ready) if an air jump remains, "utilisé" (used) otherwise; empty when grounded or climbing.</summary>
    public override string Status
    {
        get
        {
            if (locomotion == null || locomotion.IsGrounded || locomotion.IsClimbing) return "";
            return airJumpsLeft > 0 ? "prêt" : "utilisé";
        }
    }
}
