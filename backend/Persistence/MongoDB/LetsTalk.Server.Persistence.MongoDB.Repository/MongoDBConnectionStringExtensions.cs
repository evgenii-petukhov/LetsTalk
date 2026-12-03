using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace LetsTalk.Server.Persistence.MongoDB.Repository;

public static class MongoDBConnectionStringExtensions
{
    private const string ConnectionStringName = "MongoDB";
    private const string UserNameKey = "MongoDB:UserName";
    private const string PasswordKey = "MongoDB:Password";

    /// <summary>
    /// Returns the MongoDB connection string. When <c>MongoDB:UserName</c> or <c>MongoDB:Password</c> is set, it wins
    /// over the same part of the string; a password without any user name is an error.
    /// </summary>
    public static string GetMongoDBConnectionString(this IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)!;
        var userName = configuration[UserNameKey];
        var password = configuration[PasswordKey];

        if (string.IsNullOrEmpty(userName) && string.IsNullOrEmpty(password))
        {
            return connectionString;
        }

        var builder = new MongoUrlBuilder(connectionString);

        if (!string.IsNullOrEmpty(userName))
        {
            builder.Username = userName;
        }

        if (!string.IsNullOrEmpty(password))
        {
            // The driver would otherwise drop the password and connect without authentication.
            if (string.IsNullOrEmpty(builder.Username))
            {
                throw new InvalidOperationException(
                    $"{PasswordKey} is set without a user name. Set {UserNameKey} or add the user name to the connection string.");
            }

            builder.Password = password;
        }

        return builder.ToString();
    }
}
