using FluentAssertions;
using Xunit;

namespace CarbonSim.Web.Tests;

/// <summary>Holds the cap on the length of a source file, so a file is split before it is hard to split.</summary>
public sealed class FileSizeTests
{
    private const int MaximumLines = 1000;

    [Fact]
    public void No_hand_written_source_file_is_longer_than_the_cap()
    {
        string root = RepositoryRoot();
        char separator = Path.DirectorySeparatorChar;

        // Build output is not source, and the migrations are written by the EF tool.
        string[] generated = [$"{separator}bin{separator}", $"{separator}obj{separator}", $"{separator}Migrations{separator}"];

        string[] files =
        [
            .. Directory.EnumerateFiles(Path.Combine(root, "src"), "*.*", SearchOption.AllDirectories)
                .Where(path => Path.GetExtension(path) is ".cs" or ".razor")
                .Where(path => !generated.Any(folder => path.Contains(folder, StringComparison.Ordinal))),
        ];

        files.Should().NotBeEmpty("the scan has to find the source it is holding to the cap");

        string[] tooLong =
        [
            .. files
                .Select(path => (Path: path, Lines: File.ReadLines(path).Count()))
                .Where(file => file.Lines > MaximumLines)
                .Select(file => $"{Path.GetRelativePath(root, file.Path).Replace(separator, '/')}: {file.Lines} lines"),
        ];

        // Joined, because an assertion on the list itself prints only its first entry.
        string.Join(", ", tooLong).Should().BeEmpty($"a source file over {MaximumLines} lines is split by responsibility into smaller files");
    }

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
