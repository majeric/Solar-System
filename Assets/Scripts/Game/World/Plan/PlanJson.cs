using System;
using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace World
{
	/// Writes the plan as JSON with the same field names JsonUtility reads, without needing the engine (the planner
	/// also runs outside Unity). Public fields only; floats are kept to seven significant figures.
	public static class PlanJson
	{
		public static string Write(object value)
		{
			StringBuilder sb = new StringBuilder(1 << 22);
			Value(sb, value, 0);
			return sb.ToString();
		}

		private static void Value(StringBuilder sb, object value, int depth)
		{
			switch (value)
			{
				case null:
					sb.Append("null");
					return;
				case string s:
					Text(sb, s);
					return;
				case bool b:
					sb.Append(b ? "true" : "false");
					return;
				case float f:
					sb.Append(float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("G7", CultureInfo.InvariantCulture));
					return;
				case double d:
					sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "0" : d.ToString("G9", CultureInfo.InvariantCulture));
					return;
				case int i:
					sb.Append(i.ToString(CultureInfo.InvariantCulture));
					return;
				case IList list:
					sb.Append('[');
					for (int k = 0; k < list.Count; k++)
					{
						if (k > 0)
						{
							sb.Append(',');
						}

						if (depth < 2 && !(list[k] is IConvertible))
						{
							sb.Append('\n');
						}

						Value(sb, list[k], depth + 1);
					}

					sb.Append(']');
					return;
			}

			sb.Append('{');
			bool first = true;
			foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
			{
				if (!first)
				{
					sb.Append(',');
				}

				first = false;
				Text(sb, field.Name);
				sb.Append(':');
				Value(sb, field.GetValue(value), depth + 1);
			}

			sb.Append('}');
		}

		private static void Text(StringBuilder sb, string s)
		{
			sb.Append('"');
			foreach (char c in s)
			{
				switch (c)
				{
					case '"':
						sb.Append("\\\"");
						break;
					case '\\':
						sb.Append("\\\\");
						break;
					case '\n':
						sb.Append("\\n");
						break;
					default:
						if (c < ' ')
						{
							sb.Append("\\u").Append(((int)c).ToString("x4"));
						}
						else
						{
							sb.Append(c);
						}

						break;
				}
			}

			sb.Append('"');
		}
	}
}
