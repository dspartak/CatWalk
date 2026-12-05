using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public Vector3 offset = new Vector3(0f, 6f, -8f);
    public float smooth = 5f;
    public float rotationSmooth = 4f;
    public float lookHeight = 0.8f;
    public bool followRotation = true;

    private float currentYaw;
    private bool yawInitialized;

    void Start()
    {
        if (target != null)
        {
            currentYaw = target.eulerAngles.y;
            yawInitialized = true;
        }
    }

    void LateUpdate()
    {
        if (target == null) return;

        if (!yawInitialized)
        {
            currentYaw = target.eulerAngles.y;
            yawInitialized = true;
        }

        if (followRotation && !BusTransitionController.IsTransitioning)
        {
            currentYaw = Mathf.LerpAngle(currentYaw, target.eulerAngles.y, rotationSmooth * Time.deltaTime);
        }

        Quaternion yawRot = Quaternion.Euler(0f, currentYaw, 0f);
        Vector3 desired = target.position + yawRot * offset;
        transform.position = Vector3.Lerp(transform.position, desired, smooth * Time.deltaTime);
        transform.LookAt(target.position + Vector3.up * lookHeight);
    }
}
