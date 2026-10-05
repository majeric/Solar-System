using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// Every concrete node class in every loaded assembly (the package's and a game's) is registered by some
		/// module at its attribute's path, so a node whose line was forgotten fails here instead of vanishing from
		/// graphs (reflection is fine in a test)
		[Test]
		public void EveryNodeClassIsRegistered()
		{
			var missing = new List<string>();
			foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type[] types;
				try { types = assembly.GetTypes(); }
				catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
				foreach (var t in types)
				{
					if (t.IsAbstract || !typeof(GeoNode).IsAssignableFrom(t))
					{
						continue;
					}
					var a = t.GetCustomAttribute<GeoNodeAttribute>();
					if (a == null)
					{
						missing.Add(t.FullName + " (no GeoNode attribute)");
					}
					else if (!NodeRegistry.Types.TryGetValue(a.Path, out var registered) || registered != t)
					{
						missing.Add(t.FullName + " as " + a.Path);
					}
				}
			}

			Assert.That(missing, Is.Empty, "not registered by any module (CoreNodes, or the game's)");
		}

		/// Each registered factory makes its own type
		[Test]
		public void RegisteredNodesBuildAsTheirType()
		{
			foreach (var kv in NodeRegistry.Types)
			{
				var node = NodeRegistry.Create(kv.Key);
				Assert.IsNotNull(node, kv.Key);
				Assert.AreEqual(kv.Value, node.GetType(), kv.Key);
			}
		}
	}
}
