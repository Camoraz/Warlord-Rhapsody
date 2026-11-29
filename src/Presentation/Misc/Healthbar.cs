using UnityEngine;
using UnityEngine.UI;

public class Healthbar : MonoBehaviour
{
    [SerializeField] private Slider slider;

    public void SetValue(float value)
    {
        slider.value = Mathf.Clamp01(value);
    }
}