using UnityEngine;

public class CatSpawnPoint : MonoBehaviour
{
    void Start()
    {
        GameObject cat = GameObject.FindGameObjectWithTag("Player");
        if (cat != null)
        {
            cat.transform.position = transform.position + Vector3.up * 0.1f;

            // сбрасываем скорость CharacterController, чтобы не «провалиться»
            CharacterController cc = cat.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            cat.transform.position = transform.position + Vector3.up * 0.1f;
            if (cc != null) cc.enabled = true;
        }
    }
}
