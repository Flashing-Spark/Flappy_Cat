using Unity.VisualScripting;
using UnityEngine;

public class PiplineScore : MonoBehaviour
{
    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.CompareTag("Player"))
        {
            Score.Instance.UpdateScore();
        }
    }
}

