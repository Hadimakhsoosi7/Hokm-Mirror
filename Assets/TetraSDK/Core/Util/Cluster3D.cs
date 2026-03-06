using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tetra.Core;
using UnityEngine;

public class Cluster3D<Item>
{
    private Dictionary<long, SubCluster> idToCluster = new Dictionary<long, SubCluster>();
    private Dictionary<Item, SubCluster> dataToCluster = new Dictionary<Item, SubCluster>();
    public int Clusters { get { return idToCluster.Count; } }
    SubCluster biggestCluster = new SubCluster()
    {
        Size = 999999999,
        Id = 0,
        Position = Vector3.zero,
        Bounds = new Bounds(Vector3.zero, Vector3.one * 99999999),
        SubClusters = new List<SubCluster>()
    };

    int minSize = 20;

    public List<SubCluster> GetSubClusters()
    {
        return idToCluster.Values.ToList();
    }
    private List<ClusterObserver<Item>> clusterObservers = new List<ClusterObserver<Item>>();
    public List<KeyValuePair<Item, SubCluster>> GetDatas()
    {
        return dataToCluster.ToList();
    }
    public void AddOrUpdate(Item data, Vector3 position)
    {
        long clusterId = GetClusterId(position, minSize);
        if (!idToCluster.TryGetValue(clusterId, out SubCluster cluster))
        {
            cluster = new SubCluster();
            cluster.Position = GetClusterPoint(position, minSize) + (Vector3.one * minSize / 2f);
            cluster.Datas = new List<KeyValuePair<Item, Vector3>>();
            cluster.Id = clusterId;
            cluster.Size = minSize;
            cluster.Bounds = new Bounds(cluster.Position, Vector3.one * minSize);
            idToCluster.Add(clusterId, cluster);
            SetParentCluster(cluster);
        }
        //dataToCluster.Remove(data);
        dataToCluster.Add(data, cluster);
        cluster.Datas.Add(new KeyValuePair<Item, Vector3>(data, position));

    }
    private void SetParentCluster(SubCluster childCluster)
    {
        int clusterSize = childCluster.Size * 2;
        if (clusterSize >= 1000)
        {

            childCluster.Parent = biggestCluster;

            biggestCluster.SubClusters.Add(childCluster);

            return;
        }

        long parentClusterId = GetClusterId(childCluster.Position, clusterSize);

        if (!idToCluster.TryGetValue(parentClusterId, out SubCluster cluster))
        {
            Vector3 cP = GetClusterPoint(childCluster.Position, clusterSize);

            cluster = new SubCluster()
            {
                Id = parentClusterId,
                Size = clusterSize,
                SubClusters = new List<SubCluster>(),
                Bounds = new Bounds(cP + (Vector3.one * clusterSize / 2f), Vector3.one * clusterSize)
            };
            cluster.Position = cluster.Bounds.center;
            idToCluster.Add(parentClusterId, cluster);
            SetParentCluster(cluster);
        }

        childCluster.Parent = cluster;
        cluster.SubClusters.Add(childCluster);


    }
    public void Remove(Item data)
    {

    }
    public (List<Item>, List<SubCluster>) VisibleItemsPro(Vector3 point, float radius, bool hasClusters = true)
    {
        Bounds viewBounding = new Bounds(point, Vector3.one * radius * 2);

        List<Item> items = new List<Item>();

        List<SubCluster> clusters;
        if (hasClusters)
            clusters = new List<SubCluster>();
        else
            clusters = null;

        // var nearestCluster = FindNearestCluster(point, 1);
        var nearestCluster = biggestCluster;
        if (hasClusters)
            clusters.Add(nearestCluster);

        if (nearestCluster != null)
            GetAllOfSubDatas(nearestCluster, viewBounding, ref items, ref clusters, radius);

        return (items, clusters);
    }
    public List<Item> VisibleItems(Vector3 point, float radius)
    {
        var res = VisibleItemsPro(point, radius, false);
        return res.Item1;
    }
    private void GetAllOfSubDatas(SubCluster cluster, Bounds viewBounding, ref List<Item> points, ref List<SubCluster> clusters, float radius)
    {
        clusters.Add(cluster);
        if (cluster.Datas != null)
        {
            foreach (var d in cluster.Datas)
            {
                if (Vector3.Distance(d.Value, viewBounding.center) < radius)
                    points.Add(d.Key);
            }
        }

        if (cluster.SubClusters != null)
            foreach (var subCluster in cluster.SubClusters)
            {
                //if (Vector3.Distance(subCluster.Position, viewBounding.center) < subCluster.Size * 4)

                if (viewBounding.Intersects(subCluster.Bounds))
                    GetAllOfSubDatas(subCluster, viewBounding, ref points, ref clusters, radius);
            }
    }
    public void Clear()
    {
        idToCluster.Clear();
        dataToCluster.Clear();
    }

    private long GetClusterId(Vector3 point, int size)
    {
        int x = Mathf.FloorToInt(point.x / size) * size;
        int y = Mathf.FloorToInt(point.y / size) * size;
        int z = Mathf.FloorToInt(point.z / size) * size;
        return Util.CalculateHashLong($"x={x}y={y}z={z}s={size}");
    }
    private Vector3 GetClusterPoint(Vector3 point, int size)
    {
        int x = Mathf.FloorToInt(point.x / size) * size;
        int y = Mathf.FloorToInt(point.y / size) * size;
        int z = Mathf.FloorToInt(point.z / size) * size;

        return new Vector3(x, y, z);
    }
    public class SubCluster
    {
        public long Id { get; set; }
        public int Size { get; set; }
        public Vector3 Position { get; set; }
        public SubCluster Parent { get; set; }
        public Bounds Bounds { get; set; }
        public List<SubCluster> SubClusters { get; set; }
        public List<KeyValuePair<Item, Vector3>> Datas { get; set; }
    }

    public ClusterObserver<Item> CreateObserver(Vector3 position, float radius)
    {
        ClusterObserver<Item> clusterObserver = new ClusterObserver<Item>(position, radius, this);
        clusterObservers.Add(clusterObserver);
        clusterObserver.Refresh();
        return clusterObserver;
    }
    public void RemoveObserver(ClusterObserver<Item> observer)
    {

    }
}

public class ClusterObserver<Item>
{
    public Vector3 Position
    {
        get { return position; }
        set
        {
            bool needForRefresh = false;
            if (value != position)
                needForRefresh = true;
            position = value;
            if (needForRefresh)
                Refresh();
        }
    }
    public float Radius
    {
        get { return radius; }
        set
        {
            bool needForRefresh = false;
            if (value != radius)
                needForRefresh = true;
            radius = value;
            if (needForRefresh)
                Refresh();
        }
    }

    private Vector3 position;
    private float radius;

    public event Action<Item> OnShowItem;
    public event Action<Item> OnHideItem;

    public Cluster3D<Item> _worldCluster;

    private List<Item> lastObserve = new List<Item>();

    public ClusterObserver(Vector3 position, float radius, Cluster3D<Item> world)
    {
        this.position = position;
        this.radius = radius;
        _worldCluster = world;
    }
    public List<Item> VisibleItems()
    {
        return _worldCluster.VisibleItems(position, radius);
    }
    public void Refresh()
    {
        var newObserve = VisibleItems();

        foreach (var i in newObserve)
            if (!lastObserve.Contains(i))
            {
                OnShowItem?.Invoke(i);
            }

        foreach (var i in lastObserve)
            if (!newObserve.Contains(i))
            {
                OnHideItem?.Invoke(i);
            }

        lastObserve.Clear();
        lastObserve.AddRange(newObserve);
    }
}


//public (List<Data>, List<Cluster>) FindNearest(Vector3 point, float radius)
//{
//    Bounds viewBounding = new Bounds(point, Vector3.one * radius * 2);

//    List<Data> items = new List<Data>();
//    List<Cluster> clusters = new List<Cluster>();

//    if (biggestCluster != null)
//        foreach (var c in biggestCluster.SubClusters)
//            GetAllOfSubDatas(c, viewBounding, ref items, ref clusters);

//    return (items, clusters);
//}
//private void GetAllOfSubDatas(Cluster cluster, Bounds viewBounding, ref List<Data> items, ref List<Cluster> clusters)
//{
//    if (cluster.Datas != null)
//        foreach (var d in cluster.Datas)
//        {
//            //if (viewBounding.Contains(d.Value))
//            items.Add(d.Key);
//        }

//    if (cluster.SubClusters != null)
//        foreach (var subCluster in cluster.SubClusters)
//        {
//            if (viewBounding.Intersects(subCluster.Bounds))
//            {
//                clusters.Add(subCluster);
//                GetAllOfSubDatas(subCluster, viewBounding, ref items, ref clusters);
//            }
//        }
//}