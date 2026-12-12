using Interfaces;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.TextCore;
using ICarnivalDestroyable = Interfaces.ICarnivalDestroyable;
using Random = UnityEngine.Random;

[RequireComponent(typeof(Collider))]
public class CarnivalDestroyableSystem : MonoBehaviour, ICarnivalDestroyable
{
    float _probabilityOfDebreeInstantAttach = 0.3f;
    float _probabilityPartialDesctruction = 0.2f;

    [SerializeField] Collider _initialCollisionCollider;
    [SerializeField] int _levelOfTheCarNeededForDestroyment = 1;
    [SerializeField] ParticleSystem _destroyParticles;
    [SerializeField] DestructionType _desctructionType;
    [SerializeField] float _slowCarVelocityMultiplier = 0.9f;
    [SerializeField] int _destructionForceMultiplier = 50;
    [SerializeField] List<MeshRenderer> _initialMeshRenderers;
    [SerializeField] List<CarnivalDebris> _fragments;
    [SerializeField] CarnivalAudioManager.TypeOfSfx _typeOfSfxToPlayOnDestroy;

    int _howManyPartialDestructionUntilTheFullOne = 2;
    int _numberOfPartialDestructions = 0;
    int _ignoreCollisionsByLevelDifference = 1;
    float _ignorePartialDestructionMilTime = 1000;
    public event ICarnivalDestroyable.DestroyableDelegate DestructionEvent;
    List<Collider> _playerColliderTouching = new List<Collider>();
    bool _isDestroying = false;
    // State needed to restore this object when its map tile is recycled
    bool _isDamaged = false;
    bool _initialColliderEnabled;
    bool[] _initialFragmentActive;
    bool[] _initialRendererEnabled;
    DateTime _latestTimeOfPartiallyDestructed=DateTime.MinValue;

    private void Awake()
    {
        _fragments.ForEach(x => x.DebreeDeleteMessage += OnDebreeDeleted);

        _initialColliderEnabled = _initialCollisionCollider != null && _initialCollisionCollider.enabled;
        _initialFragmentActive = _fragments.Select(x => x.gameObject.activeSelf).ToArray();
        _initialRendererEnabled = _initialMeshRenderers.Select(x => x != null && x.enabled).ToArray();
    }
    public int RequiredLevel => _levelOfTheCarNeededForDestroyment;

    public enum DestructionType
    {
        Building, Prop, TrafficCar, CopCar
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerColliderTouching.Add(other);


            if ((CarnivalGameManager.Instance.CurrentPlayerLevel >= _levelOfTheCarNeededForDestroyment) || (_numberOfPartialDestructions >= _howManyPartialDestructionUntilTheFullOne))
            {
                if ((CarnivalGameManager.Instance.CurrentPlayerLevel - _levelOfTheCarNeededForDestroyment) <= _ignoreCollisionsByLevelDifference)
                {
                    if (!_isDestroying)
                    {
                        DateTime destTime = DateTime.Now;
                        if ((destTime - _latestTimeOfPartiallyDestructed).TotalMilliseconds < _ignorePartialDestructionMilTime)         //If the object was partially destructed few moments ago dont turn total destruction (like when wheel hits it)
                            return;

                        Vector3 middle = Middle();
                        DestroyTheObject(other.transform.position,CarnivalGameManager.Instance.GetActiveVehicle().GetVelocityRatio(),addsToDebreeMeter:true);
                        FeelSmash(middle, full: true);
                        CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, _typeOfSfxToPlayOnDestroy, CarnivalImpactFeedback.SmashPitch);
                    }
                }
                else
                {
                    int remainingFrags = _fragments.Where(x => !x.AlreadyExploded).Count();
                    CarnivalGameManager.Instance.DebreePartsTotalCollected += 0.25f * remainingFrags;      //Even when only disabled, it also adds to debree meter
                    CarnivalScoreManager.Instance?.RegisterDamage(_desctructionType, _levelOfTheCarNeededForDestroyment, remainingFrags, fullDestruction: true);

                    FeelSmash(Middle(), full: true);
                    CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, _typeOfSfxToPlayOnDestroy, CarnivalImpactFeedback.SmashPitch);
                    _initialCollisionCollider.enabled = false;
                    _isDamaged = true;
                    DestructionEvent?.Invoke(gameObject, EventArgs.Empty);
                    gameObject.SetActive(false);
                }
            }
            else if ((_levelOfTheCarNeededForDestroyment - CarnivalGameManager.Instance.CurrentPlayerLevel) == 1)        //Make partial destruction on object only one level above (so tiny car doesnt destroy scyscraper)
            {
                PartiallyDestroyTheObject(other.transform.position, CarnivalGameManager.Instance.GetActiveVehicle().GetVelocityRatio(),addsToDebreeMeter: true);
                _initialCollisionCollider.enabled = true;
            }
            else
            {
                _initialCollisionCollider.enabled = true;
                CarnivalImpactFeedback.Blocked();
                CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, CarnivalAudioManager.TypeOfSfx.car_crash);
            }
        }
        else if (_levelOfTheCarNeededForDestroyment <= 2 && other.CompareTag("Police") && !_isDestroying)
        {
            Rigidbody pRb = other.GetComponent<Rigidbody>();

            DestroyTheObject(other.transform.position, 1, addsToDebreeMeter: false);
        }
        else if (other.CompareTag("Police"))
            _initialCollisionCollider.enabled = true;

    }
    private void OnTriggerExit(Collider other)
    {
        if(other.CompareTag("Player"))
            _initialCollisionCollider.enabled = false;
    }

    // Where the points pop up: the middle of what is being broken, but not high up a tower
    Vector3 Middle()
    {
        MeshRenderer body = _initialMeshRenderers.FirstOrDefault(x => x != null);
        Vector3 middle = body != null ? body.bounds.center : transform.position;
        middle.y = Mathf.Min(middle.y, 4f);
        return middle;
    }

    void FeelSmash(Vector3 at, bool full)
    {
        CarnivalImpactFeedback.Smashed(at, _desctructionType, _levelOfTheCarNeededForDestroyment,
            CarnivalGameManager.Instance.CurrentPlayerLevel, full);
    }

    void PartiallyDestroyTheObject(Vector3 collisionPoint, float force, bool addsToDebreeMeter)
    {
        DateTime destTime = DateTime.Now;
        if ((destTime - _latestTimeOfPartiallyDestructed).TotalMilliseconds< _ignorePartialDestructionMilTime)         //Ignore other collider types like wheels
            return;
        
        _latestTimeOfPartiallyDestructed=DateTime.Now;
        _isDamaged = true;
        _initialMeshRenderers.ForEach(x=>x.enabled = false);
        _initialCollisionCollider.enabled = false;

        int howManyPartialled = 0;
        for (int i = 0; i < _fragments.Count; i++)
        {
            if (_fragments[i].IsRemoved)
                continue;

            _fragments[i].gameObject.SetActive(true);
            if (Random.Range(0, 1.0f) <= _probabilityPartialDesctruction)
            {
                _fragments[i].AddExplosionForce(_fragments[i].transform.position + ((_fragments[i].transform.position-collisionPoint).normalized * 10), _destructionForceMultiplier* force);

                _fragments[i].AttachDebreeToCar();
                howManyPartialled++;
            }

        }

        if(addsToDebreeMeter)
        {
            CarnivalGameManager.Instance.DebreePartsTotalCollected += 0.25f *howManyPartialled;
            CarnivalScoreManager.Instance?.RegisterDamage(_desctructionType, _levelOfTheCarNeededForDestroyment, howManyPartialled, fullDestruction: false);
            FeelSmash(Middle(), full: false);
        }

        _numberOfPartialDestructions++;
        CarnivalAudioManager.Instance.PlaySingleSfx(transform.position, CarnivalAudioManager.TypeOfSfx.car_crash);

    }
    void DestroyTheObject(Vector3 collisionPoint,float force,bool addsToDebreeMeter)
    {
        _isDestroying = true;
        _isDamaged = true;
        _initialMeshRenderers.ForEach(x => x.enabled = false);
        _initialCollisionCollider.enabled = false;

        int howManyDestroyed = 0;

        for (int i=0;i<_fragments.Count;i++)
        {
            if (_fragments[i].AlreadyExploded)
                continue;

            _fragments[i].gameObject.SetActive(true);
            _fragments[i].AddExplosionForce(_fragments[i].transform.position + ((_fragments[i].transform.position - collisionPoint).normalized * 10), _destructionForceMultiplier*force);
            _fragments[i].AddExplosionForce(collisionPoint, _destructionForceMultiplier*force);

            if (Random.Range(0, 1.0f)<= _probabilityOfDebreeInstantAttach)
            {
                _fragments[i].AttachDebreeToCar();
            }
            howManyDestroyed++;
        }
        if (_destroyParticles != null)
        {
            _destroyParticles.gameObject?.SetActive(true);
            StartCoroutine(TurnOffParticles());
        }

        if(addsToDebreeMeter)
        {
            CarnivalGameManager.Instance.DebreePartsTotalCollected += 0.25f * howManyDestroyed;
            CarnivalScoreManager.Instance?.RegisterDamage(_desctructionType, _levelOfTheCarNeededForDestroyment, howManyDestroyed, fullDestruction: true);
        }

        DestructionEvent?.Invoke(gameObject,EventArgs.Empty);

        IEnumerator TurnOffParticles()
        {
            yield return new WaitForSeconds(_destroyParticles.main.duration);
            _destroyParticles.gameObject?.SetActive(false);
        }
    }
    void OnDebreeDeleted(CarnivalDebris debree)
    {
        if (debree == null || debree.IsRemoved)
            return;

        debree.Remove();

        if (_fragments.All(x => x.IsRemoved))
            gameObject.SetActive(false);
    }

    /// <summary>
    /// Puts the object back the way it was before it was damaged. Used when a map tile is recycled.
    /// </summary>
    public void ResetDestroyable()
    {
        // Never woke up, so nothing can have happened to it
        if (_initialFragmentActive == null)
            return;

        if (_initialCollisionCollider != null)
            _initialCollisionCollider.enabled = _initialColliderEnabled;

        if (!_isDamaged)
            return;

        StopAllCoroutines();

        for (int i = 0; i < _fragments.Count; i++)
        {
            CarnivalDebris fragment = _fragments[i];

            // Make whatever is still pulling on it let go
            if (fragment.AlreadyExploded && !fragment.IsRemoved)
                fragment.DebreeDeleteMessage?.Invoke(fragment);

            fragment.DebreeDeleteMessage = OnDebreeDeleted;
            fragment.ResetFragment(_initialFragmentActive[i]);
        }

        for (int i = 0; i < _initialMeshRenderers.Count; i++)
        {
            if (_initialMeshRenderers[i] != null)
                _initialMeshRenderers[i].enabled = _initialRendererEnabled[i];
        }

        if (_destroyParticles != null)
            _destroyParticles.gameObject.SetActive(false);

        _playerColliderTouching.Clear();
        _numberOfPartialDestructions = 0;
        _latestTimeOfPartiallyDestructed = DateTime.MinValue;
        _isDestroying = false;
        _isDamaged = false;

        gameObject.SetActive(true);
    }
}
