using UnityEngine;

/// <summary>
/// DOUBLE SAUT : au sol = un saut normal ; en l'air = un saut supplémentaire.
/// Le saut en l'air se recharge quand on touche le sol ou qu'on attrape une prise.
/// Impossible tant qu'on est accroché (il faut lâcher d'abord).
/// </summary>
public class DoubleJumpItem : Item
{
    [Header("Saut")]
    [Tooltip("Vitesse vers le haut donnée par le saut (m/s). 6 ≈ 1,8 m de haut.")]
    [SerializeField] private float jumpSpeed = 6f;

    [Tooltip("Petite poussée vers l'avant (direction du regard) en m/s.")]
    [SerializeField] private float forwardBoost = 1.5f;

    [Tooltip("Nombre de sauts possibles en l'air avant de devoir se reposer (sol ou prise).")]
    [SerializeField] private int airJumps = 1;

    private int airJumpsLeft;
    private ClimbingLocomotion locomotion;

    private void Update()
    {
        if (locomotion == null && Owner != null) locomotion = Owner.Locomotion;
        // Au sol ou accroché : les sauts en l'air reviennent.
        if (locomotion != null && (locomotion.IsGrounded || locomotion.IsClimbing)) airJumpsLeft = airJumps;
    }

    protected override bool OnUse(ItemUseContext ctx)
    {
        ClimbingLocomotion loco = ctx.Locomotion;
        if (loco == null || loco.IsClimbing) return false;

        if (!loco.IsGrounded)
        {
            if (airJumpsLeft <= 0) return false;
            airJumpsLeft--;
        }

        // On garde la vitesse horizontale, on remplace la verticale, et on pousse un peu vers le regard.
        Vector3 look = ctx.Head != null ? ctx.Head.forward : ctx.Direction;
        Vector3 forward = Vector3.ProjectOnPlane(look, Vector3.up).normalized;
        Vector3 v = loco.Velocity;
        v.y = jumpSpeed;
        v += forward * forwardBoost;
        loco.SetVelocity(v);
        return true;
    }

    public override string Status
    {
        get
        {
            if (locomotion == null || locomotion.IsGrounded || locomotion.IsClimbing) return "";
            return airJumpsLeft > 0 ? "prêt" : "utilisé";
        }
    }
}
