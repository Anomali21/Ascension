using UnityEngine;

/// <summary>
/// Training dummy: can be hit (hammer, bar) but never dies and never attacks.
/// Displays the number of hits received above itself (if a <see cref="TextMesh"/> child exists)
/// and slides back to its starting position after being knocked back.
/// </summary>
public class TrainingDummy : Monster
{
    [Tooltip("Speed at which it returns to its spot after being pushed (m/s).")]
    [SerializeField] private float returnSpeed = 2f;

    private Vector3 home;
    private int hits;
    private TextMesh label;

    /// <summary>Records the home position and initialises the hit counter label.</summary>
    protected override void Start()
    {
        base.Start();
        home = transform.position;
        label = GetComponentInChildren<TextMesh>();
        RefreshLabel();
    }

    /// <summary>Applies base behaviour (knockback, flash) and moves back towards the home position.</summary>
    protected override void Update()
    {
        base.Update();
        transform.position = Vector3.MoveTowards(transform.position, home, returnSpeed * Time.deltaTime);
    }

    /// <summary>Counts the hit and restores full health so the dummy never dies.</summary>
    protected override void OnHurt()
    {
        hits++;
        health = maxHealth; // never dies (OnHurt runs before the death check)
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (label != null) label.text = $"Mannequin\ncoups : {hits}";
    }
}
