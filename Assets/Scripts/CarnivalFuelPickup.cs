using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalFuelPickup : MonoBehaviour
{
    
    [SerializeField] float _amountOfFuelRefilled = 0.1f;
    bool _isCollected = false;

    // Pickups waiting to be collected on tiles that are switched on, for the minimap
    public static readonly List<CarnivalFuelPickup> Available = new List<CarnivalFuelPickup>();

    private void OnEnable() => Available.Add(this);
    private void OnDisable() => Available.Remove(this);

    /// <summary>Called when a map tile is set up or recycled, to choose whether this pickup is used.</summary>
    public void Place(bool inPlay)
    {
        _isCollected = false;
        gameObject.SetActive(inPlay);
    }
    
    private void OnTriggerEnter(Collider other)
    {
        if (!_isCollected && other.CompareTag("Player"))
        {
            if (CarnivalGameManager.Instance.CurrentFuelAmount <= CarnivalGameManager.Instance.MaxFuelAmount)
            {
                CarnivalGameManager.Instance.CurrentFuelAmount += _amountOfFuelRefilled;
            }
            
            // should the fuel reappear?
            _isCollected = true;
            gameObject.SetActive(false);
            CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, CarnivalAudioManager.TypeOfSfx.fuel);
        }
    }
}
