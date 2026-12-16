using UnityEngine;
using UnityEngine.UI;

public class FloatingHealthBar : MonoBehaviour
{
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Health health;
    [SerializeField] private float smoothSpeed = 12f;

    private float targetValue = 1f;
    private Transform camTransform;

    private void Awake()
    {
        if (health == null) health = GetComponentInParent<Health>();
        if (Camera.main != null) camTransform = Camera.main.transform;
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.onHealthChanged.AddListener(UpdateHealthBar);
            float initial = health.MaxHealth > 0f ? health.CurrentHealth / health.MaxHealth : 1f;
            targetValue = initial;
            if (healthSlider != null) healthSlider.value = initial;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.onHealthChanged.RemoveListener(UpdateHealthBar);
        }
    }

    public void UpdateHealthBar(float currentValue, float maxValue)
    {
        if (maxValue > 0f)
        {
            targetValue = Mathf.Clamp01(currentValue / maxValue);
        }
    }

    private void Update()
    {
        if (healthSlider != null && !Mathf.Approximately(healthSlider.value, targetValue))
        {
            healthSlider.value = Mathf.Lerp(healthSlider.value, targetValue, Time.deltaTime * smoothSpeed);
        }
    }

    private void LateUpdate()
    {
        if (camTransform == null)
        {
            if (Camera.main != null) camTransform = Camera.main.transform;
            else return;
        }

        // Houdt de slider altijd vlak richting de camera, los van de rotatie van de vijand
        transform.rotation = camTransform.rotation;
    }
}
