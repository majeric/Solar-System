using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

public static class MeshBaker
{
	private static Dictionary<Mesh, JobHandle> jobsByMesh;

	static MeshBaker()
	{
		jobsByMesh = new Dictionary<Mesh, JobHandle>();
	}

	public static void BakeMeshImmediate(Mesh mesh)
	{
		BakeJob job = new BakeJob(mesh.GetInstanceID());
		JobHandle currentJob = job.Schedule();
		currentJob.Complete();
	}

	public static void StartBakingMesh(Mesh mesh)
	{
		BakeJob job = new BakeJob(mesh.GetInstanceID());
		JobHandle currentJob = job.Schedule();
		jobsByMesh.Add(mesh, currentJob);
	}

	public static void EnsureBakingComplete(Mesh mesh)
	{
		if (jobsByMesh.ContainsKey(mesh))
		{
			jobsByMesh[mesh].Complete();
			jobsByMesh.Remove(mesh);
		}
		else
		{
			BakeMeshImmediate(mesh);
		}
	}
}

public struct BakeJob : IJob
{
	private int meshID;

	public BakeJob(int meshID)
	{
		this.meshID = meshID;
	}

	public void Execute()
	{
		Physics.BakeMesh((EntityId)meshID, false);
	}
}