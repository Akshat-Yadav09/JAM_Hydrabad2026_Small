using UnityEngine;
using UnityEngine.Rendering;

// Little cubes of dust from the rear wheels while the player accelerates. Added to the player's cars by
// CarnivalVehicleSelector. Police do not get it: many of them at once would cost too much.
public class CarnivalWheelDust : MonoBehaviour
{
    private const int MaxCubes = 60;
    private const float CubesPerSecond = 30f; // from each wheel, at a standing start
    private const float CubesPerSecondAtSpeed = 10f;
    private const float Lifetime = 0.55f;
    private const int MinimapHiddenLayer = 1; // TransparentFX

    private static Material _material;

    private CarnivalVehicleController _car;
    private ParticleSystem _dust;
    private float _owed;

    private void Start()
    {
        _car = GetComponent<CarnivalVehicleController>();
        _dust = MakeDust();
    }

    private void OnDestroy()
    {
        if (_dust != null) Destroy(_dust.gameObject);
    }

    private void Update()
    {
        if (_dust == null || _car.ForwardInput < 0.1f)
        {
            _owed = 0f;
            return;
        }

        float speed = Mathf.Clamp01(_car.GetVelocityRatio());
        _owed += Mathf.Lerp(CubesPerSecond, CubesPerSecondAtSpeed, speed) * _car.ForwardInput * Time.deltaTime;

        while (_owed >= 1f)
        {
            _owed -= 1f;
            Puff(2); // rear left
            Puff(3); // rear right
        }
    }

    // One cube where the wheel meets the road. Sizes follow the wheel, so bigger cars throw bigger dust
    private void Puff(int wheel)
    {
        if (!_car.TryGetWheelContact(wheel, out Vector3 ground)) return;

        float size = _car.WheelRadius;
        Vector3 spread = Random.insideUnitSphere;
        var cube = new ParticleSystem.EmitParams
        {
            position = ground + spread * (size * 0.4f) + Vector3.up * (size * 0.3f),
            velocity = (-transform.forward * 2.5f + Vector3.up * 2f + spread * 1.5f) * size,
            startSize = size * Random.Range(0.35f, 0.75f),
            startLifetime = Lifetime * Random.Range(0.7f, 1.2f),
            rotation3D = new Vector3(Random.Range(0f, 90f), Random.Range(0f, 90f), 0f)
        };
        _dust.Emit(cube, 1);
    }

    // Kept off the car itself, so that nothing which looks through the car's parts finds it
    private ParticleSystem MakeDust()
    {
        var holder = new GameObject("CarnivalWheelDust") { layer = MinimapHiddenLayer };
        var dust = holder.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = dust.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = MaxCubes;
        main.startSpeed = 0f;
        main.startRotation3D = true;

        ParticleSystem.EmissionModule emission = dust.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = false;

        // Cubes shrink away instead of fading, which keeps them looking like blocks
        ParticleSystem.SizeOverLifetimeModule shrink = dust.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = DustMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enableGPUInstancing = false;

        return dust;
    }

    private static Material DustMaterial()
    {
        if (_material != null) return _material;

        _material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        _material.SetColor("_BaseColor", new Color(0.96f, 0.9f, 0.8f));
        _material.SetFloat("_Smoothness", 0f);
        return _material;
    }
}
