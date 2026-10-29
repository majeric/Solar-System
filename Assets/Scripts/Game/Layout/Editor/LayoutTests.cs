using System.Linq;
using NUnit.Framework;

namespace Layout
{
	/// Runs the world layout's EditMode tests (every [Test] in the Layout namespace) without the Test Runner window,
	/// for tools/layout-tests.sh
	public static class LayoutTests
	{
		public static string RunAll(string filter = "")
		{
			System.Text.StringBuilder report = new System.Text.StringBuilder();
			int passed = 0;
			int failed = 0;
			int skipped = 0;
			string[] wanted = (filter ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
			foreach (System.Type type in typeof(LayoutTests).Assembly.GetTypes().Where(t => t.Namespace == "Layout" && t.IsClass && !t.IsAbstract))
			{
				object suite = null;
				foreach (System.Reflection.MethodInfo method in type.GetMethods())
				{
					if (method.GetCustomAttributes(typeof(TestAttribute), false).Length == 0)
					{
						continue;
					}
					if (wanted.Length > 0 && !wanted.Any(w => method.Name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0))
					{
						continue;
					}
					System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
					try
					{
						suite ??= System.Activator.CreateInstance(type);
						method.Invoke(suite, null);
						passed++;
						report.AppendLine($"pass {method.Name} ({timer.ElapsedMilliseconds} ms)");
					}
					catch (System.Exception e) when ((e.InnerException ?? e) is IgnoreException)
					{
						// Assert.Ignore: a test that has nothing to test as the layout stands (terracing off)
						skipped++;
						report.AppendLine("skip " + method.Name + ": " + (e.InnerException ?? e).Message);
					}
					catch (System.Exception e)
					{
						failed++;
						System.Exception inner = e.InnerException ?? e;
						report.AppendLine("FAIL " + method.Name + ": " + inner.Message.Replace('\r', ' ').Replace('\n', ' '));
					}
				}
			}

			report.AppendLine($"{passed} passed, {failed} failed" + (skipped > 0 ? $", {skipped} skipped" : ""));
			return report.ToString();
		}
	}
}
