using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Police rams and hard crashes into things that stand firm knock collected pieces off the player's car, so the level meter can go down.
/// A full meter is safe: the level-up is already on its way.
/// </summary>
public class CarnivalDebrisKnockOff : MonoBehaviour
{
    [Tooltip("Share of the collected pieces lost when a police car hits you.")]
    [SerializeField] private float _policeShare = 0.15f;
    [Tooltip("Share lost when you drive hard into something that does not give way.")]
    [SerializeField] private float _crashShare = 0.1f;
    [Tooltip("How fast into it counts as hard, as a share of your top speed.")]
    [SerializeField] private float _crashSpeed = 0.6f;
    [Tooltip("Shortest time between two knock-offs.")]
    [SerializeField] private float _cooldown = 1.5f;

    // A police car nudging slower than this does not count
    private const float PoliceNudgeSpeed = 1.5f;
    // What one collected piece adds to the meter
    private const float MeterPerPiece = 0.25f;

    private CarnivalCrashSensor _sensor;
    private float _next;
    private string _message = "";
    private float _messageUntil;
    private GUIStyle _style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void AutoInit()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // A fresh one for each game, gone with the scene
        if (scene.buildIndex == 1)
            new GameObject("CarnivalDebrisKnockOff").AddComponent<CarnivalDebrisKnockOff>();
    }

    private void Update()
    {
        // Follow the car the player is driving, which changes on level-up
        CarnivalGameManager game = CarnivalGameManager.Instance;
        CarnivalVehicleController car = game != null ? game.GetActiveVehicle() : null;
        if (car == null || (_sensor != null && _sensor.gameObject == car.gameObject))
            return;

        if (_sensor != null)
            _sensor.Hit = null;

        if (!car.TryGetComponent(out _sensor))
            _sensor = car.gameObject.AddComponent<CarnivalCrashSensor>();
        _sensor.Hit = OnHit;
    }

    private void OnHit(Collision collision)
    {
        if (Time.time < _next)
            return;

        CarnivalGameManager game = CarnivalGameManager.Instance;
        bool police = collision.collider.GetComponentInParent<CarnivalPatrolDamage>() != null;

        if (police)
        {
            if (collision.relativeVelocity.magnitude < PoliceNudgeSpeed)
                return;
        }
        else
        {
            if (collision.contactCount == 0 || collision.collider.GetComponentInParent<CarnivalDebris>() != null)
                return;

            // Smashing is never punished: only things this car cannot damage yet count
            CarnivalDestroyableSystem target = collision.collider.GetComponentInParent<CarnivalDestroyableSystem>();
            if (target != null && target.RequiredLevel - game.CurrentPlayerLevel <= 1)
                return;

            // Landing on the ground is not a crash
            Vector3 normal = collision.GetContact(0).normal;
            if (Mathf.Abs(normal.y) > 0.5f)
                return;

            float into = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
            if (into < game.GetActiveVehicle().TopSpeed * _crashSpeed)
                return;
        }

        CarnivalImpactFeedback.Crashed();
        KnockOff(game, police ? _policeShare : _crashShare);
    }

    private void KnockOff(CarnivalGameManager game, float share)
    {
        if (game.IsCloseToLevelUp)
            return;

        float collected = game.DebreePartsTotalCollected;
        int pieces = Mathf.RoundToInt(collected * share / MeterPerPiece);
        if (pieces < 1)
            return;

        game.DebreePartsTotalCollected = Mathf.Max(0f, collected - pieces * MeterPerPiece);
        _next = Time.time + _cooldown;
        _message = pieces == 1 ? "1 PIECE KNOCKED OFF!" : $"{pieces} PIECES KNOCKED OFF!";
        _messageUntil = Time.time + 1.8f;

        CarnivalVehicleController car = game.GetActiveVehicle();
        Scatter(car, Mathf.Clamp(pieces, 4, 14));

        if (CarnivalAudioManager.Instance != null)
            CarnivalAudioManager.Instance.PlaySingleSfx(car.transform.position, CarnivalAudioManager.TypeOfSfx.car_crash);
    }

    // Small chunks in the car's own colour that fly off and vanish. They are only for show.
    private void Scatter(CarnivalVehicleController car, int count)
    {
        Renderer body = null;
        float largest = 0f;
        foreach (MeshRenderer part in car.GetComponentsInChildren<MeshRenderer>())
        {
            float volume = part.bounds.size.x * part.bounds.size.y * part.bounds.size.z;
            if (volume > largest)
            {
                body = part;
                largest = volume;
            }
        }

        if (body == null)
            return;

        float size = Mathf.Max(0.2f, body.bounds.size.y * 0.25f);
        Vector3 carried = car.GetRigidBody().linearVelocity * 0.6f;

        for (int i = 0; i < count; i++)
        {
            GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chunk.name = "KnockedOffChunk";

            Collider solid = chunk.GetComponent<Collider>();
            solid.enabled = false;
            Destroy(solid);

            chunk.transform.position = body.bounds.center + Random.insideUnitSphere * size;
            chunk.transform.rotation = Random.rotation;
            chunk.transform.localScale = Vector3.one * size * Random.Range(0.6f, 1.2f);
            chunk.GetComponent<MeshRenderer>().sharedMaterial = body.sharedMaterial;

            Rigidbody flight = chunk.AddComponent<Rigidbody>();
            flight.linearVelocity = carried + new Vector3(Random.Range(-4f, 4f), Random.Range(5f, 8f), Random.Range(-4f, 4f));
            flight.angularVelocity = Random.insideUnitSphere * 10f;

            Destroy(chunk, 1f);
        }
    }

    private void OnGUI()
    {
        if (Time.timeScale <= 0f || Time.time >= _messageUntil)
            return;

        if (_style == null)
        {
            _style = new GUIStyle(GUI.skin.label) { fontSize = 24, alignment = TextAnchor.MiddleCenter, font = CarnivalFont.ZeroCool, wordWrap = false, clipping = TextClipping.Overflow };
            _style.normal.textColor = Color.white;
        }

        var rect = new Rect(0f, 172f + CarnivalWantedSystem.TopMessageShift, Screen.width, 32f);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), _message, _style);
        GUI.color = new Color(1f, 0.55f, 0.2f);
        GUI.Label(rect, _message, _style);
        GUI.color = Color.white;
    }
}
