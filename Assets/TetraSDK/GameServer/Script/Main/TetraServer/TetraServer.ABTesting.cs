using System.Collections.Generic;
using System.Linq;

namespace Tetra
{
    public partial class TetraServer
    {
        public class ABTesting
        {
            public class Item
            {
                public string Name { get; set; }
                public GroupType Group { get; set; }
                public string Dimension { get; set; }
            }

            public static bool Exist(string Name)
            {
                return Instance.abTestingItems.Exists(i => i.Name == Name);
            }
            public static bool Exist(string Name, GroupType groupType)
            {
                return Instance.abTestingItems.Exists(i => i.Name == Name && i.Group == groupType);
            }
            public static List<Item> GetItems()
            {
                return Instance.abTestingItems.ToList();
            }
            public enum GroupType
            {
                A, B, C, D, None
            }
        }
    }


}