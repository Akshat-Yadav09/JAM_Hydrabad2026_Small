using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class CarnivalBoundsController : MonoBehaviour
{
    [SerializeField] CarnivalVehicleSelector _ultimatePlayer;
     int WhenToResetUpwards = 100;
     int WhenToResetDownwards = -30;
     float startingHeightOffset = 5;

    // Where the car last stood. The older of the two is used, so that it is not right at the edge it fell from
    private Vector3 _lastSafeSpot;
    private Vector3 _olderSafeSpot;
    private float _nextSafeSpot;

    // Use this for initialization
    void Start()
    {
        _lastSafeSpot = _olderSafeSpot = _ultimatePlayer.LatestController.transform.position;
    }

    // Update is called once per frame
    void Update()
    {
        CarnivalVehicleController car = _ultimatePlayer.LatestController;
        float height = car.transform.position.y;

        if (height < WhenToResetDownwards || height > WhenToResetUpwards)
        {
            PutBack(car);
            return;
        }

        if (Time.time >= _nextSafeSpot && car.IsGrounded && car.transform.up.y > 0.9f)
        {
            _nextSafeSpot = Time.time + 1f;
            _olderSafeSpot = _lastSafeSpot;
            _lastSafeSpot = car.transform.position;
        }
    }

    private void PutBack(CarnivalVehicleController car)
    {
        Vector3 position = _olderSafeSpot + Vector3.up * startingHeightOffset;
        Quaternion upright = Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f);

        // The rigidbody has to move too, or interpolation can put the car straight back
        Rigidbody body = car.GetRigidBody();
        body.position = position;
        body.rotation = upright;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        car.transform.SetPositionAndRotation(position, upright);
    }
}

