using UnityEngine;

[ExecuteInEditMode]
public class ShaderMatrix : MonoBehaviour
{
	private static readonly int IhatId = Shader.PropertyToID("ihat");
	private static readonly int JhatId = Shader.PropertyToID("jhat");
	private static readonly int KhatId = Shader.PropertyToID("khat");

	// Update is called once per frame
	private void Update()
	{
		GetComponent<MeshRenderer>().sharedMaterial.SetVector(IhatId, transform.right);
		GetComponent<MeshRenderer>().sharedMaterial.SetVector(JhatId, transform.up);
		GetComponent<MeshRenderer>().sharedMaterial.SetVector(KhatId, transform.forward);
		Debug.Log(transform.right);
	}
}