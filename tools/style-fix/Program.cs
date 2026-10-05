using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

// Mechanical style fixes for Heliopause's C#, checked with the compiler's own syntax tree (Majeric, 2026-10-04: clear
// Rider's yellow). Commands, each taking files or folders (a folder: every .cs below it):
//   braces   puts braces round every if, else, for, foreach and while body that has none (Allman, tabs)
//   xmldoc   escapes the < > and & in /// comments that aren't doc tags, so Rider reads them as valid XML
//   propertyids <rider.json>   swaps the names in the shader property lookups Rider reported (a saved lint_files
//            result) for cached Shader.PropertyToID ids declared at the top of their class
// Add --check to report without writing. Each changed file is parsed again and must have the same tokens as before
// apart from the added braces (for xmldoc: the same code), or it is left alone and reported.
public static class Program
{
	private static readonly CSharpParseOptions Options = CSharpParseOptions.Default
		.WithLanguageVersion(LanguageVersion.Latest)
		.WithPreprocessorSymbols("UNITY_EDITOR", "UNITY_STANDALONE", "UNITY_STANDALONE_WIN", "UNITY_2022_3_OR_NEWER", "UNITY_6000_0_OR_NEWER", "DEBUG");

	public static int Main(string[] args)
	{
		if (args.Length < 2)
		{
			Console.Error.WriteLine("usage: style-fix braces|xmldoc [--check] <files or folders> | propertyids [--check] <rider.json>");
			return 2;
		}

		string command = args[0];
		bool check = args.Contains("--check");
		if (command == "propertyids")
		{
			return PropertyIds(args.Skip(1).First(a => a != "--check"), check);
		}

		List<string> files = new List<string>();
		foreach (string a in args.Skip(1).Where(a => a != "--check"))
		{
			if (Directory.Exists(a))
			{
				files.AddRange(Directory.GetFiles(a, "*.cs", SearchOption.AllDirectories));
			}
			else if (File.Exists(a))
			{
				files.Add(a);
			}
			else
			{
				Console.Error.WriteLine("no such file or folder: " + a);
			}
		}

		int changed = 0, edits = 0, refused = 0;
		List<string> locked = new List<string>();
		foreach (string file in files)
		{
			byte[] bytes = File.ReadAllBytes(file);
			bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
			string text = File.ReadAllText(file);
			int count;
			string fixedText = command switch
			{
				"braces" => Braces(text, out count),
				"xmldoc" => XmlDoc(text, out count),
				_ => throw new ArgumentException("unknown command " + command),
			};
			if (count == 0 || fixedText == text)
			{
				continue;
			}

			string problem = command == "braces" ? SameTokensBesidesBraces(text, fixedText) : SameCode(text, fixedText);
			if (problem != null)
			{
				refused++;
				Console.WriteLine($"REFUSED {file}: {problem}");
				continue;
			}

			if (!check && !Write(file, fixedText, bom))
			{
				locked.Add(file);
				continue;
			}

			changed++;
			edits += count;
		}

		foreach (string file in locked)
		{
			Console.WriteLine($"LOCKED {file}: another program holds it open; run again once it lets go");
		}

		Console.WriteLine($"{command}: {edits} fixes in {changed} files{(check ? " (check only, nothing written)" : "")}; {refused} refused, {locked.Count} locked");
		return refused + locked.Count > 0 ? 1 : 0;
	}

	/// <summary>Writes the file, trying again for a few seconds while another program (the IDE, the editor) holds it</summary>
	private static bool Write(string file, string text, bool bom)
	{
		for (int attempt = 0; attempt < 10; attempt++)
		{
			try
			{
				File.WriteAllText(file, text, new UTF8Encoding(bom));
				return true;
			}
			catch (IOException)
			{
				System.Threading.Thread.Sleep(500);
			}
		}

		return false;
	}

	// ---- braces ----

	/// <summary>The bodies that need braces: an if's, an else's (not else-if), a loop's</summary>
	private static IEnumerable<StatementSyntax> Bodies(SyntaxNode root)
	{
		foreach (SyntaxNode n in root.DescendantNodes())
		{
			StatementSyntax body = n switch
			{
				IfStatementSyntax s => s.Statement,
				ElseClauseSyntax s when s.Statement is not IfStatementSyntax => s.Statement,
				ForStatementSyntax s => s.Statement,
				ForEachStatementSyntax s => s.Statement,
				ForEachVariableStatementSyntax s => s.Statement,
				WhileStatementSyntax s => s.Statement,
				_ => null,
			};
			if (body != null && body is not BlockSyntax)
			{
				yield return body;
			}
		}
	}

	private static string Braces(string text, out int count)
	{
		count = 0;
		string nl = text.Contains("\r\n") ? "\r\n" : "\n";
		// Innermost first, a layer a pass: an outer body holding an unbraced one waits for the next pass
		for (int pass = 0; pass < 20; pass++)
		{
			SyntaxNode root = CSharpSyntaxTree.ParseText(text, Options).GetRoot();
			List<StatementSyntax> bodies = Bodies(root).ToList();
			if (bodies.Count == 0)
			{
				break;
			}

			HashSet<StatementSyntax> set = new HashSet<StatementSyntax>(bodies);
			List<(int start, int end, string with)> edits = new List<(int start, int end, string with)>();
			foreach (StatementSyntax body in bodies)
			{
				if (body.DescendantNodes().OfType<StatementSyntax>().Any(set.Contains))
				{
					continue;
				}

				(int start, int end, string with)? e = BraceEdit(text, body, nl);
				if (e.HasValue)
				{
					edits.Add(e.Value);
				}
			}

			if (edits.Count == 0)
			{
				break;
			}

			StringBuilder sb = new StringBuilder(text);
			foreach ((int start, int end, string with) in edits.OrderByDescending(e => e.start))
			{
				sb.Remove(start, end - start);
				sb.Insert(start, with);
			}

			text = sb.ToString();
			count += edits.Count;
		}

		return text;
	}

	/// <summary>Replaces from the end of the keyword or ")" before the body to the end of the body's line comment with
	/// the body in an Allman block at its owner's indentation. A comment or directive between them leaves it alone.</summary>
	private static (int start, int end, string with)? BraceEdit(string text, StatementSyntax body, string nl)
	{
		SyntaxToken before = body.GetFirstToken().GetPreviousToken();
		if (before.TrailingTrivia.Concat(body.GetLeadingTrivia()).Any(t => IsComment(t) || t.IsDirective || t.IsKind(SyntaxKind.DisabledTextTrivia)))
		{
			return null;
		}

		string indent = IndentOf(text, body.Parent.SpanStart);
		int start = before.Span.End;
		int end = body.Span.End;
		string trailing = "";
		foreach (SyntaxTrivia t in body.GetTrailingTrivia())
		{
			if (t.IsKind(SyntaxKind.EndOfLineTrivia))
			{
				break;
			}

			if (t.IsDirective || t.IsKind(SyntaxKind.DisabledTextTrivia))
			{
				return null;
			}

			if (IsComment(t))
			{
				trailing = " " + t.ToString();
				end = t.Span.End;
			}
		}

		string inner = body.ToString();
		// A body that sat on its owner's line: its later lines move in a level with it
		if (LineOf(text, body.SpanStart) == LineOf(text, before.Span.End) && inner.Contains('\n'))
		{
			inner = inner.Replace(nl, nl + "\t");
		}

		string with = nl + indent + "{" + nl + indent + "\t" + inner + trailing + nl + indent + "}";
		// An else on the body's line moves to its own line after the closing brace
		SyntaxToken next = body.GetLastToken().GetNextToken();
		if (trailing.Length == 0 && next.IsKind(SyntaxKind.ElseKeyword) && LineOf(text, next.SpanStart) == LineOf(text, body.Span.End))
		{
			with += nl + indent;
			end = next.SpanStart;
		}

		return (start, end, with);
	}

	private static bool IsComment(SyntaxTrivia t) => t.IsKind(SyntaxKind.SingleLineCommentTrivia) || t.IsKind(SyntaxKind.MultiLineCommentTrivia);

	private static int LineOf(string text, int position)
	{
		int line = 0;
		for (int i = 0; i < position && i < text.Length; i++)
		{
			if (text[i] == '\n')
			{
				line++;
			}
		}

		return line;
	}

	private static string IndentOf(string text, int position)
	{
		int lineStart = position == 0 ? 0 : text.LastIndexOf('\n', position - 1) + 1;
		int i = lineStart;
		while (i < text.Length && (text[i] == '\t' || text[i] == ' '))
		{
			i++;
		}

		return text.Substring(lineStart, i - lineStart);
	}

	/// <summary>Null when the new text's tokens are the old ones plus braces only</summary>
	private static string SameTokensBesidesBraces(string before, string after)
	{
		SyntaxTree t1 = CSharpSyntaxTree.ParseText(before, Options);
		SyntaxTree t2 = CSharpSyntaxTree.ParseText(after, Options);
		if (t2.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error) > t1.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error))
		{
			return "the result doesn't parse";
		}

		if (!Tokens(t1, true).SequenceEqual(Tokens(t2, true)))
		{
			return "the tokens changed beyond braces";
		}

		return Tokens(t2, false).Count > Tokens(t1, false).Count ? null : "no braces were added";
	}

	private static List<string> Tokens(SyntaxTree tree, bool withoutBraces) => tree.GetRoot().DescendantTokens()
		.Where(t => !withoutBraces || !(t.IsKind(SyntaxKind.OpenBraceToken) || t.IsKind(SyntaxKind.CloseBraceToken)))
		.Select(t => t.Text).ToList();

	// ---- propertyids ----

	/// <summary>Where Rider reported "String based property lookup is inefficient" (a lint_files result saved as JSON, its
	/// paths relative to the project), swaps the property's name for a cached id: a field
	/// static readonly int NameId = Shader.PropertyToID("name") at the top of the class, used in the call</summary>
	private static int PropertyIds(string json, bool check)
	{
		System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(json));
		System.Text.Json.JsonElement items = doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array ? doc.RootElement : doc.RootElement.GetProperty("items");
		int changedFiles = 0, swaps = 0, missed = 0;
		foreach (System.Text.Json.JsonElement item in items.EnumerateArray())
		{
			string file = item.GetProperty("filePath").GetString().Replace('\\', Path.DirectorySeparatorChar);
			List<(int line, int column)> spots = new List<(int line, int column)>();
			foreach (System.Text.Json.JsonElement p in item.GetProperty("problems").EnumerateArray())
			{
				if (p.GetProperty("description").GetString().StartsWith("String based property lookup"))
				{
					spots.Add((p.GetProperty("line").GetInt32(), p.GetProperty("column").GetInt32()));
				}
			}

			if (spots.Count == 0 || !File.Exists(file))
			{
				continue;
			}

			byte[] bytes = File.ReadAllBytes(file);
			bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
			string text = File.ReadAllText(file);
			string nl = text.Contains("\r\n") ? "\r\n" : "\n";
			SyntaxTree tree = CSharpSyntaxTree.ParseText(text, Options);
			SyntaxNode root = tree.GetRoot();
			Microsoft.CodeAnalysis.Text.SourceText source = tree.GetText();
			// Each literal to swap, and the fields each type needs (name -> field)
			Dictionary<LiteralExpressionSyntax, string> swapsHere = new Dictionary<LiteralExpressionSyntax, string>();
			Dictionary<TypeDeclarationSyntax, SortedDictionary<string, string>> fields = new Dictionary<TypeDeclarationSyntax, SortedDictionary<string, string>>();
			foreach ((int line, int column) in spots)
			{
				if (line - 1 >= source.Lines.Count)
				{
					missed++;
					continue;
				}

				int position = source.Lines[line - 1].Start + column - 1;
				InvocationExpressionSyntax call = root.FindToken(position).Parent?.AncestorsAndSelf().OfType<InvocationExpressionSyntax>()
					.FirstOrDefault(c => c.ArgumentList.Arguments.Any(a => a.Expression.IsKind(SyntaxKind.StringLiteralExpression)));
				LiteralExpressionSyntax literal = call?.ArgumentList.Arguments.Select(a => a.Expression).OfType<LiteralExpressionSyntax>()
					.FirstOrDefault(l => l.IsKind(SyntaxKind.StringLiteralExpression));
				TypeDeclarationSyntax type = call?.Ancestors().OfType<TypeDeclarationSyntax>().FirstOrDefault();
				if (literal == null || type == null)
				{
					missed++;
					Console.WriteLine($"MISSED {file}:{line}");
					continue;
				}

				string name = literal.Token.ValueText;
				string field = FieldName(name);
				if (!fields.TryGetValue(type, out SortedDictionary<string, string> own))
				{
					fields[type] = own = new SortedDictionary<string, string>();
				}

				own[name] = field;
				swapsHere[literal] = field;
			}

			if (swapsHere.Count == 0)
			{
				continue;
			}

			List<(int start, int end, string with)> edits = new List<(int start, int end, string with)>();
			foreach (KeyValuePair<LiteralExpressionSyntax, string> s in swapsHere)
			{
				edits.Add((s.Key.Span.Start, s.Key.Span.End, s.Value));
			}

			foreach (KeyValuePair<TypeDeclarationSyntax, SortedDictionary<string, string>> t in fields)
			{
				// Fields the type already declares (a second run, or ids written by hand) aren't declared again
				HashSet<string> declared = new HashSet<string>(t.Key.Members.OfType<FieldDeclarationSyntax>().SelectMany(f => f.Declaration.Variables).Select(v => v.Identifier.Text));
				string indent = IndentOf(text, t.Key.SpanStart) + "\t";
				StringBuilder block = new StringBuilder();
				foreach (KeyValuePair<string, string> f in t.Value)
				{
					if (!declared.Contains(f.Value))
					{
						block.Append(indent + "private static readonly int " + f.Value + " = Shader.PropertyToID(\"" + f.Key + "\");" + nl);
					}
				}

				if (block.Length == 0)
				{
					continue;
				}

				int at = text.IndexOf('\n', t.Key.OpenBraceToken.Span.End) + 1;
				edits.Add((at, at, block + (t.Key.Members.Count > 0 ? nl : "")));
			}

			StringBuilder sb = new StringBuilder(text);
			foreach ((int start, int end, string with) in edits.OrderByDescending(e => e.start).ThenByDescending(e => e.end))
			{
				sb.Remove(start, end - start);
				sb.Insert(start, with);
			}

			string result = sb.ToString();
			if (CSharpSyntaxTree.ParseText(result, Options).GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error) > tree.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error))
			{
				Console.WriteLine($"REFUSED {file}: the result doesn't parse");
				continue;
			}

			if (!check && !Write(file, result, bom))
			{
				Console.WriteLine($"LOCKED {file}");
				continue;
			}

			changedFiles++;
			swaps += swapsHere.Count;
		}

		Console.WriteLine($"propertyids: {swaps} lookups in {changedFiles} files{(check ? " (check only, nothing written)" : "")}; {missed} not found");
		return missed > 0 ? 1 : 0;
	}

	/// <summary>"_MainTex" or "planet centre" -&gt; MainTexId, "planetCentre" -&gt; PlanetCentreId</summary>
	private static string FieldName(string property)
	{
		StringBuilder sb = new StringBuilder();
		bool upper = true;
		foreach (char c in property)
		{
			if (!char.IsLetterOrDigit(c))
			{
				upper = true;
				continue;
			}

			sb.Append(upper ? char.ToUpperInvariant(c) : c);
			upper = false;
		}

		if (sb.Length == 0 || char.IsDigit(sb[0]))
		{
			sb.Insert(0, "Property");
		}

		return sb + "Id";
	}

	// ---- xmldoc ----

	private static readonly Regex DocTag = new Regex(@"\G</?(summary|param|paramref|typeparam|typeparamref|returns|remarks|inheritdoc|exception|example|see|seealso|c|code|para|list|item|term|description|value|br)\b[^<>]*/?>");
	private static readonly Regex Entity = new Regex(@"\G&(lt|gt|amp|quot|apos|#\d+|#x[0-9a-fA-F]+);");

	private static string XmlDoc(string text, out int count)
	{
		int n = 0;
		string result = Regex.Replace(text, @"(?m)^([ \t]*///)([^\r\n]*)", m =>
		{
			string body = m.Groups[2].Value;
			StringBuilder sb = new StringBuilder();
			int i = 0;
			while (i < body.Length)
			{
				Match tag = DocTag.Match(body, i);
				if (tag.Success)
				{
					sb.Append(tag.Value);
					i += tag.Length;
					continue;
				}

				Match entity = Entity.Match(body, i);
				if (entity.Success)
				{
					sb.Append(entity.Value);
					i += entity.Length;
					continue;
				}

				char c = body[i];
				string escaped = c switch { '<' => "&lt;", '>' => "&gt;", '&' => "&amp;", _ => null };
				if (escaped != null)
				{
					sb.Append(escaped);
					n++;
				}
				else
				{
					sb.Append(c);
				}

				i++;
			}

			return m.Groups[1].Value + sb;
		});
		count = n;
		return result;
	}

	/// <summary>Null when only /// comment text changed</summary>
	private static string SameCode(string before, string after)
	{
		List<string> a = Tokens(CSharpSyntaxTree.ParseText(before, Options), false);
		List<string> b = Tokens(CSharpSyntaxTree.ParseText(after, Options), false);
		return a.SequenceEqual(b) ? null : "the code changed";
	}
}
