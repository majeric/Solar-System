using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Compiles every pass of the given shaders (one temporary material each, plus any real material that uses it) and
/// writes the compiler's messages and the SRP Batcher verdict to Temp/shader-validate.txt. A shader's first compile
/// of a vertex/fragment pass otherwise only happens when something draws it.
public static class ShaderValidate
{
	public static string Run(string[] shaderPaths, string[] extraKeywords)
	{
		StringBuilder sb = new StringBuilder();
		foreach (string path in shaderPaths)
		{
			Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
			if (shader == null)
			{
				sb.AppendLine("== " + path + ": NOT LOADED");
				continue;
			}
			sb.AppendLine("== " + shader.name + "  (" + path + ")");
			ShaderUtil.ClearShaderMessages(shader);
			Material m = new Material(shader);
			if (extraKeywords != null)
			{
				foreach (string k in extraKeywords)
				{
					m.EnableKeyword(k);
				}
			}
			int passes = m.passCount;
			for (int p = 0; p < passes; p++)
			{
				ShaderUtil.CompilePass(m, p, true);
			}
			Call("FetchCachedMessages", shader);
			ShaderMessage[] msgs = ShaderUtil.GetShaderMessages(shader);
			HashSet<string> seen = new HashSet<string>();
			foreach (ShaderMessage msg in msgs)
			{
				string line = msg.severity + " " + msg.file + ":" + msg.line + " [" + msg.platform + "] " + msg.message;
				if (seen.Add(line))
				{
					sb.AppendLine("  " + line);
				}
			}
			sb.AppendLine("  passes=" + passes + " supported=" + shader.isSupported + " messages=" + msgs.Length);
			int sub = 0;
			int code = (int)Call("GetSRPBatcherCompatibilityCode", shader, sub);
			sb.AppendLine("  SRPBatcher: " + (code == 0 ? "compatible" : (string)Call("GetSRPBatcherCompatibilityIssueReason", shader, sub, code)));
			Object.DestroyImmediate(m);
		}
		File.WriteAllText("Temp/shader-validate.txt", sb.ToString());
		return sb.ToString();
	}

	private static object Call(string name, params object[] args)
	{
		System.Reflection.MethodInfo mi = typeof(ShaderUtil).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
		return mi.Invoke(null, args);
	}

	public static void RunAsJob(string[] shaderPaths, string[] extraKeywords)
	{
		EditorApplication.CallbackFunction f = null;
		f = () =>
		{
			EditorApplication.update -= f;
			try
			{
				Run(shaderPaths, extraKeywords);
			}
			catch (System.Exception e)
			{
				File.WriteAllText("Temp/shader-validate.txt", "error " + e);
			}
		};
		EditorApplication.update += f;
		EditorApplication.QueuePlayerLoopUpdate();
	}
}

/// Lists the materials whose shader has no pass the Universal pipeline draws (the pink ones), to Temp/pink-scan.txt.
public static class PinkScan
{
	public static void RunAsJob()
	{
		EditorApplication.CallbackFunction f = null;
		f = () =>
		{
			EditorApplication.update -= f;
			System.Text.StringBuilder sb = new System.Text.StringBuilder();
			Dictionary<string, int> counts = new Dictionary<string, int>();
			Dictionary<string, string> sample = new Dictionary<string, string>();
			foreach (string guid in AssetDatabase.FindAssets("t:Material"))
			{
				string path = AssetDatabase.GUIDToAssetPath(guid);
				if (path.StartsWith("Packages/"))
				{
					continue;
				}
				Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
				if (m == null || m.shader == null)
				{
					continue;
				}
				Shader s = m.shader;
				bool drawn = false;
				string[] urp = { "UniversalForward", "UniversalForwardOnly", "SRPDefaultUnlit", "UniversalGBuffer", "" };
				for (int p = 0; p < m.passCount && !drawn; p++)
				{
					ShaderTagId id = s.FindPassTagValue(0, p, new ShaderTagId("LightMode"));
					string name = id.name ?? "";
					foreach (string u in urp)
					{
						if (name == u)
						{
							drawn = true;
						}
					}
				}
				if (!drawn)
				{
					string key = s.name;
					counts[key] = counts.ContainsKey(key) ? counts[key] + 1 : 1;
					if (!sample.ContainsKey(key))
					{
						sample[key] = path;
					}
				}
			}
			foreach (KeyValuePair<string, int> kv in counts)
			{
				sb.AppendLine(kv.Value + "  " + kv.Key + "  e.g. " + sample[kv.Key]);
			}
			File.WriteAllText("Temp/pink-scan.txt", sb.ToString());
		};
		EditorApplication.update += f;
		EditorApplication.QueuePlayerLoopUpdate();
	}
}
