using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// A node that touches a destroyed or reloaded Unity object on a worker (after an Undo) is run again on the main
		/// thread, not shown as an error: Unity's refusal there is an InvalidOperationException, not a UnityException
		[Test]
		public void MainThreadRefusalsOfEveryKindAreRecognised()
		{
			Assert.IsTrue(MainThread.IsMainThreadOnly(new System.InvalidOperationException("EnsureRunningOnMainThread can only be called from the main thread")));
			Assert.IsTrue(MainThread.IsMainThreadOnly(new UnityException("GetName can only be called from the main thread.")));
			Assert.IsFalse(MainThread.IsMainThreadOnly(new System.InvalidOperationException("Sequence contains no elements")));

			// The real thing: a destroyed mesh compared with null on a worker
			var mesh = new Mesh();
			Object.DestroyImmediate(mesh);
			System.Exception caught = null;
			System.Threading.Tasks.Task.Run(() =>
			{
				try
				{
					var _ = mesh != null;
				}
				catch (System.Exception e)
				{
					caught = e;
				}
			}).Wait();
			if (caught != null)
			{
				Assert.IsTrue(MainThread.IsMainThreadOnly(caught), "Unity's refusal wasn't recognised: " + caught.GetType().Name + ": " + caught.Message);
			}
		}
	}
}
