using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Cluster3DViewer : MonoBehaviour
{
    public Cluster3D<Character2> Cluster3D = new Cluster3D<Character2>();
    public bool autoDraw;

    private ClusterObserver<Character2> ClusterObserver;
    void Start()
    {
        //for (int i = 0; i < 1000000; i++)
        //{
        //    Vector3 pos2 = new Vector3(Random.Range(-2000f, 2000f), Random.Range(-2000f, 2000f), 0);
        //    Cluster3D.AddOrUpdate(new Character2() { position = pos2 }, pos2);
        //}

        for (int i = 0; i < 600000; i++)
        {
            Vector3 pos2 = new Vector3(Random.Range(-2000f, 2000f), Random.Range(-2000f, 2000f), 0);
            Cluster3D.AddOrUpdate(new Character2() { position = pos2 }, pos2);
        }
        Debug.Log("Clusters " + Cluster3D.Clusters);
    }

    void Update()
    {
        //if (Input.GetKeyDown(KeyCode.Space) || autoDraw)
        //{
        //    Cluster3D.AddOrUpdate(new Character() { position = item.position }, item.position);
        //}
    }



    public void RegisyerObserver(ClusterObserver clusterObserver)
    {
        clusterObserver.clusterObserver = Cluster3D.CreateObserver(clusterObserver.transform.position, clusterObserver.radius);
    }
}

public class Character2
{
    public Vector3 position;
}
