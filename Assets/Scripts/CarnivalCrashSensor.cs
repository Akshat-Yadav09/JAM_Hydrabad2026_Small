using System;
using UnityEngine;

/// <summary>Passes on the collisions of the car it sits on. Added at runtime by CarnivalDebrisKnockOff.</summary>
public class CarnivalCrashSensor : MonoBehaviour
{
    public Action<Collision> Hit;

    private void OnCollisionEnter(Collision collision) => Hit?.Invoke(collision);
}
