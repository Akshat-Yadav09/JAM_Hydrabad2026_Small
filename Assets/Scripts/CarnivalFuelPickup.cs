using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalFuelPickup : MonoBehaviour
{
    
    [SerializeField] float _amountOfFuelRefilled = 0.1f;
    
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (CarnivalGameManager.Instance.CurrentFuelAmount <= CarnivalGameManager.Instance.MaxFuelAmount)
            {
                CarnivalGameManager.Instance.CurrentFuelAmount += _amountOfFuelRefilled;
            }
            
            // should the fuel reappear?
            gameObject.SetActive(false);
            CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, CarnivalAudioManager.TypeOfSfx.fuel);
        }
    }
}
