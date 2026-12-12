using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class FlyBehavior : MonoBehaviour
{
    [SerializeField] private float _velocity = 20f;
    [SerializeField] private float _rotationSpeed = 0.1f;

    private Rigidbody2D _rb;

    private void Start()
    {
        _rb = GetComponent<Rigidbody2D>();
    }


    private void Update()
    {
        bool pressed = false;

        // Obs³uga dotyku na telefonie
        if (Touchscreen.current != null)
        {
            pressed = Touchscreen.current.primaryTouch.press.wasPressedThisFrame;
        }

        // Obs³uga myszy na PC
        if (Mouse.current != null)
        {
            pressed |= Mouse.current.leftButton.wasPressedThisFrame;
        }

        if (pressed)
        {
            _rb.linearVelocity = Vector2.up * _velocity;
        }
    }
    private void FixedUpdate()
    {
        transform.rotation = Quaternion.Euler(0, 0, _rb.linearVelocity.y * _rotationSpeed);
        //float targetAngle = Mathf.Clamp(_rb.linearVelocity.y * _rotationSpeed, -45f, 25f);
        //Quaternion targetRotation = Quaternion.Euler(0, 0, targetAngle);
        //transform.rotation = Quaternion.Lerp(transform.rotation, targetRotation, Time.fixedDeltaTime * 10f);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        GameMenager.Instance.GameOver();
    }
}
