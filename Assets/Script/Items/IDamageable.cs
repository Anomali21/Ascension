using UnityEngine;

/// <summary>
/// Anything that can take hits (monsters...). The hammer and the thrown bar look for this
/// component (via <c>GetComponentInParent</c>) on whatever they hit.
/// </summary>
public interface IDamageable
{
    /// <summary>Applies damage and a knockback impulse.</summary>
    /// <param name="amount">Damage amount.</param>
    /// <param name="push">Knockback (direction × force) to apply to the target.</param>
    void TakeDamage(int amount, Vector3 push);
}
