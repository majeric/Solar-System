try {
System.Text.StringBuilder t = new System.Text.StringBuilder();
UnityEngine.Transform ha = UnityEngine.GameObject.Find("Humble Abode").transform;
UnityEngine.Vector3 o = ha.TransformPoint(new UnityEngine.Vector3(-36.92f, -2892.01f, -5486.73f));
UnityEngine.Vector3 d = ha.TransformDirection(new UnityEngine.Vector3(0.97f, -0.22f, -0.07f)).normalized;
UnityEngine.Camera cam = UnityEngine.Camera.main;
t.AppendLine("origin " + o + " camera now " + (cam ? cam.transform.position.ToString() : "none") + " apart " + (cam ? (cam.transform.position - o).magnitude.ToString("F1") : ""));
UnityEngine.RaycastHit[] hits = UnityEngine.Physics.RaycastAll(o, d, 40f, ~0, UnityEngine.QueryTriggerInteraction.Collide);
System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
foreach (UnityEngine.RaycastHit h in hits)
{
	string p = h.collider.name; UnityEngine.Transform u = h.collider.transform.parent; int k = 0;
	while (u != null && k++ < 6) { p = u.name + " > " + p; u = u.parent; }
	t.AppendLine(h.distance.ToString("F1") + " m  " + h.collider.GetType().Name + (h.collider.isTrigger ? " (trigger)" : "") + " size " + h.collider.bounds.size.ToString("F1") + "  " + p);
}
return t.ToString();
} catch (System.Exception e) { return e.ToString(); }
