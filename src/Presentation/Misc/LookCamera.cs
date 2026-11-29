using UnityEngine;

public class LookCamera : MonoBehaviour
{
    void LateUpdate()
    {
        if (Camera.main == null) return;

        transform.rotation = Camera.main.transform.rotation;
    }
}