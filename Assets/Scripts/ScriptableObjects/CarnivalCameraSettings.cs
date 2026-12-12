using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "CameraSettings", menuName = "Carnival/CameraSettings")]
public class CarnivalCameraSettings : ScriptableObject
{
    public float heightOffset = 2.5f;
    public float distanceOffset = 4f;
    public float rearDistanceOffset = 4f;
    public float rearCameraHeightOffset = 2f;
    public float cameraTilt = 10f;

    public float positionSmoothing = 10f;
    public float rotationSmoothing = 5f;

    public float forwardLookAhead = 0.5f;
    public float turnLookAhead = 2f;

    [Header("Speed Field Of View")]
    [Tooltip("Degrees added to the field of view at full speed. 0 turns the effect off.")]
    public float speedFovBoost = 10f;
    [Tooltip("Fraction of the car's max speed at which the whole boost is reached.")]
    [Range(0.1f, 1f)] public float fovFullSpeedRatio = 0.85f;
    [Tooltip("Seconds, roughly, to widen after speeding up.")]
    public float fovWidenTime = 0.6f;
    [Tooltip("Seconds, roughly, to narrow after slowing down. Longer stops bumps from pumping the view.")]
    public float fovNarrowTime = 1.5f;
}
