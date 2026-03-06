using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TextMeshShadow : MonoBehaviour
{

    public TextMesh textmesh,shadow;
    public string text
    {
        get
        {
            return textmesh.text;
        }
        set
        {
            textmesh.text = value;
            shadow.text = value;
        }
    }
}
