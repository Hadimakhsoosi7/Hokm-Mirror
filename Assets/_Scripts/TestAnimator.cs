using UnityEngine;

public class TestAnimator : MonoBehaviour
{
    public Animator anim;

    public void TestForward()
    {
        Debug.Log("Button clicked - Forward");
        Debug.Log("Animator enabled: " + anim.enabled);
        Debug.Log("Animator has controller: " + (anim.runtimeAnimatorController != null));
        anim.SetTrigger("Forward");
    }

    public void TestReverse()
    {
        Debug.Log("Button clicked - Reverse");
        anim.SetTrigger("Reverse");
    }
}
