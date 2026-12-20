using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace Querify.Common.Architecture.Test.IntegrationTests;

public partial class RepositoryArchitectureComplianceTests
{
    [Fact]
    public void SolutionFolders_MustGroupEveryProjectByNameWithoutMixingProjectsAndFolders()
    {
        var solution = File.ReadAllText(Path.Combine(RepositoryRoot, "Querify.sln"));
        var folderType = Guid.Parse("2150E333-8FDC-42A3-9474-1A3956D46DE8");
        var entries = Regex.Matches(solution,
                """(?m)^Project\("(?<type>[^"]+)"\) = "(?<name>[^"]+)", "(?<path>[^"]+)", "(?<id>\{[^}]+\})""")
            .ToDictionary(row => Guid.Parse(row.Groups["id"].Value), row => new
            {
                Name = row.Groups["name"].Value,
                Path = row.Groups["path"].Value.Replace('\\', '/'),
                IsFolder = Guid.Parse(row.Groups["type"].Value) == folderType
            });
        var parents = Regex.Matches(solution, @"(?m)^\s*\{(?<child>[\da-fA-F-]+)\} = \{(?<parent>[\da-fA-F-]+)\}")
            .ToDictionary(row => Guid.Parse(row.Groups["child"].Value), row => Guid.Parse(row.Groups["parent"].Value));

        Assert.Equal(EnumerateDotnetFiles("*.csproj").Select(ToRelativePath).Order(StringComparer.Ordinal),
            entries.Values.Where(e => !e.IsFolder).Select(e => e.Path).Order(StringComparer.Ordinal));
        foreach (var group in parents.GroupBy(pair => pair.Value))
        {
            var parent = entries[group.Key];
            Assert.True(parent.IsFolder, $"{parent.Name} cannot contain solution entries.");
            var children = group.Select(pair => entries[pair.Key]).ToList();
            Assert.True(children.All(c => c.IsFolder) || children.All(c => !c.IsFolder),
                $"{parent.Name} mixes projects and solution folders.");
        }

        foreach (var (id, project) in entries.Where(pair => !pair.Value.IsFolder))
        {
            Assert.Equal($"dotnet/{project.Name}/{project.Name}.csproj", project.Path);
            Assert.True(parents.ContainsKey(id), $"{project.Name} must be in a solution folder.");
            var folders = new Stack<string>();
            var child = id;
            while (parents.TryGetValue(child, out var parent))
            {
                Assert.True(folders.Count < entries.Count, $"Circular nesting for {project.Name}.");
                folders.Push(entries[parent].Name);
                child = parent;
            }

            var prefix = "Querify." + string.Join('.', folders);
            Assert.Matches($"^{Regex.Escape(prefix)}(\\.\\w+)?$", project.Name);
            if (folders.Contains("Test"))
                Assert.EndsWith(".Test.IntegrationTests", project.Name, StringComparison.Ordinal);

            var metadata = XDocument.Load(ToAbsolutePath(project.Path));
            foreach (var field in metadata.Descendants()
                         .Where(e => e.Name.LocalName is "AssemblyName" or "RootNamespace" or "PackageId"))
                Assert.Equal(project.Name, field.Value);
        }
    }

    [Fact]
    public void Namespaces_MustMatchProjectAndSourceDirectory()
    {
        var failures = new List<string>();
        foreach (var source in EnumerateDotnetFiles("*.cs"))
        {
            var directory = Path.GetRelativePath(DotnetRoot, Path.GetDirectoryName(source)!);
            var expected = directory.Replace(Path.DirectorySeparatorChar, '.');
            var declarations = Regex.Matches(File.ReadAllText(source), @"(?m)^\s*namespace\s+([\w.]+)\b");
            if (declarations.Count != 1 || declarations[0].Groups[1].Value != expected)
                failures.Add($"{ToRelativePath(source)} must declare namespace {expected}.");
        }

        Assert.True(failures.Count == 0, BuildFailureMessage(failures));
    }
}
