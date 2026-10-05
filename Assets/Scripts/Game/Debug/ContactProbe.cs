#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// Editor-only: added to a rigidbody at runtime (from the command line) to list what it is touching this step, which
/// of its own colliders touch, and how the contact normals lie against its up
public class ContactProbe : MonoBehaviour
{
	private readonly Dictionary<string, (int count, float minSeparation, float normalUp)> _contacts = new();

	private void OnCollisionStay(Collision collision)
	{
		for (var i = 0; i < collision.contactCount; i++)
		{
			var c = collision.GetContact(i);
			var key = c.thisCollider.name + " -> " + c.otherCollider.name;
			_contacts.TryGetValue(key, out var e);
			e.count++;
			e.minSeparation = e.count == 1 ? c.separation : Mathf.Min(e.minSeparation, c.separation);
			e.normalUp = Vector3.Dot(c.normal, transform.up);
			_contacts[key] = e;
		}
	}

	private void FixedUpdate()
	{
		Report = Build();
		_contacts.Clear();
	}

	public string Report { get; private set; } = "";

	private string Build()
	{
		var sb = new StringBuilder();
		foreach (var (key, e) in _contacts)
		{
			sb.Append($"{key}: {e.count} contacts, separation {e.minSeparation:F3}, normal.up {e.normalUp:F3}\n");
		}
		return sb.ToString();
	}
}
#endif
