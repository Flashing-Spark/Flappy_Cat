using UnityEngine;

public class MovePipe : MonoBehaviour
{
    [SerializeField] private float _spped = 0.65f;
    void Update()
    {
        transform.position += Vector3.left * _spped * Time.deltaTime;
    }
}
