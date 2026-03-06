using System.Collections;
using System.Collections.Generic;
using UnityEngine;
//[CreateAssetMenu(fileName = "Config", menuName = "Tetra/Config")]
public class TetraConfig : ScriptableObject
{
    public SString BuildName;
    public SString ServerAddress;
    public SString ServiceName;
    public SInt Port;
    public SDouble Version;
#if UNITY_EDITOR
    public string EditorSign;
#endif
    public SString ApiKey;
}