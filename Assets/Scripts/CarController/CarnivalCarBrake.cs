using UnityEngine;

public class CarnivalCarBrake : MonoBehaviour
{
    public float brakeForce = 0.5f;

    private CarnivalCarController carController;

    private void Start()
    {
        carController = GetComponent<CarnivalCarController>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space))
        {
            carController.ApplyBrake(brakeForce);
        }
    }
}
