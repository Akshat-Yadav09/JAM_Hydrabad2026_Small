using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CarnivalDebris : MonoBehaviour
{
    [SerializeField] Rigidbody _rB;
    public Action<CarnivalDebris> DebreeDeleteMessage { get; set; }
    public static Action<CarnivalDebris> DebreeAttaching { get; set; }
    public static int MaxDebrieLimitor { get; set; } = 300;

    public bool AlreadyExploded { get; set; } = false;
    static LinkedList<CarnivalDebris> AllPhysicalDebries { get; set; }=new LinkedList<CarnivalDebris>();
    bool _isAttachedToCar = false;
    // Out of play (absorbed or over the limit). Kept, so that a recycled map tile can restore it.
    public bool IsRemoved { get; private set; }
    bool _hasInitialPose = false;
    Vector3 _initialLocalPosition;
    Quaternion _initialLocalRotation;
    Vector3 _initialLocalScale;

    private void Awake()
    {
        _initialLocalPosition = transform.localPosition;
        _initialLocalRotation = transform.localRotation;
        _initialLocalScale = transform.localScale;
        _hasInitialPose = true;

        _rB.isKinematic = true;
        _rB.constraints = RigidbodyConstraints.None;
    }
    private void OnEnable()
    {
        // OnEnable rather than Awake, so that restored debris counts against the limit again
        RemoveOverLimitDebree();
    }
    public void Remove()
    {
        IsRemoved = true;
        while (AllPhysicalDebries.Remove(this)) { }
        gameObject.SetActive(false);
    }
    public void ResetFragment(bool active)
    {
        StopAllCoroutines();
        while (AllPhysicalDebries.Remove(this)) { }
        IsRemoved = false;
        AlreadyExploded = false;
        _isAttachedToCar = false;

        if (_hasInitialPose)
        {
            if (!_rB.isKinematic)
            {
                _rB.linearVelocity = Vector3.zero;
                _rB.angularVelocity = Vector3.zero;
                _rB.isKinematic = true;
            }
            _rB.detectCollisions = true;
            transform.localPosition = _initialLocalPosition;
            transform.localRotation = _initialLocalRotation;
            transform.localScale = _initialLocalScale;
        }

        gameObject.SetActive(active);
    }
    public void AttachDebreeToCar()
    {
        _rB.detectCollisions = false;
        _rB.linearVelocity = Vector3.zero;
        DebreeAttaching?.Invoke(this);
        _isAttachedToCar=true;
    }
    public bool IsDettached { 
        get; 
        set; 
    }
    public void MoveTowards(Vector3 direction)
    {
        _rB.AddForce(direction, ForceMode.VelocityChange);
    }
    public void AddExplosionForce(Vector3 origin,float destructionForceVal)
    {
        // Can be called more than once for the same fragment: push every time, count only once
        bool isFirstExplosion = !AlreadyExploded;
        AlreadyExploded = true;
        _rB.isKinematic = false;
        _rB.AddExplosionForce(destructionForceVal, origin, 50);

        if (!isFirstExplosion)
            return;

        AllPhysicalDebries.AddLast(this);
        StartCoroutine(DetachDelay());
        IEnumerator DetachDelay()
        {
            yield return new WaitForSeconds(1);

            if (!_isAttachedToCar)
                AttachDebreeToCar();
        }
    }

    public void RemoveOverLimitDebree()
    {
        while (AllPhysicalDebries.Count > MaxDebrieLimitor)
        {
            CarnivalDebris oldest = AllPhysicalDebries.First.Value;
            AllPhysicalDebries.RemoveFirst();
            if (oldest != null)
                oldest.DebreeDeleteMessage?.Invoke(oldest);
        }
    }
}
