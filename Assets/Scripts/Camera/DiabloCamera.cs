using UnityEngine;

public class DiabloCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(-7.5f, 12f, -7.5f);
    [SerializeField] private float smoothSpeed = 8f;

    private void Start()
    {
        if (target != null)
            transform.position = target.position + offset;

        // Ángulo isométrico clásico de Diablo
        transform.rotation = Quaternion.Euler(50f, 45f, 0f);
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desiredPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, smoothSpeed * Time.deltaTime);
    }
}