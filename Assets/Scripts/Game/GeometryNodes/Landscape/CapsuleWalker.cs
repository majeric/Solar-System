using UnityEngine;

/// A plain first-person capsule for walking round test scenes with no solar system (the Geometry Nodes landscape):
/// ordinary gravity straight down, WASD to walk, Shift to run, Space to jump, the mouse to look (click to capture it,
/// Esc to let go). Not the game's player, whose gravity comes from the solar system's bodies.
[RequireComponent(typeof(CharacterController))]
public class CapsuleWalker : MonoBehaviour
{
	public float walkSpeed = 4;
	public float runSpeed = 12;
	public float jumpSpeed = 5;
	public float lookSpeed = 2;

	private CharacterController _body;
	private Transform _eye;
	private float _pitch;
	private float _fall;

	private void Awake()
	{
		_body = GetComponent<CharacterController>();
		Camera cam = GetComponentInChildren<Camera>();
		_eye = cam ? cam.transform : transform;
	}

	private void Update()
	{
		if (Input.GetMouseButtonDown(0))
		{
			Cursor.lockState = CursorLockMode.Locked;
		}
		if (Input.GetKeyDown(KeyCode.Escape))
		{
			Cursor.lockState = CursorLockMode.None;
		}
		if (Cursor.lockState == CursorLockMode.Locked)
		{
			transform.Rotate(0, Input.GetAxis("Mouse X") * lookSpeed, 0);
			_pitch = Mathf.Clamp(_pitch - Input.GetAxis("Mouse Y") * lookSpeed, -85, 85);
			_eye.localRotation = Quaternion.Euler(_pitch, 0, 0);
		}

		float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
		Vector3 move = (transform.right * Input.GetAxis("Horizontal") + transform.forward * Input.GetAxis("Vertical")) * speed;
		if (_body.isGrounded)
		{
			_fall = -1;
			if (Input.GetKeyDown(KeyCode.Space))
			{
				_fall = jumpSpeed;
			}
		}
		else
		{
			_fall += Physics.gravity.y * Time.deltaTime;
		}

		_body.Move((move + Vector3.up * _fall) * Time.deltaTime);
	}
}
