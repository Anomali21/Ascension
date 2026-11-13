using UnityEngine;

/// <summary>
/// Contrat commun entre les différents modes de contrôle (PC, VR...).
/// Le PlayerController ne lit QUE cette interface : il ne sait pas d'où vient l'input.
/// Pour ajouter un nouveau mode (mobile, IA...), il suffit d'implémenter cette interface.
/// </summary>
public interface IPlayerInputProvider
{
    /// <summary>Déplacement (x = gauche/droite, y = avant/arrière), entre -1 et 1.</summary>
    Vector2 Move { get; }

    /// <summary>Rotation demandée ce frame, en degrés (x = yaw, y = pitch).</summary>
    Vector2 LookDelta { get; }

    /// <summary>Vrai uniquement le frame où le saut est demandé.</summary>
    bool JumpPressed { get; }

    /// <summary>Vrai tant que le sprint est maintenu.</summary>
    bool SprintHeld { get; }

    /// <summary>Si vrai, le pitch (haut/bas) est géré par le script (PC). En VR, c'est la tête du joueur qui le gère.</summary>
    bool ControlsPitch { get; }
}
