using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// SANTÉ DU JOUEUR (à mettre sur la racine du rig, à côté de ClimbingLocomotion).
///
/// Le joueur n'a pas de points de vie : ce sont ses MAINS qui encaissent (leur endurance baisse).
/// Les monstres appellent TakeHit(). Un coup "mortel" tue le joueur si une main tombe à 0.
/// À la mort : les mains lâchent, l'écran devient noir, puis le joueur réapparaît au dernier checkpoint.
///
/// Les effets visuels (mains noires, sang...) sont gérés par PlayerDamageEffects, qui écoute
/// les événements Hit / Died / Respawned ci-dessous.
/// </summary>
[RequireComponent(typeof(ClimbingLocomotion))]
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("Temps (secondes) entre la mort et la réapparition.")]
    [SerializeField] private float respawnDelay = 2.5f;

    [Tooltip("Temps d'invincibilité après un coup (évite de prendre 10 coups en une seconde).")]
    [SerializeField] private float invulnerableTime = 0.5f;

    /// <summary>Un coup reçu. intensité 0..1, direction d'où vient le coup.</summary>
    public event Action<float, Vector3> Hit;
    public event Action Died;
    public event Action Respawned;

    public bool IsDead { get; private set; }

    private ClimbingLocomotion locomotion;
    private ClimbHand[] hands;
    private float invulnerableUntil;

    private void Awake()
    {
        locomotion = GetComponent<ClimbingLocomotion>();
        hands = GetComponentsInChildren<ClimbHand>(true);
    }

    /// <summary>
    /// Le joueur prend un coup.
    /// staminaDamage : endurance retirée (0.35 = 35 %) ; push : poussée (si pas accroché) ;
    /// lethal : si une main tombe à 0 à cause de ce coup, le joueur meurt ;
    /// targetHand : main touchée (null = les deux mains encaissent).
    /// Renvoie false si le coup est ignoré (mort, invincible).
    /// </summary>
    public bool TakeHit(float staminaDamage, Vector3 push, bool lethal = false, ClimbHand targetHand = null)
    {
        if (IsDead || Time.time < invulnerableUntil) return false;
        invulnerableUntil = Time.time + invulnerableTime;

        bool handEmptied = false;
        foreach (ClimbHand h in hands)
        {
            if (h == null || h.Stamina == null) continue;
            if (targetHand != null && h != targetHand) continue;
            h.Stamina.Damage(staminaDamage);
            if (h.Stamina.Value <= 0f) handEmptied = true;
        }

        locomotion.AddImpulse(push);
        Hit?.Invoke(Mathf.Clamp01(staminaDamage * 2f), push.sqrMagnitude > 0f ? -push.normalized : Vector3.zero);

        if (lethal && handEmptied) Kill();
        return true;
    }

    /// <summary>
    /// Si vrai (mis par RespawnMenu), le joueur ne réapparaît pas tout seul : il attend RequestRespawn().
    /// </summary>
    public bool WaitForRespawnRequest { get; set; }

    private bool respawnRequested;

    /// <summary>Tue le joueur (réapparition automatique, ou via le menu s'il y en a un).</summary>
    public void Kill()
    {
        if (IsDead) return;
        StartCoroutine(DeathRoutine());
    }

    /// <summary>Demande la réapparition au dernier checkpoint (appelé par le menu).</summary>
    public void RequestRespawn() => respawnRequested = true;

    private IEnumerator DeathRoutine()
    {
        IsDead = true;
        respawnRequested = false;
        foreach (ClimbHand h in hands) { h.GrabBlocked = true; h.Release(); }
        Debug.Log("[PlayerHealth] Le joueur est mort.");
        Died?.Invoke();

        if (WaitForRespawnRequest)
            while (!respawnRequested) yield return null;   // on attend le choix du menu
        else
            yield return new WaitForSeconds(respawnDelay);

        locomotion.Respawn(); // replace au checkpoint + remplit l'endurance
        foreach (ClimbHand h in hands) h.GrabBlocked = false;
        IsDead = false;
        invulnerableUntil = Time.time + 1.5f; // un petit répit après la réapparition
        Respawned?.Invoke();
    }
}
