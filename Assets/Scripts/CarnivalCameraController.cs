using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalCameraController : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Camera rearCamera;
    [SerializeField] private AudioListener rearAudioListener;
    [SerializeField] private CarnivalCameraSettings cameraSettings;

    [SerializeField] private float heightOffset = 2.5f;
    [SerializeField] private float distanceOffset = 4f;
    [SerializeField] private float cameraTilt = 15f;
    [SerializeField] float _rearDistanceOffset = 2.5f;
    [SerializeField] float _rearCameraHeightOffset = 2;

    [SerializeField] private float positionSmoothing = 10f;
    [SerializeField] private float rotationSmoothing = 5f;

    [Header("Look Ahead")]
    [SerializeField] private float forwardLookAhead = 0.5f;
    [SerializeField] private float turnLookAhead = 2f;

    private Vector2 _inputAxis;
    private bool _isFlipCamera;
    private bool _lastFrameFlipCamera;

    private Camera _thisCamera;
    private AudioListener _thisAudioListener;

    private CarnivalVehicleController _targetVehicle;
    private float _baseFov;
    private float _rearBaseFov;
    private float _fovBoost;
    private float _fovVelocity;

    // Where each camera was heading last frame
    private struct FollowState
    {
        public bool started;
        public Vector3 goalPosition;
        public Quaternion goalRotation;
    }

    private FollowState _followState;
    private FollowState _rearFollowState;

    private void Start()
    {
        _thisCamera = GetComponent<Camera>();
        _thisAudioListener = GetComponent<AudioListener>();

        _baseFov = _thisCamera.fieldOfView;
        _rearBaseFov = rearCamera.fieldOfView;

        if (cameraSettings != null)
            UpdateCameraSettings(cameraSettings);
    }

    private void Update()
    {
        _inputAxis.x = Input.GetAxis("Horizontal");
        _inputAxis.y = Input.GetAxis("Vertical");

        // Get "Fire1"

        bool t = Input.mousePresent;
        if ((Input.GetKey(KeyCode.JoystickButton4) || Input.GetKey(KeyCode.JoystickButton5) || Input.GetKey(KeyCode.LeftControl)))
            _isFlipCamera = true;
        else
            _isFlipCamera = false;
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        SetCameraValues(_thisCamera, false, ref _followState);
        SetCameraValues(rearCamera, true, ref _rearFollowState);
        UpdateSpeedFov();

        if (_isFlipCamera)
        {
            rearCamera.enabled = true;
            _thisCamera.enabled = false;

            rearAudioListener.enabled = true;
            _thisAudioListener.enabled = false;
        }
        else
        {
            rearCamera.enabled = false;
            _thisCamera.enabled = true;

            rearAudioListener.enabled = false;
            _thisAudioListener.enabled = true;
        }

        //// Set the Position
        //Vector3 vertical_offset = target.up * heightOffset;
        ////Vector3 backward_offset = -target.forward * distanceOffset;

        //Vector3 flip_forward = _isFlipCamera ? target.forward : -target.forward;

        //Vector3 backward_offset = distanceOffset * flip_forward;
        //Vector3 forward_input_offset = flip_forward * _inputAxis.y * forwardLookAhead;

        //Vector3 target_camera_position = target.position + vertical_offset + backward_offset + forward_input_offset;
        //transform.position = Vector3.Lerp(transform.position, target_camera_position, positionSmoothing * Time.deltaTime);

        //// Set the Rotation
        //// Get the Horizontal Input
        //Vector3 look_direction = target.position - transform.position;
        //Vector3 forward_offset_rotation = -flip_forward * 10f;
        //Vector3 turn_input_offset_rotation = _inputAxis.x * turnLookAhead * transform.right;

        ////bool instant_flip = _isFlipCamera != _lastFrameFlipCamera;

        //Quaternion target_rotation = Quaternion.LookRotation(look_direction + forward_offset_rotation + turn_input_offset_rotation);
        //target_rotation *= Quaternion.Euler(cameraTilt, 0, 0);

        ////if (instant_flip)
        ////{
        ////    transform.rotation = target_rotation;
        ////}
        ////else
        ////{
        //    transform.rotation = Quaternion.Slerp(transform.rotation, target_rotation, rotationSmoothing * Time.deltaTime);
        ////}

        ////_lastFrameFlipCamera = _isFlipCamera;
    }

    private void SetCameraValues(Camera camera, bool isRearCamera, ref FollowState state)
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f)
            return;

        // Set the Position
        Vector3 vertical_offset = target.up * (isRearCamera? _rearCameraHeightOffset : heightOffset);

        Vector3 flip_forward = isRearCamera ? target.forward : -target.forward;

        Vector3 backward_offset = isRearCamera? _rearDistanceOffset * flip_forward: distanceOffset * flip_forward;

        Vector3 forward_input_offset = flip_forward * _inputAxis.y * forwardLookAhead;

        Vector3 target_camera_position = target.position + vertical_offset + backward_offset + forward_input_offset;
        if (!state.started)
            state.goalPosition = target_camera_position;

        camera.transform.position = FollowPosition(camera.transform.position, state.goalPosition, target_camera_position, positionSmoothing, deltaTime);
        state.goalPosition = target_camera_position;

        // Set the Rotation
        // Get the Horizontal Input
        Vector3 look_direction = target.position - camera.transform.position;
        Vector3 forward_offset_rotation = -flip_forward * 10f;
        Vector3 turn_input_offset_rotation = _inputAxis.x * turnLookAhead * camera.transform.right;

        Quaternion target_rotation = Quaternion.LookRotation(look_direction + forward_offset_rotation + turn_input_offset_rotation);
        target_rotation *= Quaternion.Euler(cameraTilt, 0, 0);

        if (!state.started)
            state.goalRotation = target_rotation;

        camera.transform.rotation = FollowRotation(camera.transform.rotation, state.goalRotation, target_rotation, rotationSmoothing, deltaTime);
        state.goalRotation = target_rotation;
        state.started = true;
    }

    // Smooth following of a moving goal. A plain Lerp by (smoothing * deltaTime) trails further behind on
    // short frames than on long ones, so uneven frame times shake the car on screen. These solve the same
    // motion exactly: while the goal moves steadily the camera trails it by speed / smoothing on any frame.
    private static Vector3 FollowPosition(Vector3 current, Vector3 lastGoal, Vector3 goal, float smoothing, float deltaTime)
    {
        Vector3 trail = (goal - lastGoal) / (smoothing * deltaTime);
        return goal - trail + (current - lastGoal + trail) * Mathf.Exp(-smoothing * deltaTime);
    }

    private static Quaternion FollowRotation(Quaternion current, Quaternion lastGoal, Quaternion goal, float smoothing, float deltaTime)
    {
        Quaternion fromLastGoal = Quaternion.Inverse(lastGoal);
        Vector3 trail = ToRotationVector(goal * fromLastGoal) / (smoothing * deltaTime);
        Vector3 offset = -trail + (ToRotationVector(current * fromLastGoal) + trail) * Mathf.Exp(-smoothing * deltaTime);
        return Quaternion.AngleAxis(offset.magnitude, offset) * goal;
    }

    // Axis scaled by the angle in degrees, taking the short way round
    private static Vector3 ToRotationVector(Quaternion rotation)
    {
        rotation.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f)
            angle -= 360f;
        return axis * angle;
    }

    // Widens the view as the car speeds up. Read straight from the asset, so it can be tuned in Play mode.
    private void UpdateSpeedFov()
    {
        // SmoothDamp returns NaN for a zero time step, which happens while paused
        if (cameraSettings == null || Time.deltaTime <= 0f)
            return;

        // Negative when reversing, which leaves the view at its normal width
        float speed = _targetVehicle != null ? _targetVehicle.GetVelocityRatio() : 0f;
        float wanted = cameraSettings.speedFovBoost * Mathf.Clamp01(speed / cameraSettings.fovFullSpeedRatio);

        float time = wanted > _fovBoost ? cameraSettings.fovWidenTime : cameraSettings.fovNarrowTime;
        _fovBoost = Mathf.SmoothDamp(_fovBoost, wanted, ref _fovVelocity, time);

        _thisCamera.fieldOfView = _baseFov + _fovBoost;
        rearCamera.fieldOfView = _rearBaseFov + _fovBoost;
    }

    private void UpdateCameraSettings(CarnivalCameraSettings settings)
    {
        cameraSettings = settings;

        heightOffset = settings.heightOffset;
        distanceOffset = settings.distanceOffset;
        _rearDistanceOffset=settings.rearDistanceOffset;
        _rearCameraHeightOffset = settings.rearCameraHeightOffset;
        cameraTilt = settings.cameraTilt;
        positionSmoothing = settings.positionSmoothing;
        rotationSmoothing = settings.rotationSmoothing;
        forwardLookAhead = settings.forwardLookAhead;
        turnLookAhead = settings.turnLookAhead;
    }

    public void SetTarget(Transform newTarget, CarnivalCameraSettings settings)
    {
        target = newTarget;
        _targetVehicle = newTarget != null ? newTarget.GetComponent<CarnivalVehicleController>() : null;
        UpdateCameraSettings(settings);
    }
}
