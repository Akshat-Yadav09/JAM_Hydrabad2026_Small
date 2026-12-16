using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalPatrolDamage : MonoBehaviour
{
    

    [SerializeField] float damage = 10f;
    [SerializeField] float cooldown = 1f;
    [SerializeField] float impactForce = 10f;

    [SerializeField] Transform impactVFX;

    private float _cooldownTimer;

    private void Update()
    {
        _cooldownTimer = Mathf.Clamp(_cooldownTimer - Time.deltaTime, 0, cooldown);
    }

    // Rammers pull back after every hit and come again. Arresters only let go while you are still moving.
    private void OnCollisionStay(Collision collision)
    {
        if (!collision.gameObject.CompareTag("Player"))
            return;

        if (!collision.gameObject.TryGetComponent(out CarnivalVehicleController player) ||
            !TryGetComponent(out CarnivalPatrolLogic police))
            return;

        police.TouchingPlayer();
        if (!police.IsArrester || player.GetRigidBody().linearVelocity.magnitude > player.TopSpeed * 0.25f)
            police.BackOff(1.5f);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (_cooldownTimer > 0)
            return;

        if (collision.gameObject.CompareTag("Player"))
        {
            // Several police hitting at once only cost fuel once
            if (CarnivalWantedSystem.Instance != null && !CarnivalWantedSystem.Instance.TryTakeCopHit())
                return;

            CarnivalGameManager.Instance.CurrentFuelAmount -= damage;
            _cooldownTimer = cooldown;

            if (collision.gameObject.TryGetComponent<Rigidbody>(out Rigidbody rb))
            {
                rb.AddForceAtPosition(rb.linearVelocity.normalized * impactForce, collision.contacts[0].point, ForceMode.Impulse);
            }

            if (impactVFX)
            {
                Instantiate(impactVFX, collision.contacts[0].point, Quaternion.LookRotation(collision.contacts[0].normal));
            }
        }
    }
}
