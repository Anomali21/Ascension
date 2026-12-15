using UnityEngine;

/// <summary>
/// Tout ce qui peut prendre des coups (monstres...). Le marteau et la barre lancée
/// cherchent ce composant sur ce qu'ils touchent.
/// </summary>
public interface IDamageable
{
    /// <param name="amount">Dégâts.</param>
    /// <param name="push">Poussée (direction × force) à appliquer à la cible.</param>
    void TakeDamage(int amount, Vector3 push);
}
