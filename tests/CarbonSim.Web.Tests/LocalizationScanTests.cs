using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace CarbonSim.Web.Tests;

/// <summary>
/// Every word a screen shows comes from the resources, so a literal fragment left in the markup
/// is a translation the language switch can never reach. This test reads the markup the way a
/// reader sees it: comments and code cut away, resource lookups and data expressions skipped, and
/// whatever letters are left must be on the allow-list.
/// </summary>
public sealed class LocalizationScanTests
{
    /// <summary>
    /// Bare words the scan lets through. Empty by default: nothing on a screen reads the same in
    /// both languages except through a resource value, and the test should stay that strict.
    /// </summary>
    private static readonly HashSet<string> AllowedWords = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Fragments of user-facing copy that may never be built inside a .cs file under Components:
    /// the per-year rate, the option sentence and the duration clock all live in the resources,
    /// with placeholders for the figures.
    /// </summary>
    private static readonly string[] ForbiddenCodeFragments =
    [
        "t/yr",
        "(cost ",
        "}h ",
        "}m ",
    ];

    [Fact]
    public void No_razor_markup_carries_literal_English_outside_the_allow_list()
    {
        List<string> failures = [];

        foreach (string path in RazorFiles())
        {
            failures.AddRange(ScanMarkup(path));
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty("every screen word belongs in SharedStrings so the language switch can reach it");
    }

    [Fact]
    public void No_component_code_builds_screen_copy_from_literals()
    {
        List<string> failures = [];

        foreach (string path in ComponentCodeFiles())
        {
            failures.AddRange(ScanCodeLiterals(path));
        }

        string.Join(Environment.NewLine, failures).Should().BeEmpty("durations, rates and option sentences live in SharedStrings, not in string literals");
    }

    private static IEnumerable<string> RazorFiles() =>
        Directory.EnumerateFiles(ComponentRoot(), "*.razor", SearchOption.AllDirectories);

    private static IEnumerable<string> ComponentCodeFiles() =>
        Directory.EnumerateFiles(ComponentRoot(), "*.cs", SearchOption.AllDirectories);

    private static string ComponentRoot() =>
        Path.Combine(RepositoryRoot(), "src", "CarbonSim.Web", "Components");

    private static List<string> ScanMarkup(string path)
    {
        string text = File.ReadAllText(path);

        // A reader never sees comments or the code block: only the markup above it.
        // A reader never sees comments, directives, code blocks or control flow: the blanks
        // keep every line number honest for the failure messages below.
        text = Regex.Replace(text, "@[*].*?[*]@", Blank, RegexOptions.Singleline);
        text = Regex.Replace(text, "<!--[\\s\\S]*?-->", Blank);
        text = Regex.Replace(text, @"^\s*///.*$", Blank, RegexOptions.Multiline);
        // Directives are instructions to the compiler, never words on a screen.
        text = Regex.Replace(
            text,
            @"^\s*@(page|layout|inherits|implements|inject|using|namespace|attribute|preservewhitespace)\b.*$",
            Blank,
            RegexOptions.Multiline | RegexOptions.IgnoreCase);
        // The code block goes before any stripping that could blank its marker: an
        // @-expression pass would read @code as just another expression.
        Match codeBlock = Regex.Match(text, @"@(code|functions)\b");
        if (codeBlock.Success)
        {
            text = text[..codeBlock.Index];
        }

        // A @{ ... } block in the markup is pure code (a row building its own element ids).
        text = StripCodeBlocks(text);
        // Control-flow statements are code even where they wrap the markup: the @if and its
        // condition go, the markup they guard stays. A bare else only ever continues a brace.
        text = StripControlFlow(text);
        // Inside a control-flow body the statements need no @: a declaration or an if of
        // their own, on lines no sentence shares.
        text = StripStatementLines(text);
        // Every @-expression goes before the text nodes are cut out: a comparison or a lambda
        // inside one (row.OfferedVolume > 0m, bid => bid.Awarded) must not split the node it
        // sits in, and its identifiers are code, not screen copy.
        text = StripAtExpressions(text);
        List<string> failures = [];
        int[] lines = LineStarts(text);

        foreach (Match match in Regex.Matches(text, ">([^<>]*)<"))
        {
            // A statement line is code a control-flow body declares (an element id local), not
            // a sentence: markup text never carries a semicolon, entities aside.
            string visible = StripExpressions(match.Groups[1].Value);
            if (visible.Contains(';'))
            {
                continue;
            }

            foreach (Match word in Regex.Matches(visible, @"\p{L}+"))
            {
                if (!AllowedWords.Contains(word.Value))
                {
                    failures.Add($"{Relative(path)}:{LineOf(lines, match.Index)} carries literal '{word.Value}'");
                }
            }
        }

        return failures;
    }

    /// <summary>
    /// What is left of a text node once resource lookups, formatting calls and data are taken out.
    /// An @-expression is a dotted identifier path followed by any number of balanced bracket or
    /// parenthesis groups, or one balanced parenthesis group straight away.
    /// </summary>
    private static string StripExpressions(string node)
    {
        node = Regex.Replace(node, @"&\w+;", " ");

        StringBuilder kept = new(node.Length);
        int i = 0;

        while (i < node.Length)
        {
            if (node[i] != '@')
            {
                kept.Append(node[i]);
                i++;
                continue;
            }

            i++;

            if (i < node.Length && node[i] == '(')
            {
                i = SkipBalanced(node, i, '(', ')');
                continue;
            }

            while (i < node.Length && (char.IsLetterOrDigit(node[i]) || node[i] == '_' || node[i] == '.'))
            {
                i++;
            }

            while (i < node.Length && (node[i] == '[' || node[i] == '('))
            {
                i = SkipBalanced(node, i, node[i], node[i] == '[' ? ']' : ')');
            }
        }

        return kept.ToString();
    }

    private static int SkipBalanced(string text, int open, char openChar, char closeChar)
    {
        int depth = 0;
        int i = open;

        while (i < text.Length)
        {
            // A bracket inside a string literal does not open or close anything: the auction
            // history guards a forward sale with "(" and ")" of its own.
            if (text[i] == '\"')
            {
                i = SkipString(text, i);
                continue;
            }

            if (text[i] == '\'' && IsCharLiteral(text, i))
            {
                i += text[i + 1] == '\\' ? 4 : 3;
                continue;
            }

            if (text[i] == openChar)
            {
                depth++;
            }
            else if (text[i] == closeChar)
            {
                depth--;
                if (depth == 0)
                {
                    return i + 1;
                }
            }

            i++;
        }

        return i;
    }

    /// <summary>
    /// Takes out the Razor control-flow statements (@if with its condition, @foreach, a bare
    /// else continuing a brace) while leaving the markup they guard in place for the scan.
    /// </summary>
    private static string StripControlFlow(string text)
    {
        StringBuilder kept = new(text.Length);
        int i = 0;

        while (i < text.Length)
        {
            // A bare else only ever continues a brace: "} else {" or "} else if (...) {".
            if (text[i] == '}' && Regex.IsMatch(text[i..], @"^\}\s*else\b", RegexOptions.None, TimeSpan.FromSeconds(1)))
            {
                Match bare = Regex.Match(text[i..], @"^\}\s*else(\s+if)?\b", RegexOptions.None, TimeSpan.FromSeconds(1));
                int end = SkipGroups(text, i + bare.Length);
                BlankTo(kept, text, i, end);
                i = end;
                continue;
            }

            if (text[i] == '@'
                && Regex.Match(text[(i + 1)..], @"^(if|else|foreach|for|while|switch|case|default|do|try|catch|finally|using|lock)\b", RegexOptions.None, TimeSpan.FromSeconds(1)) is { Success: true } keyword)
            {
                int end = SkipGroups(text, i + 1 + keyword.Length);
                BlankTo(kept, text, i, end);
                i = end;
                continue;
            }

            kept.Append(text[i]);
            i++;
        }

        return kept.ToString();
    }

    /// <summary>Skips the parenthesised, bracketed and quoted groups following a keyword.</summary>
    private static int SkipGroups(string text, int i)
    {
        while (true)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }

            if (i < text.Length && (text[i] == '(' || text[i] == '['))
            {
                i = SkipBalanced(text, i, text[i], text[i] == '(' ? ')' : ']');
                continue;
            }

            // A case label: @case "Auction": leaves nothing but the colon behind.
            if (i < text.Length && text[i] == '\"')
            {
                i = SkipString(text, i);
                continue;
            }

            if (i < text.Length && text[i] == ':')
            {
                i++;
                continue;
            }

            return i;
        }
    }

    /// <summary>Skips a "..." literal with its escaped quotes, so counting stays honest.</summary>
    private static int SkipString(string text, int open)
    {
        int i = open + 1;

        while (i < text.Length)
        {
            if (text[i] == '\\' && i + 1 < text.Length)
            {
                i += 2;
                continue;
            }

            if (text[i] == '\"')
            {
                return i + 1;
            }

            i++;
        }

        return i;
    }

    private static bool IsCharLiteral(string text, int i) =>
        (i + 2 < text.Length && text[i + 2] == '\'')
        || (i + 3 < text.Length && text[i + 1] == '\\' && text[i + 3] == '\'');

    /// <summary>
    /// Blanks the statement lines a control-flow body declares without an @: its ifs and elses,
    /// its locals and its dotted calls. A line only qualifies with a brace, a parenthesis group
    /// or a semicolon outside any string to vouch for it, so a sentence starting with If or
    /// For keeps every word it shares the line with.
    /// </summary>
    private static string StripStatementLines(string text)
    {
        string[] lines = text.Split('\n');

        for (int index = 0; index < lines.Length; index++)
        {
            if (LooksLikeCodeLine(lines[index]))
            {
                lines[index] = Blank(Regex.Match(lines[index], ".*"));
            }
        }

        return string.Join('\n', lines);
    }

    private static bool LooksLikeCodeLine(string line)
    {
        string trimmed = line.Trim();

        if (trimmed.Length == 0)
        {
            return false;
        }

        // A control keyword opening a group or a brace: if (openUnit == unit), } else {.
        // The trailing group or brace is required, so a sentence starting with the same word
        // is left for the word scan.
        Match keyword = Regex.Match(
            trimmed,
            @"^(if\s*\(|else\b|foreach\s*\(|for\s*\(|while\s*\(|do\b|switch\s*\(|try\b|catch\b|finally\b|using\s*\(|lock\s*\()",
            RegexOptions.None,
            TimeSpan.FromSeconds(1));

        if (keyword.Success)
        {
            string rest = trimmed[keyword.Length..];
            return rest.Contains('{') || rest.Contains('}') || rest.Contains(';') || rest.TrimEnd().EndsWith(')');
        }

        // Anything else has to show a semicolon outside any string: markup text never does,
        // entities aside, and the entities are still in place to say so.
        string dequoted = WithoutStrings(line);
        if (!dequoted.Contains(';') || dequoted.Contains('&'))
        {
            return false;
        }

        string bare = dequoted.Trim();

        // A declaration (DraftSector sector = ...;), a dotted call (rows.Clear();) or a jump.
        return Regex.IsMatch(bare, @"^[A-Za-z_][\w<>,\?\[\]\s]*\s+[A-Za-z_]\w*\s*(=[^=]|;)", RegexOptions.None, TimeSpan.FromSeconds(1))
            || Regex.IsMatch(bare, @"^[\w.]+\s*\(.*\)\s*;\s*$", RegexOptions.None, TimeSpan.FromSeconds(1))
            || Regex.IsMatch(bare, @"^(return|break|continue|throw)\b", RegexOptions.None, TimeSpan.FromSeconds(1));
    }

    /// <summary>Takes the double-quoted, single-quoted and char literals out of a line.</summary>
    private static string WithoutStrings(string line)
    {
        StringBuilder kept = new(line.Length);
        int i = 0;

        while (i < line.Length)
        {
            if (line[i] == '\"')
            {
                int end = SkipString(line, i);
                kept.Append(' ', end - i);
                i = end;
                continue;
            }

            if (line[i] == '\'' && IsCharLiteral(line, i))
            {
                int end = i + (line[i + 1] == '\\' ? 4 : 3);
                kept.Append(' ', end - i);
                i = end;
                continue;
            }

            kept.Append(line[i]);
            i++;
        }

        return kept.ToString();
    }

    private static string StripAtExpressions(string text)
    {
        StringBuilder kept = new(text.Length);
        int i = 0;

        while (i < text.Length)
        {
            if (text[i] != '@')
            {
                kept.Append(text[i]);
                i++;
                continue;
            }

            int j = i + 1;

            if (j < text.Length && text[j] == '(')
            {
                int end = SkipBalanced(text, j, '(', ')');
                BlankTo(kept, text, i, end);
                i = end;
                continue;
            }

            if (j < text.Length && text[j] == '{')
            {
                int end = SkipCsBraces(text, j);
                BlankTo(kept, text, i, end);
                i = end;
                continue;
            }

            int k = j;
            while (k < text.Length && (char.IsLetterOrDigit(text[k]) || text[k] == '_' || text[k] == '.'))
            {
                k++;
            }

            if (k == j)
            {
                kept.Append(text[i]);
                i++;
                continue;
            }

            int end2 = k;
            while (end2 < text.Length)
            {
                if (text[end2] is '[' or '(')
                {
                    end2 = SkipBalanced(text, end2, text[end2], text[end2] == '[' ? ']' : ')');
                    continue;
                }

                // A dotted continuation off what the brackets returned: @row.Lots[c].Name.
                if (text[end2] == '.'
                    && end2 + 1 < text.Length
                    && (char.IsLetter(text[end2 + 1]) || text[end2 + 1] == '_'))
                {
                    end2++;
                    while (end2 < text.Length && (char.IsLetterOrDigit(text[end2]) || text[end2] == '_'))
                    {
                        end2++;
                    }

                    continue;
                }

                break;
            }

            BlankTo(kept, text, i, end2);
            i = end2;
        }

        return kept.ToString();
    }

    /// <summary>Blanks a regex match, keeping its newlines so line numbers stay honest.</summary>
    private static string Blank(Match match) => Regex.Replace(match.Value, @"[^\r\n]", " ");

    /// <summary>Copies a span as blanks, keeping its newlines so line numbers stay honest.</summary>
    private static void BlankTo(StringBuilder kept, string text, int from, int to)
    {
        for (int i = from; i < to && i < text.Length; i++)
        {
            kept.Append(text[i] is '\n' or '\r' ? text[i] : ' ');
        }
    }

    /// <summary>
    /// Blanks the @{ ... } blocks: pure code inside the markup, like the element-id locals a
    /// setup row builds before its inputs.
    /// </summary>
    private static string StripCodeBlocks(string text)
    {
        StringBuilder kept = new(text.Length);
        int i = 0;

        while (i < text.Length)
        {
            if (text[i] == '@' && i + 1 < text.Length && text[i + 1] == '{')
            {
                int end = SkipCsBraces(text, i + 1);
                BlankTo(kept, text, i, end);
                i = end;
                continue;
            }

            kept.Append(text[i]);
            i++;
        }

        return kept.ToString();
    }

    /// <summary>
    /// Skips a C# brace block with its strings, interpolated holes, characters and comments, so
    /// a brace inside a setup row's element id never closes the block early.
    /// </summary>
    private static int SkipCsBraces(string text, int open)
    {
        int depth = 0;
        int i = open;

        while (i < text.Length)
        {
            if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '/')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '*')
            {
                int close = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = close < 0 ? text.Length : close + 2;
                continue;
            }

            if (text[i] == '\"')
            {
                i = SkipCsString(text, i);
                continue;
            }

            if (text[i] == '\'' && IsCharLiteral(text, i))
            {
                i += text[i + 1] == '\\' ? 4 : 3;
                continue;
            }

            if (text[i] == '{')
            {
                depth++;
            }
            else if (text[i] == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i + 1;
                }
            }

            i++;
        }

        return i;
    }

    /// <summary>Skips a C# string literal, descending into the holes of an interpolated one.</summary>
    private static int SkipCsString(string text, int open)
    {
        int back = open - 1;
        bool verbatim = back >= 0 && text[back] == '@';
        if (verbatim)
        {
            back--;
        }

        bool interpolated = back >= 0 && text[back] == '$';
        int i = open + 1;

        while (i < text.Length)
        {
            if (!verbatim && text[i] == '\\' && i + 1 < text.Length)
            {
                i += 2;
                continue;
            }

            if (verbatim && text[i] == '\"' && i + 1 < text.Length && text[i + 1] == '\"')
            {
                i += 2;
                continue;
            }

            if (interpolated && text[i] == '{')
            {
                if (i + 1 < text.Length && text[i + 1] == '{')
                {
                    i += 2;
                    continue;
                }

                i = SkipCsBraces(text, i);
                continue;
            }

            if (interpolated && text[i] == '}' && i + 1 < text.Length && text[i + 1] == '}')
            {
                i += 2;
                continue;
            }

            if (text[i] == '\"')
            {
                return i + 1;
            }

            i++;
        }

        return i;
    }

    private static List<string> ScanCodeLiterals(string path)
    {
        string text = File.ReadAllText(path);

        text = Regex.Replace(text, "/[*].*?[*]/", string.Empty, RegexOptions.Singleline);

        List<string> failures = [];
        string[] lines = text.Split('\n');

        for (int index = 0; index < lines.Length; index++)
        {
            string line = lines[index];
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            if (comment >= 0)
            {
                line = line[..comment];
            }

            if (!line.Contains('"'))
            {
                continue;
            }

            foreach (string fragment in ForbiddenCodeFragments)
            {
                if (line.Contains(fragment, StringComparison.Ordinal))
                {
                    failures.Add($"{Relative(path)}:{index + 1} builds copy with a literal ({fragment.Trim()})");
                }
            }
        }

        return failures;
    }

    private static int[] LineStarts(string text)
    {
        List<int> starts = [0];

        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        return [.. starts];
    }

    private static int LineOf(int[] starts, int index)
    {
        int line = Array.BinarySearch(starts, index);

        return (line >= 0 ? line : ~line - 1) + 1;
    }

    private static string Relative(string path) =>
        Path.GetRelativePath(RepositoryRoot(), path);

    /// <summary>Walks up from the test's own output folder to the folder holding the solution.</summary>
    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CarbonSim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("The repository root could not be found from the test output folder.");
    }
}
