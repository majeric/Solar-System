using UnityEngine;

[ExecuteInEditMode]
public class SunTest : MonoBehaviour
{
	// Update is called once per frame
	private void Update()
	{
		FindFirstObjectByType<Light>().transform.forward = -transform.position.normalized;
		FindFirstObjectByType<Light>().transform.position = transform.position;
	}
}