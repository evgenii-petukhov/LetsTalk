using LetsTalk.Server.Persistence.Enums;
using Microsoft.Extensions.Configuration;

namespace LetsTalk.Server.Configuration.Validation;

public static class FileStorageMode
{
    /// <summary>
    /// The file storage that <c>Features:FileStorage</c> selects: <c>aws</c> means
    /// <see cref="FileStorageTypes.AmazonS3"/>, anything else means <see cref="FileStorageTypes.Local"/>.
    /// </summary>
    public static FileStorageTypes Of(IConfiguration configuration) =>
        Parse(configuration.GetValue<string>("Features:FileStorage"));

    /// <summary>The file storage that the <paramref name="value"/> of the setting stands for.</summary>
    public static FileStorageTypes Parse(string? value) =>
        value == "aws" ? FileStorageTypes.AmazonS3 : FileStorageTypes.Local;
}
