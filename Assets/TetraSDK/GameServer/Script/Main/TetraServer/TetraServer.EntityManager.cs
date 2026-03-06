using System;
using System.Collections.Generic;
using System.Linq;

namespace Tetra
{
    public partial class TetraServer
    {
        public static class EntityManager
        {
            public static Entity GetEntity(string address)
            {
                string[] _splits = address.Split('>');

                return Instance._entityes.Where(
                    i =>
                    i.name.Equals(_splits[1], StringComparison.OrdinalIgnoreCase) &&
                    i.group.Equals(_splits[0], StringComparison.OrdinalIgnoreCase)
                ).FirstOrDefault();
            }
            public static Entity GetEntity(string name, string group)
            {
                return Instance._entityes.Where(
                    i =>
                    i.name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                    i.group.Equals(group, StringComparison.OrdinalIgnoreCase)
                ).FirstOrDefault();
            }

            public static List<Entity> GetEntities(string group)
            {
                return Instance._entityes.Where(
                    i =>
                    i.group.Equals(group, StringComparison.OrdinalIgnoreCase)
                ).ToList();
            }

            public static List<Entity> GetEntities()
            {
                return Instance._entityes.ToList();
            }
        }
    }
}