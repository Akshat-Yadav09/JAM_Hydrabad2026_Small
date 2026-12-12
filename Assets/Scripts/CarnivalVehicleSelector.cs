using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalVehicleSelector : MonoBehaviour
{
    [SerializeField] List<CarnivalVehicleController> _vehicleLevels;
    [SerializeField] List<CarnivalCameraSettings> _cameraSettings;

    [SerializeField] private CarnivalPlayerInput playerInputRef;
    [SerializeField] private CarnivalCameraController cameraControllerRef;

    [SerializeField] private int policePerLevel = 1;


    [SerializeField] private Transform levelVFX;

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

        // 0, 2, 4, 6
        int spawn_count = policePerLevel * (CarnivalGameManager.Instance.CurrentPlayerLevel - 1);
        _policeSpawner.SetMaxSpawnCount(spawn_count);

        if (levelVFX)
        {
            Transform instance = Instantiate(levelVFX, LatestController.transform.position, Quaternion.identity);
            instance.localScale = Vector3.one * CarnivalGameManager.Instance.CurrentPlayerLevel;
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
