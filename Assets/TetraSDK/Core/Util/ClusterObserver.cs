using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ClusterObserver : MonoBehaviour
{
    public Cluster3DViewer ClusterViewer;
    public ClusterObserver<Character2> clusterObserver;
    public float radius = 3;
    private List<Character2> visibleItems = new List<Character2>();

    // Start is called before the first frame update
    void Start()
    {
        ClusterViewer.RegisyerObserver(this);
        visibleItems = clusterObserver.VisibleItems();
        clusterObserver.OnHideItem += ClusterObserver_OnHideItem;
        clusterObserver.OnShowItem += ClusterObserver_OnShowItem;
    }

    private void ClusterObserver_OnShowItem(Character2 obj)
    {
        //Debug.Log("Enter " + obj.position);
        visibleItems.Add(obj);
    }

    private void ClusterObserver_OnHideItem(Character2 obj)
    {
        // Debug.Log("Exit " + obj.position);
        visibleItems.Remove(obj);
    }
    void Update()
    {
        clusterObserver.Position = transform.position;
        clusterObserver.Radius = radius;
    }
    void OnDrawGizmos()
    {

        Gizmos.DrawWireSphere(transform.position, radius);
        foreach (var i in visibleItems)
        {
            Gizmos.DrawSphere(i.position, 0.4f);
        }
        if (!Application.isPlaying)
            return;


        //Gizmos.color = Color.yellow;
        //foreach (var i in ClusterViewer.Cluster3D.GetSubClusters().Where(i=>i.Size> 80))
        //{
        //    Gizmos.DrawWireCube(i.Position, i.Bounds.size);
        //}

        //foreach (var i in ClusterViewer.Cluster3D.GetDatas())
        //{
        //    Gizmos.DrawSphere(i.Key.position, 0.1f);
        //}

        //Gizmos.color = Color.red;
        //Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.color = Color.white;

        var ii = ClusterViewer.Cluster3D.VisibleItemsPro(transform.position, radius);

        foreach (var i in ii.Item2)
        {
            Gizmos.DrawWireCube(i.Position, i.Bounds.size);
        }

        //foreach (var i in ii.Item1)
        //{
        //    Gizmos.DrawWireCube(i.position, i.Bounds.size);
        //}
    }

}
