using UnityEngine;

[RequireComponent(typeof(Animator))]
public class KeepAnimatorState : MonoBehaviour
{
    void Awake()
    {
        Animator anim = GetComponent<Animator>();
        anim.keepAnimatorStateOnDisable = true;
    }
}