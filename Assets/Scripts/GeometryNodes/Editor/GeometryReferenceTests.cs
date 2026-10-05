using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// The written node references (the package's and each game assembly's) list every registered node type, each
		/// in its assembly's file, and nothing that's gone, so a new node fails until they're regenerated (Tools &gt;
		/// Geometry Nodes &gt; Write Node Reference, or python tools/geonodes-reference.py)
		[Test]
		public void NodeReferenceCoversEveryNodeType()
		{
			var root = Path.GetDirectoryName(Application.dataPath);
			var entries = NodeReference.Entries(root);
			var generated = NodeReference.ListedKeys(NodeReference.Markdown(entries));
			Assert.That(NodeRegistry.Types.Keys.Where(k => !generated.Contains(k)), Is.Empty, "the generator left these out");

			var written = new System.Collections.Generic.HashSet<string>();
			foreach (var assembly in NodeReference.Assemblies(entries))
			{
				var file = NodeReference.OutputFor(assembly);
				var path = Path.Combine(root, file);
				Assert.That(File.Exists(path), Is.True, file + " is missing: regenerate it");
				var listed = NodeReference.ListedKeys(File.ReadAllText(path));
				var own = entries.Where(e => e.Assembly == assembly).Select(e => e.Key).ToList();
				Assert.That(own.Where(k => !listed.Contains(k)), Is.Empty, "not in " + file + " yet: regenerate it");
				written.UnionWith(listed);
			}
			Assert.That(written.Where(k => !NodeRegistry.Types.ContainsKey(k)), Is.Empty, "in a reference but no longer a node: regenerate it");
		}
	}
}
