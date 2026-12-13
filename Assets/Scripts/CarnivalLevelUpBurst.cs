using UnityEngine;
using UnityEngine.Rendering;

// A burst of rainbow cubes around the car when it levels up. The particle systems are made once and reused.
public static class CarnivalLevelUpBurst
{
    private const int CubesPerColour = 12;
    private const float Lifetime = 1.3f;
    private const int MinimapHiddenLayer = 1; // TransparentFX

    private static readonly Color[] Colours =
    {
        new Color(0.95f, 0.2f, 0.25f),  // red
        new Color(1f, 0.55f, 0.1f),     // orange
        new Color(1f, 0.88f, 0.2f),     // yellow
        new Color(0.3f, 0.85f, 0.35f),  // green
        new Color(0.2f, 0.6f, 1f),      // blue
        new Color(0.65f, 0.3f, 0.95f)   // violet
    };

    private static ParticleSystem[] _systems; // one per colour
    private static Material[] _materials;

    /// <param name="size">The car's wheel radius, so that bigger cars get a bigger burst.</param>
    public static void Play(Vector3 centre, float size, Vector3 carVelocity)
    {
        // Gone after a new scene is loaded, so made again
        if (_systems == null || _systems[0] == null) Make();

        foreach (ParticleSystem system in _systems)
        {
            ParticleSystem.MainModule main = system.main;
            main.gravityModifier = size * 0.8f;

            for (int i = 0; i < CubesPerColour; i++)
            {
                Vector3 around = Random.onUnitSphere;
                around.y = Mathf.Abs(around.y);

                system.Emit(new ParticleSystem.EmitParams
                {
                    position = centre + around * (size * 2f),
                    velocity = around * (size * Random.Range(4f, 9f)) + Vector3.up * (size * 4f) + carVelocity * 0.7f,
                    startSize = size * Random.Range(0.35f, 0.75f),
                    startLifetime = Lifetime * Random.Range(0.7f, 1.2f),
                    rotation3D = Random.insideUnitSphere * 180f,
                    angularVelocity3D = Random.insideUnitSphere * 360f
                }, 1);
            }
        }
    }

    private static void Make()
    {
        var holder = new GameObject("CarnivalLevelUpBurst");
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");

        _systems = new ParticleSystem[Colours.Length];
        _materials = new Material[Colours.Length];

        for (int i = 0; i < Colours.Length; i++)
        {
            _materials[i] = new Material(lit);
            _materials[i].SetColor("_BaseColor", Colours[i]);
            _materials[i].SetFloat("_Smoothness", 0f);

            var child = new GameObject("Cubes " + i) { layer = MinimapHiddenLayer };
            child.transform.SetParent(holder.transform, false);
            ParticleSystem system = child.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = CubesPerColour;
            main.startSpeed = 0f;
            main.startRotation3D = true;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            // Full size while flying, then they shrink away
            ParticleSystem.SizeOverLifetimeModule shrink = system.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 1f), new Keyframe(1f, 0f)));

            var renderer = child.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = cube;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.sharedMaterial = _materials[i];
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enableGPUInstancing = false;

            _systems[i] = system;
        }
    }
}
