using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CarnivalDebrisAttraction : MonoBehaviour
{
    LinkedList<CarnivalDebris> _listOfDebriesAttracting = new LinkedList<CarnivalDebris>();
    float _shrinkByMult = 0.90f;
    int _maxDebreeAttraction = 50;
    private void Awake()
    {
        CarnivalDebris.DebreeAttaching += DebreeRegistration;
    }
    void DebreeRegistration(CarnivalDebris debree)
    {
        _listOfDebriesAttracting.AddLast(debree);
        debree.DebreeDeleteMessage += (CarnivalDebris debree) => _listOfDebriesAttracting.Remove(debree);
    }
    private void OnDestroy()
    {
        CarnivalDebris.DebreeAttaching -= DebreeRegistration;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        float valueToGrowBy = 0;

        LinkedListNode<CarnivalDebris> currDebree = _listOfDebriesAttracting.First;
        while (currDebree != null)
        {
            LinkedListNode<CarnivalDebris> nextDebree = currDebree.Next;

            if (currDebree.Value==null)
            {
                _listOfDebriesAttracting.Remove(currDebree);
                currDebree = nextDebree;
                continue;
            }

            Vector3 dir = transform.position - currDebree.Value.transform.position;
            currDebree.Value.MoveTowards(dir*0.5f);

            Vector3 currScale = currDebree.Value.transform.localScale * _shrinkByMult;

            if (currScale.magnitude <= 0.1f)
            {
                // The handlers take this debris out of the list, so carry on next physics step
                currDebree.Value.DebreeDeleteMessage?.Invoke(currDebree.Value);
                break;
            }

            currDebree.Value.transform.localScale = currScale;
            valueToGrowBy += 0.01f;
            currDebree = nextDebree;
        }
        
    }
   
   
}
