using UnityEngine;

public class CarnivalDownForceSpeed : MonoBehaviour
{
    public float downForce = 10f;
    private Rigidbody carRigidbody;

    private void Start()
    {
        carRigidbody = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        // Apply downforce based on car's speed
        float speed = carRigidbody.linearVelocity.magnitude;
        carRigidbody.AddForce(Vector3.down * downForce * speed);
    }
}
