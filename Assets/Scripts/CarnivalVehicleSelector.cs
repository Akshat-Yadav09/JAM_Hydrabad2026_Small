using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalVehicleSelector : MonoBehaviour
{
    [SerializeField] List<CarnivalVehicleController> _vehicleLevels;
    [SerializeField] List<CarnivalCameraSettings> _cameraSettings;

    [SerializeField] private CarnivalPlayerInput playerInputRef;
    [SerializeField] private CarnivalCameraController cameraControllerRef;

    private CarnivalPatrolSpawner _policeSpawner;

    private void Awake()
    {
        _policeSpawner = GetComponent<CarnivalPatrolSpawner>();
    }

    [field:SerializeField] public CarnivalVehicleController LatestController { get; set; }
    public Vector3 LatestVehicleStartingLocation { get; set; }
    void Start()
    {
        CarnivalGameManager.Instance.PlayerLeveledUp += OnPlayerLeveledUp;

        playerInputRef.SetControlledVehicle(LatestController);
        cameraControllerRef.SetTarget(LatestController.transform, _cameraSettings[CarnivalGameManager.Instance.CurrentPlayerLevel - 1]);
        _policeSpawner.SetTarget(LatestController.transform);

        CarnivalGameManager.Instance.SetActiveVehicle(LatestController);

        foreach (CarnivalVehicleController car in _vehicleLevels)
        {
            if (car != null && !car.TryGetComponent<CarnivalWheelDust>(out _))
                car.gameObject.AddComponent<CarnivalWheelDust>();
        }

        // Police numbers follow the wanted level
        if (!TryGetComponent<CarnivalWantedSystem>(out _))
            gameObject.AddComponent<CarnivalWantedSystem>();
    }
    void OnPlayerLeveledUp()
    {
        CarnivalVehicleController newActiveController = _vehicleLevels[CarnivalGameManager.Instance.CurrentPlayerLevel - 1];
        LatestVehicleStartingLocation = LatestController.transform.position;

        newActiveController.gameObject.transform.SetPositionAndRotation(LatestController.gameObject.transform.position, LatestController.gameObject.transform.rotation);
        newActiveController.gameObject.SetActive(true);
        newActiveController.TransferRigidBodyParameters(LatestController.GetRigidBody());

        LatestController.gameObject.SetActive(false);
        LatestController = newActiveController;

        playerInputRef.SetControlledVehicle(LatestController);
        cameraControllerRef.SetTarget(LatestController.transform, _cameraSettings[CarnivalGameManager.Instance.CurrentPlayerLevel - 1]);
        _policeSpawner.SetTarget(LatestController.transform);

        CarnivalGameManager.Instance.SetActiveVehicle(LatestController);

        CarnivalLevelUpBurst.Play(LatestController.transform.position, LatestController.WheelRadius,
            LatestController.GetRigidBody().linearVelocity);
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
