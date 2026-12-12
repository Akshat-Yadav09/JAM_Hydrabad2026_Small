using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes a copy of a city block a few objects at a time, so it can be built over many frames.
/// The block is left switched off, the same as a pooled one.
/// </summary>
public class CarnivalBlockBuilder
{
    // Plain folders holding more objects than this are copied child by child
    private const int LargestPart = 200;

    private readonly Transform _source;
    private readonly Transform _workbench;
    private readonly Queue<(Transform source, Transform parent)> _parts = new Queue<(Transform, Transform)>();

    public GameObject Block { get; }
    public bool IsDone => _parts.Count == 0;

    /// <param name="workbench">An active object with no offset. Parts are copied onto it, then moved into the block.</param>
    public CarnivalBlockBuilder(GameObject source, Transform parent, Transform workbench)
    {
        _source = source.transform;
        _workbench = workbench;
        Block = MakeFolder(_source, parent);
        Block.SetActive(false);
        AddChildren(_source, Block.transform);
    }

    /// <summary>Copies the next part. Returns the copy, or null if this step only made an empty folder.</summary>
    public GameObject BuildNextPart()
    {
        (Transform source, Transform parent) = _parts.Dequeue();

        if (IsBigFolder(source))
        {
            AddChildren(source, MakeFolder(source, parent).transform);
            return null;
        }

        // Copied while switched on so that its scripts wake up now, not all at once when the block appears
        GameObject copy = Object.Instantiate(source.gameObject, _workbench, false);
        copy.name = source.name;
        copy.transform.SetParent(parent, false);

        if (IsDone)
            ReconnectTraffic();

        return copy;
    }

    private void AddChildren(Transform source, Transform parent)
    {
        foreach (Transform child in source)
            _parts.Enqueue((child, parent));
    }

    private static bool IsBigFolder(Transform source)
    {
        return source.childCount > 0 && source.GetComponents<Component>().Length == 1 &&
               source.GetComponentsInChildren<Transform>(true).Length > LargestPart;
    }

    private static GameObject MakeFolder(Transform source, Transform parent)
    {
        var folder = new GameObject(source.name) { layer = source.gameObject.layer, tag = source.gameObject.tag };
        folder.transform.SetParent(parent, false);
        folder.transform.localPosition = source.localPosition;
        folder.transform.localRotation = source.localRotation;
        folder.transform.localScale = source.localScale;
        folder.SetActive(source.gameObject.activeSelf);
        return folder;
    }

    // The traffic spawners put their cars directly under the block. A part copied on its own still points at the original.
    private void ReconnectTraffic()
    {
        foreach (CarnivalCivilianSpawner spawner in Block.GetComponentsInChildren<CarnivalCivilianSpawner>(true))
        {
            if (spawner.CivilianContainer == _source)
                spawner.CivilianContainer = Block.transform;
        }
    }
}
