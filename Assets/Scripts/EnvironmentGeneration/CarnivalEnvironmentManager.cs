using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

public class CarnivalEnvironmentManager : MonoBehaviour
{
    [SerializeField] GameObject _environmentPiece;
    [SerializeField] GameObject _emptyPiece;
    [SerializeField] CarnivalVehicleSelector _ultimatePlayer;
    [SerializeField] float _sizeOfTheMapBlock = 220;
    [SerializeField] int _howManyToPrepool = 50;
    [SerializeField] GameObject _startingArea; 
    [SerializeField] GameObject LoadingBg;
    [SerializeField] GameObject StatusPanelUI;
    [SerializeField] TMP_Text _loadingText;
    [SerializeField] UnityEngine.UI.Image loadingIcon;
    [SerializeField] GameObject _loadingObject;
    [Tooltip("Fuel pickups used on each map tile, out of those placed in the tile prefab.")]
    [SerializeField] int _fuelPerTile = 6;
    [Tooltip("Pickups on a tile are kept at least this far apart where possible.")]
    [SerializeField] float _fuelSpacing = 60f;
    
    Dictionary<Vector2, PoolValue> _placedEnvironmentsMap = new Dictionary<Vector2, PoolValue>();
    Queue<PoolValue> _objectPool=new Queue<PoolValue>();

    public class PoolValue
    {
        public GameObject PoolObject { get; set; }
        public bool CanBeReused { get; set; }
    }

    int _poolIndex = 0;

    float _minimumTileDistance = 300;
    float _maximumDespawnTileDistance = 520;
    float _mapCheckingDelaySeconds = 0.1f;

    Queue<Tuple<PoolValue, bool>> _activationCommands = new Queue<Tuple<PoolValue, bool>>();

    IEnumerator Start()
    {
        Time.timeScale = 0;
        CarnivalThemeStyler.StyleTileOnce(_startingArea);
        ScatterFuel(_startingArea);
        PoolValue startingPool = new PoolValue() { PoolObject = _startingArea, CanBeReused = true };
        _placedEnvironmentsMap.Add(new Vector2(0, 0), startingPool);
        LoadingBg.SetActive(true);
        StatusPanelUI.SetActive(false); 
        
        int targetPrepool = Mathf.Min(_howManyToPrepool, 25);
        loadingIcon.gameObject.SetActive(true);
        for (int i = 0; i < targetPrepool; i++)
        {
            _loadingText.text = $"STEP RIGHT UP! SETTING UP CARNIVAL...\n{i+1}/{targetPrepool}";
            GameObject poolObj = Instantiate(_environmentPiece, transform);
            CarnivalThemeStyler.StyleTileOnce(poolObj);
            ScatterFuel(poolObj);
            poolObj.SetActive(false);
            poolObj.name = i.ToString();
            _objectPool.Enqueue(new PoolValue() { PoolObject = poolObj, CanBeReused = true });

            if(loadingIcon != null)
                if (loadingIcon.gameObject.activeSelf)
                    loadingIcon.rectTransform.rotation = Quaternion.Euler(0,0,i*20);
            
            yield return null;
        }
        StartCoroutine(UpdateLoop());
        StartCoroutine(CommandQueue());
        LoadingBg.SetActive(false);
        _loadingObject.SetActive(false);
        StatusPanelUI.SetActive(true); 
 
        Time.timeScale = 1;
    }



    IEnumerator UpdateLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(_mapCheckingDelaySeconds);

            try
            {
                List<KeyValuePair<Vector2, PoolValue>> toGoThru = _placedEnvironmentsMap.ToList();

                foreach (KeyValuePair<Vector2, PoolValue> tile in toGoThru)
                { 
                    try
                    {
                        float tileDistance = Vector3.Distance(_ultimatePlayer.LatestController.transform.position, tile.Value.PoolObject.transform.position);

                        Vector2 left = tile.Key + new Vector2(-_sizeOfTheMapBlock, 0);
                        Vector2 right = tile.Key + new Vector2(_sizeOfTheMapBlock, 0);
                        Vector2 up = tile.Key + new Vector2(0, _sizeOfTheMapBlock);
                        Vector2 down = tile.Key + new Vector2(0, -_sizeOfTheMapBlock);

                        if (tileDistance < _minimumTileDistance)
                        {
                            if(!_placedEnvironmentsMap.ContainsKey(left))
                            {
                                Vector3 newPos=new Vector3(left.x,0, left.y);

                                PoolValue til= SetNewTilePositionAndRotation(newPos, new Vector3(0, GetSharedTileRotation(left), 0));
                                _placedEnvironmentsMap.Add(left, til);

                                _activationCommands.Enqueue(new(til, true));
                            }

                            if (!_placedEnvironmentsMap.ContainsKey(right))
                            {
                                Vector3 newPos = new Vector3(right.x, 0, right.y);

                                PoolValue til = SetNewTilePositionAndRotation(newPos, new Vector3(0, GetSharedTileRotation(right), 0));
                                _placedEnvironmentsMap.Add(right, til);

                                _activationCommands.Enqueue(new(til, true));
                            }

                            if (!_placedEnvironmentsMap.ContainsKey(up))
                            {
                                Vector3 newPos = new Vector3(up.x, 0, up.y);

                                PoolValue til = SetNewTilePositionAndRotation(newPos, new Vector3(0, GetSharedTileRotation(up), 0));
                                _placedEnvironmentsMap.Add(up, til);

                                _activationCommands.Enqueue(new(til, true));
                            }

                            if (!_placedEnvironmentsMap.ContainsKey(down))
                            {
                                Vector3 newPos = new Vector3(down.x, 0, down.y);

                                PoolValue til = SetNewTilePositionAndRotation(newPos, new Vector3(0, GetSharedTileRotation(down), 0));
                                _placedEnvironmentsMap.Add(down, til);

                                _activationCommands.Enqueue(new(til, true));
                            }
                        }
                        else if (tileDistance > _maximumDespawnTileDistance)
                        {
                            if(!_placedEnvironmentsMap.Remove(tile.Key))
                            {

                            }
                            _activationCommands.Enqueue(new(tile.Value, false));
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.Log("Some shit happened in tile map generation");
                    }
                }
            }
            catch(Exception ex)
            {
                Debug.Log("Some shit happened in tile map generation");
            }
        }
    } 
    private float GetSharedTileRotation(Vector2 coord)
    {
        int seed = CarnivalWifiMultiplayer.Instance != null ? CarnivalWifiMultiplayer.Instance.SharedMapSeed : 2026;
        unchecked
        {
            int h = seed * 397 ^ Mathf.RoundToInt(coord.x) * 73856093 ^ Mathf.RoundToInt(coord.y) * 19349663;
            return (Mathf.Abs(h) % 4) * 90f;
        }
    }

    private IEnumerator CommandQueue()
    {
        while(true)
        {
            yield return new WaitForSeconds(0.1f);
            try
            {
                if (_activationCommands.TryDequeue(out Tuple<PoolValue, bool> activate))
                {
                    if(activate.Item2)
                        activate.Item1.PoolObject.SetActive(true);
                    else
                    {
                        activate.Item1.PoolObject.SetActive(false);
                        
                        if(activate.Item1.CanBeReused)
                        {
                            RestoreTile(activate.Item1.PoolObject);
                            _objectPool.Enqueue(activate.Item1);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }
    }
    // Puts smashed props back and deals out new fuel before the tile is used somewhere else
    void RestoreTile(GameObject tile)
    {
        foreach (var destroyable in tile.GetComponentsInChildren<CarnivalDestroyableSystem>(true))
            destroyable.ResetDestroyable();

        ScatterFuel(tile);
    }

    // Uses only a few of the tile's pickups, a different spread each time
    void ScatterFuel(GameObject tile)
    {
        List<CarnivalFuelPickup> spare = tile.GetComponentsInChildren<CarnivalFuelPickup>(true)
            .OrderBy(x => Random.value).ToList();
        var chosen = new List<CarnivalFuelPickup>();

        // First only ones well away from those already chosen, then any if that was not enough
        foreach (float spacing in new[] { _fuelSpacing, 0f })
        {
            for (int i = 0; i < spare.Count && chosen.Count < _fuelPerTile; i++)
            {
                Vector3 position = spare[i].transform.position;
                if (chosen.Any(x => Vector3.Distance(x.transform.position, position) < spacing))
                    continue;

                chosen.Add(spare[i]);
                spare.RemoveAt(i--);
            }
        }

        chosen.ForEach(x => x.Place(true));
        spare.ForEach(x => x.Place(false));
    }

    PoolValue SetNewTilePositionAndRotation(Vector3 pos,Vector3 rotation)
    {
        PoolValue poolObj = GetNextPool();

        poolObj.PoolObject.transform.SetPositionAndRotation(pos, Quaternion.Euler(rotation));
        return poolObj;
    }
    PoolValue GetNextPool()
    {
        if (_objectPool.TryDequeue(out PoolValue res))
            return res;
        else
        {
            GameObject newObj= Instantiate(_emptyPiece, transform);
            PoolValue newPoolObj = new PoolValue() { PoolObject = newObj, CanBeReused = false };

            return newPoolObj;
        }
    }
}
