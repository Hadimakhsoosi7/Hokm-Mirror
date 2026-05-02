using UnityEngine;

public class SpinEffect : MonoBehaviour
{
    [Header("Spin Settings")]
    [Tooltip("Speed and direction of the spin. Positive = counter-clockwise, Negative = clockwise.")]
    public float spinSpeed = 50f;

    [Tooltip("The axis to spin around. (0, 0, 1) is standard for 2D UI images.")]
    public Vector3 spinAxis = new Vector3(0, 0, 1);

    void Update()
    {
        // Rotate the object around the chosen axis at the chosen speed, frame-rate independent
        transform.Rotate(spinAxis * spinSpeed * Time.deltaTime);
    }
}
