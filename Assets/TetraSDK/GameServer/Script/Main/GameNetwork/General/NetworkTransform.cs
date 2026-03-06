using System.Collections;
using System.Collections.Generic;
using Tetra.GameNetwork.General;
using UnityEngine;
[DisallowMultipleComponent]
public sealed class NetworkTransform : MonoBehaviour
{
    [AutoBindNetObject]
    private NetworkObject netObject;

    public void Awake()
    {
        netObject = GetComponent<NetworkObject>();
    }
    public Vector3 position
    {
        get { return netObject.GetVector3("position", ModificationType.Linear); }
        set { netObject.SetVector3("position", value); }
    }
    public Quaternion rotation
    {
        get { return netObject.GetQuaternion("rotation", ModificationType.Linear); }
        set { netObject.SetQuaternion("rotation", value); }
    }
    public Vector3 scale
    {
        get { return netObject.GetVector3("scale", ModificationType.Linear); }
        set { netObject.SetVector3("scale", value); }
    }

    private void Start()
    {
    }

    private void Update()
    {

        if (netObject.IsOwner && !netObject.IsMirror)
        {
            position = transform.position;
            rotation = transform.rotation;
            scale = transform.localScale;
        }
        else
        {
            transform.SetPositionAndRotation(position, rotation);
            transform.localScale = scale;
        }


    }

}
