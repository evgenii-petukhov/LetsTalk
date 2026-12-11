using FluentAssertions;
using HotChocolate.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace LetsTalk.Server.Notifications.Tests.GraphQL;

/// <summary>
/// The committed schema file is what the web app generates its types from, so it must be the schema the service
/// serves (spec 007, D10). After a wanted change, export it again from the repository root with the command in the failure.
/// </summary>
[TestFixture]
public class SchemaSnapshotTests
{
    private const string SchemaFile = "schemas/notifications.graphql";
    private const string ExportCommand =
        "dotnet run --project backend/GraphQL/LetsTalk.Server.GraphQL.Codegen -- schema export --schema-name notifications --output "
        + SchemaFile;

    [Test]
    public async Task Schema_WhenBuilt_ShouldEqualTheCommittedFile()
    {
        await using var host = await NotificationsTestHost.StartAsync();
        var executor = await host.Services.GetRequiredService<IRequestExecutorProvider>().GetExecutorAsync();

        var schema = executor.Schema.ToString();

        Normalize(schema).Should().Be(
            Normalize(await File.ReadAllTextAsync(FindSchemaFile())), "the file is exported with: {0}", ExportCommand);
    }

    private static string FindSchemaFile()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null)
        {
            var path = Path.Combine(directory.FullName, SchemaFile);
            if (File.Exists(path))
            {
                return path;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException($"Export it with: {ExportCommand}", SchemaFile);
    }

    // Git may check the file out with other line endings
    private static string Normalize(string text) => text.ReplaceLineEndings("\n").Trim();
}
