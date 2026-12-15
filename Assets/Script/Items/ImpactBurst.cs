using UnityEngine;

/// <summary>
/// Small one-shot particle explosion used to show an impact (e.g. the hammer hitting a monster).
/// </summary>
/// <remarks>
/// Built in code (no prefab needed) and destroyed automatically when finished:
/// <list type="bullet">
/// <item>a short, bright <b>flash</b> on the impact point (a few large particles that fade in ~0.12 s);</item>
/// <item><b>sparks</b> rendered as velocity-stretched streaks, sprayed in a cone around <c>normal</c>, falling and fading.</item>
/// </list>
/// Uses <c>Resources/M_ImpactSpark</c> ("Sprites/Default" shader + the soft round <c>Resources/Tex_SoftDot</c> texture;
/// both live in Resources so they are always included in builds).
/// </remarks>
public static class ImpactBurst
{
    private const string MaterialPath = "M_ImpactSpark";
    private static Material material;

    /// <summary>Default warm spark colour.</summary>
    public static readonly Color DefaultColor = new Color(1f, 0.62f, 0.2f);

    /// <summary>Spawns a flash plus a burst of sparks at <paramref name="position"/>, sprayed around <paramref name="normal"/>.</summary>
    /// <param name="position">World position of the impact.</param>
    /// <param name="normal">Main spray direction (typically pointing back toward the attacker).</param>
    /// <param name="color">Spark tint (particles vary between this colour and white).</param>
    /// <param name="count">Number of sparks.</param>
    /// <returns>The spark particle system (root object, destroyed automatically once finished).</returns>
    public static ParticleSystem Spawn(Vector3 position, Vector3 normal, Color color, int count = 40)
    {
        if (material == null) material = Resources.Load<Material>(MaterialPath);

        var go = new GameObject("ImpactBurst");
        go.transform.SetPositionAndRotation(position,
            normal.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(normal) : Quaternion.identity);

        // Sparks: fast streaks in a wide cone.
        ParticleSystem sparks = Create(go, count, new ParticleSystem.MinMaxCurve(0.3f, 0.6f), new ParticleSystem.MinMaxCurve(2f, 5f),
                                       new ParticleSystem.MinMaxCurve(0.025f, 0.05f), new ParticleSystem.MinMaxGradient(color, Color.white), 1.2f);
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 60f;
        shape.radius = 0.02f;
        var sparkRenderer = go.GetComponent<ParticleSystemRenderer>();
        sparkRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        sparkRenderer.velocityScale = 0.06f;
        sparkRenderer.lengthScale = 1.5f;

        // Flash: a few big, short-lived, motionless particles on the impact point (child object, destroyed with the root).
        var flashGo = new GameObject("Flash");
        flashGo.transform.SetParent(go.transform, false);
        ParticleSystem flash = Create(flashGo, 3, new ParticleSystem.MinMaxCurve(0.1f, 0.14f), new ParticleSystem.MinMaxCurve(0f),
                                      new ParticleSystem.MinMaxCurve(0.25f, 0.4f), new ParticleSystem.MinMaxGradient(Color.white, color), 0f);
        var flashShape = flash.shape;
        flashShape.enabled = false;
        flashGo.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Billboard;

        sparks.Play(true);
        return sparks;
    }

    // Creates a configured one-shot burst system on the given object (not started yet).
    private static ParticleSystem Create(GameObject go, int count, ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed,
                                         ParticleSystem.MinMaxCurve size, ParticleSystem.MinMaxGradient color, float gravity)
    {
        var ps = go.AddComponent<ParticleSystem>();
        // AddComponent starts the system: stop it before changing settings such as the duration.
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.Max(count, 1);
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        if (material != null) renderer.sharedMaterial = material;
        return ps;
    }
}
