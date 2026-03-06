using System;
using System.Collections.Generic;
using System.Linq;
using Tetra.Core;
using UnityEngine;

namespace Tetra.Moudule.Cluster
{
    public partial class World : IDisposable
    {
        //private bool[,] layerMask = new bool[8, 8];
        public static int tryCount;
        const int base_cluster_size = 100;
        const int grow_size = 4;

        private Dictionary<long, Cluster> idToCluster = new Dictionary<long, Cluster>();
        private Dictionary<Body, Cluster> bodyToCluster = new Dictionary<Body, Cluster>();
        public int Clusters { get { return idToCluster.Count; } }
        private Cluster biggestCluster = new Cluster()
        {
            Size = 999999999,
            CheckSize = 999999999,
            Id = 0,
            Position = Vector3.zero,
            Bounds = new Bounds(Vector3.zero, Vector3.one * 99999999),
            CheckBounds = new Bounds(Vector3.zero, Vector3.one * 99999999),
            SubClusters = new List<Cluster>()
        };

        //public void CollidState(int layerA, int layerB, bool state)
        //{
        //    layerMask[layerA, layerB] = state;
        //}
        public World()
        {
            //for (int i = 0; i < 8; i++)
            //    for (int j = 0; j < 8; j++)
            //        layerMask[i, j] = true;
        }

        public List<Cluster> GetSubClusters()
        {
            return idToCluster.Values.ToList();
        }
        public List<KeyValuePair<Body, Cluster>> GetDatas()
        {
            return bodyToCluster.ToList();
        }
        public Sphere CreateSphere(Vector3 position, float radius = 0, byte Layer = 0)
        {
            int s = base_cluster_size;
            float size = radius * 2;
            while (s < size)
                s *= grow_size;

            Cluster cluster = UpsertCluster(position, s);
            Sphere clusterObject = new Sphere(position, radius, Layer, this);
            bodyToCluster.Add(clusterObject, cluster);
            cluster.Bodies.Add(clusterObject);

            clusterObject.Refresh();

            return clusterObject;


        }

        private Cluster UpsertCluster(Vector3 position, int size)
        {
            long clusterId = GetClusterId(position, size);
            if (!idToCluster.TryGetValue(clusterId, out Cluster cluster))
            {
                cluster = new Cluster();
                cluster.Position = GetClusterPosition(position, size);
                cluster.Bodies = new List<Body>();
                cluster.Id = clusterId;
                cluster.Size = size;
                cluster.CheckSize = size * 2;
                cluster.SubClusters = new List<Cluster>();
                cluster.Bounds = new Bounds(cluster.Position, Vector3.one * base_cluster_size);
                cluster.CheckBounds = new Bounds(cluster.Bounds.center, cluster.Bounds.size * 2);

                idToCluster.Add(clusterId, cluster);
                SetParentCluster(cluster);
            }

            return cluster;
        }
        public List<Body> SphereCastAll(Vector3 point, float radius, byte layerMask = 0b11111111)
        {
            var res = SphereCastAll(point, radius, false, layerMask);
            return res.Item1;
        }
        public void Clear()
        {
            idToCluster.Clear();
            bodyToCluster.Clear();
        }
        private List<Cluster> GetNeborhod(Vector3 point, int size)
        {
            List<Cluster> clusters = new List<Cluster>();

            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                    {
                        long clusterId = GetClusterId(point + new Vector3(x * size, y * size, z * size), size);

                        if (idToCluster.TryGetValue(clusterId, out Cluster cluster))
                            clusters.Add(cluster);

                        //Cluster cluster = FindNearestCluster(point + new Vector3(x * size, y * size, z * size), size);//+ new Vector3(x * size, y * size, z * size)
                        //if (cluster != null)
                        //    clusters.Add(cluster);
                    }

            return clusters;
        }
        private Cluster FindNearestCluster(Vector3 point, int size)
        {
            int s = size;
            while (s < 10000)
            {
                long clusterId = GetClusterId(point, s);
                if (idToCluster.TryGetValue(clusterId, out Cluster cluster))
                    return cluster;

                s = s * grow_size;
            }

            return biggestCluster;
        }
        private void SetParentCluster(Cluster childCluster)
        {
            int clusterSize = childCluster.Size * grow_size;
            if (clusterSize >= 10000)
            {
                childCluster.Parent = biggestCluster;
                biggestCluster.SubClusters.Add(childCluster);

                return;
            }

            long parentClusterId = GetClusterId(childCluster.Position, clusterSize);

            if (!idToCluster.TryGetValue(parentClusterId, out Cluster cluster))
            {
                Vector3 cP = GetClusterPosition(childCluster.Position, clusterSize);

                cluster = new Cluster()
                {
                    Id = parentClusterId,
                    Size = clusterSize,
                    SubClusters = new List<Cluster>(),
                    Bodies = new List<Body>(),
                    Bounds = new Bounds(cP, Vector3.one * clusterSize)
                };
                cluster.CheckBounds = new Bounds(cluster.Bounds.center, cluster.Bounds.size * 2f);
                cluster.Position = cluster.Bounds.center;
                cluster.CheckSize = cluster.Size * 2;
                idToCluster.Add(parentClusterId, cluster);
                SetParentCluster(cluster);
            }

            childCluster.Parent = cluster;
            cluster.SubClusters.Add(childCluster);


        }
        public (List<Body>, List<Cluster>) SphereCastAll(Vector3 point, float radius, bool hasClusters = true, byte layerMask = 0b11111111)
        {
            Bounds viewBounding = new Bounds(point, Vector3.one * radius * 2);

            List<Body> bodyies = new List<Body>();

            List<Cluster> clusters;
            if (hasClusters)
                clusters = new List<Cluster>();
            else
                clusters = null;

            if (hasClusters)
                clusters.Add(biggestCluster);

            GetAllOfSubDatas(biggestCluster, point, viewBounding, ref bodyies, ref clusters, radius, layerMask);

            return (bodyies, clusters);
        }
        private void GetAllOfSubDatas(Cluster cluster, Vector3 position, Bounds viewBounding, ref List<Body> bodies, ref List<Cluster> clusters, float radius, byte layerMask = 0b11111111)
        {
            clusters?.Add(cluster);
            if (cluster.Bodies != null)
            {
                foreach (var body in cluster.Bodies)
                {
                    if (body is Sphere sphere)
                    {
                        if (// CheckCollision(layerMask, sphere.Layer) &&

                            Vector3.Distance(body.Position, position) - radius - sphere.Radius <= 0)
                        {
                            bodies.Add(sphere);
                        }
                    }
                }
            }

            if (cluster.SubClusters != null)
                foreach (var subCluster in cluster.SubClusters)
                {
                    if (Vector3.Distance(position, subCluster.Position) - radius - subCluster.CheckSize <= 0)
                        GetAllOfSubDatas(subCluster, position, viewBounding, ref bodies, ref clusters, radius, layerMask);
                }
        }

        private long GetClusterId(Vector3 point, int size)
        {
            int x = Mathf.FloorToInt(point.x / size) * size;
            int y = Mathf.FloorToInt(point.y / size) * size;
            int z = Mathf.FloorToInt(point.z / size) * size;
            return Util.CalculateHashLong($"x={x}y={y}z={z}s={size}");
        }
        public Vector3 GetClusterPosition(Vector3 point, int size)
        {
            int x = Mathf.FloorToInt(point.x / size) * size;
            int y = Mathf.FloorToInt(point.y / size) * size;
            int z = Mathf.FloorToInt(point.z / size) * size;

            return new Vector3(x, y, z) + Vector3.one * (size / 2f);
        }
        public void Destroy(Body objectItem)
        {
            if (bodyToCluster.TryGetValue(objectItem, out Cluster currentCluster))
            {
                bodyToCluster.Remove(objectItem);
                currentCluster.Bodies.Remove(objectItem);
                if (currentCluster.Bodies.Count == 0 && currentCluster.SubClusters.Count == 0)
                {
                    idToCluster.Remove(currentCluster.Id);
                    currentCluster.Parent?.SubClusters.Remove(currentCluster);
                }
                foreach (var c in objectItem.Contacts)
                {
                    if (c.Contacts.Remove(objectItem))
                        c._OnExit(objectItem);
                }
            }
        }

        public void Dispose()
        {
        }

        public class Cluster
        {
            public long Id { get; set; }
            public int Size { get; set; }
            public int CheckSize { get; set; }

            public Vector3 Position { get; set; }
            public Cluster Parent { get; set; }
            public Bounds Bounds { get; set; }
            public Bounds CheckBounds { get; set; }

            public List<Cluster> SubClusters { get; set; }
            public List<Body> Bodies { get; set; }
        }

        static bool CheckCollision(byte obj1, byte obj2)
        {
            // Perform a bitwise AND operation to check for collisions
            byte collisionResult = (byte)(obj1 & obj2);
            Debug.Log(obj1 + "&" + obj2 + "=" + collisionResult);

            if (collisionResult != 0)
            {
                return true;
            }
            else
            {
                Debug.Log(obj1 + " " + obj2);
                return false;
            }
        }
    }
}