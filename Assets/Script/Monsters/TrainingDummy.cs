using UnityEngine;

/// <summary>
/// MANNEQUIN D'ENTRAÎNEMENT : se fait frapper (marteau, barre) sans jamais mourir ni attaquer.
/// Affiche le nombre de coups reçus au-dessus de lui (si un TextMesh est en enfant).
/// </summary>
public class TrainingDummy : Monster
{
    [Tooltip("Revient à sa place après avoir été poussé.")]
    [SerializeField] private float returnSpeed = 2f;

    private Vector3 home;
    private int hits;
    private TextMesh label;

    protected override void Start()
    {
        base.Start();
        home = transform.position;
        label = GetComponentInChildren<TextMesh>();
        RefreshLabel();
    }

    protected override void Update()
    {
        base.Update();
        transform.position = Vector3.MoveTowards(transform.position, home, returnSpeed * Time.deltaTime);
    }

    protected override void OnHurt()
    {
        hits++;
        health = maxHealth; // ne meurt jamais
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (label != null) label.text = $"Mannequin\ncoups : {hits}";
    }
}
