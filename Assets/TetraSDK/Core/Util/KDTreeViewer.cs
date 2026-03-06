//using System.Collections;
//using System.Collections.Generic;
//using UnityEngine;

//public class KDTreeViewer : MonoBehaviour
//{
//    KDTree<double> kdTree;
//    // Start is called before the first frame update
//    void Start()
//    {
//        // Create a KDTree
//        kdTree = new KDTree<double>(true);

//        // Add some positions to the tree
//        Vector3[] positions = new Vector3[]
//        {
//            new Vector3(1, 2, 3),
//            new Vector3(4, 5, 6),
//            new Vector3(7, 8, 9),
//            new Vector3(10, 11, 12)
//        };

//        for (int i = 0; i < positions.Length; i++)
//        {
//            Vector3 position = positions[i];
//            double[] point = new double[] { position.x, position.y, position.z };
//            kdTree.Add(point);
//        }
//    }

//    // Update is called once per frame
//    void Update()
//    {
        
//    }
//}
