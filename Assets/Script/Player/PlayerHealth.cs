using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Player health. Put on the rig root, next to <see cref="ClimbingLocomotion"/>.
/// </summary>
/// <remarks>
/// <para>
/// The player has no hit points: their HANDS take the damage (their stamina drops).
/// Monsters call <see cref="TakeHit"/>. A "lethal" hit kills the player if a hand drops to 0.
/// On death: hands let go and are blocked, the screen fades to black, then the player respawns at the
/// last checkpoint (after <c>respawnDelay</c>, or when <see cref="RequestRespawn"/> is called if
/// <see cref="WaitForRespawnRequest"/> is set by <see cref="RespawnMenu"/>).
/// </para>
/// <para>
/// Visual effects (dark hands, blood...) are handled by <see cref="PlayerDamageEffects"/>, which listens
/// to the <see cref="Hit"/> / <see cref="Died"/> / <see cref="Respawned"/> events below.
/// </para>
/// </remarks>
[RequireComponent(typeof(ClimbingLocomotion))]
public class PlayerHealth : MonoBehaviour
{
    [Tooltip("Time (seconds) between death and respawn.")]
    [SerializeField] private float respawnDelay = 2.5f;

    [Tooltip("Invulnerability time after a hit (prevents taking 10 hits in one second).")]
    [SerializeField] private float invulnerableTime = 0.5f;

    /// <summary>
    /// Raised when a hit is taken. Arguments: intensity (0..1) and the world direction the hit comes from
    /// (zero if the hit had no push).
    /// </summary>
    public event Action<float, Vector3> Hit;
    /// <summary>Raised when the player dies (before the respawn wait).</summary>
    public event Action Died;
    /// <summary>Raised after the player has been moved back to the checkpoint and is alive again.</summary>
    public event Action Respawned;

    /// <summary>True between death and respawn.</summary>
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
    /// The player takes a hit: stamina damage to the hand(s), a push, and possibly death.
    /// </summary>
    /// <param name="staminaDamage">Stamina removed from each affected hand (0.35 = 35 %).</param>
    /// <param name="push">Velocity impulse applied to the player (only if not attached).</param>
    /// <param name="lethal">If a hand drops to 0 because of this hit, the player dies.</param>
    /// <param name="targetHand">Hand that is hit (null = both hands take the damage).</param>
    /// <returns>False if the hit was ignored (dead or invulnerable), true otherwise.</returns>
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
        // Intensity: 50 % stamina damage already gives a full-strength effect. Direction = where the hit came from.
        Hit?.Invoke(Mathf.Clamp01(staminaDamage * 2f), push.sqrMagnitude > 0f ? -push.normalized : Vector3.zero);

        if (lethal && handEmptied) Kill();
        return true;
    }

    /// <summary>
    /// If true (set by <see cref="RespawnMenu"/>), the player does not respawn automatically:
    /// they wait for <see cref="RequestRespawn"/>.
    /// </summary>
    public bool WaitForRespawnRequest { get; set; }

    private bool respawnRequested;

    /// <summary>Kills the player (automatic respawn, or through the menu if there is one). No-op if already dead.</summary>
    public void Kill()
    {
        if (IsDead) return;
        StartCoroutine(DeathRoutine());
    }

    /// <summary>Requests a respawn at the last checkpoint (called by the menu).</summary>
    public void RequestRespawn() => respawnRequested = true;

    /// <summary>Death sequence: block hands, notify, wait (delay or menu request), respawn, notify.</summary>
    private IEnumerator DeathRoutine()
    {
        IsDead = true;
        respawnRequested = false;
        foreach (ClimbHand h in hands) { h.GrabBlocked = true; h.Release(); }
        Debug.Log("[PlayerHealth] Le joueur est mort.");
        Died?.Invoke();

        if (WaitForRespawnRequest)
            while (!respawnRequested) yield return null;   // wait for the menu choice
        else
            yield return new WaitForSeconds(respawnDelay);

        locomotion.Respawn(); // move back to the checkpoint + refill stamina
        foreach (ClimbHand h in hands) h.GrabBlocked = false;
        IsDead = false;
        invulnerableUntil = Time.time + 1.5f; // short grace period after respawning
        Respawned?.Invoke();
    }
}
