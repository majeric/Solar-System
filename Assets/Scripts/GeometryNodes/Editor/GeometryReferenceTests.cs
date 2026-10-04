using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// The written node reference lists every registered node type and nothing that's gone, so a new node fails
		/// until the reference is regenerated (Tools > Geometry Nodes > Write Node Reference, or
		/// python tools/geonodes-reference.py)
		[Test]
		public void NodeReferenceCoversEveryNodeType()
		{
			var root = Path.GetDirectoryName(Application.dataPath);
			var generated = NodeReference.ListedKeys(NodeReference.Markdown(NodeReference.Entries(root)));
			Assert.That(NodeRegistry.Types.Keys.Where(k => !generated.Contains(k)), Is.Empty, "the generator left these out");

			var path = Path.Combine(root, NodeReference.OutputPath);
			Assert.That(File.Exists(path), Is.True, NodeReference.OutputPath + " is missing: regenerate it");
			var written = NodeReference.ListedKeys(File.ReadAllText(path));
			Assert.That(NodeRegistry.Types.Keys.Where(k => !written.Contains(k)), Is.Empty, "not in the reference yet: regenerate it");
			Assert.That(written.Where(k => !NodeRegistry.Types.ContainsKey(k)), Is.Empty, "in the reference but no longer a node: regenerate it");
		}
	}
}
