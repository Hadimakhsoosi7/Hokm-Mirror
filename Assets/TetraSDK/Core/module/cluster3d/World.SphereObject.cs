using System;
using System.Collections.Generic;
using System.Net;
using UnityEngine;

namespace Tetra.Moudule.Cluster
{
    public partial class World
    {

        public abstract class Body
        {
            public byte Layer { get; set; }
            public World World { get; protected set; }
            public object Tag { get; set; }
            public List<Body> Contacts { get; set; }
            public event Action<Body> OnEnterBody;
            public event Action<Body> OnExitBody;
            protected Vector3 position;
            public Vector3 Position { get { return position; } set { position = value; Refresh(); } }
            public virtual void Refresh()
            {

            }

            public void _OnEnter(Body body)
            {
                OnEnterBody?.Invoke(body);
            }
            public void _OnExit(Body body)
            {
                OnExitBody?.Invoke(body);
            }
        }
        public class Sphere : Body
        {
            public float Radius
            {
                get { return radius; }
                set
                {
                    if (value < 0)
                        throw new Exception("Negetive radius!");
                    radius = value;
                    Refresh();
                }
            }
            private float radius;
            public void SetPositionAndRadius(Vector3 position, float radius)
            {
                if (radius < 0)
                    throw new Exception("Negetive radius!");
                if (this.position != position || this.radius != radius)
                {
                    this.position = position;
                    this.radius = radius;
                    Refresh();
                }
            }

            public Sphere(Vector3 position, float radius, byte layer, World world)
            {
                this.Layer = layer;
                this.position = position;
                this.radius = radius;
                base.World = world;
                Contacts = new List<Body>();
            }
            public override void Refresh()
            {
                int s = base_cluster_size;
                float size = radius * 2;
                while (s < size)
                    s = s * grow_size;

                Cluster cluster = World.UpsertCluster(position, s);
                if (World.bodyToCluster.TryGetValue(this, out Cluster currentCluster))
                {
                    if (currentCluster != cluster)
                    {
                        currentCluster.Bodies.RemoveAll(i => i.Equals(this));
                        if (currentCluster.Bodies.Count == 0 && currentCluster.SubClusters.Count == 0)
                        {
                            World.idToCluster.Remove(currentCluster.Id);
                            currentCluster.Parent?.SubClusters.Remove(currentCluster);
                        }
                        World.bodyToCluster.Remove(this);
                        World.bodyToCluster.Add(this, cluster);

                        cluster.Bodies.Add(this);
                    }
                }

                List<Body> bodies = World.SphereCastAll(position, radius, Layer);

                bodies.Remove(this);

                List<Body> toAdd = new List<Body>();
                List<Body> toRemoved = new List<Body>();

                foreach (Body b in Contacts)
                    if (!bodies.Contains(b))
                        toRemoved.Add(b);

                foreach (Body b in bodies)
                    if (!Contacts.Contains(b))
                        toAdd.Add(b);

                foreach (Body b in toRemoved)
                {
                    if (Contacts.Remove(b))
                        _OnExit(b);

                    if (b.Contacts.Remove(this))
                        b._OnExit(this);
                }
                foreach (Body b in toAdd)
                {
                    if (!Contacts.Contains(b))
                    {
                        Contacts.Add(b);
                        _OnEnter(b);
                    }

                    if (!b.Contacts.Contains(this))
                    {
                        b.Contacts.Add(this);
                        b._OnEnter(this);
                    }
                }

            }
        }
    }
}